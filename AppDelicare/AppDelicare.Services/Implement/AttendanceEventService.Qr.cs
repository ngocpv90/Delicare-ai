using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class AttendanceEventService
    {
        /// <summary>
        /// ATT-QR-1 (D-158 c, d): người đã đăng nhập quét tờ QR → trạm (kiểm chữ ký + lần in), thẻ người, việc dự kiến Vào / Ra ca theo luật ca hiện có
        /// (cùng nguồn với <see cref="GetMine"/>). Mã sai / cũ → 400 "Mã QR không hợp lệ hoặc đã được thay". Chưa gắn nhân viên / không có ca → trả trạm + Message.
        /// </summary>
        public async Task<IResult<AttendanceQrResolveModel>> ResolveQr(string? code)
        {
            try
            {
                var (station, error) = await _services.GetRequiredService<IAttendanceQrService>().VerifyAsync(code);
                if (station == null)
                {
                    return Result<AttendanceQrResolveModel>.Fail(error ?? AttendanceQr.InvalidMessage);
                }
                var model = new AttendanceQrResolveModel
                {
                    StationCode = station.Code, StationName = station.Name, AreaName = station.AreaName, StationHasGps = station.Latitude != null && station.Longitude != null,
                    RadiusMeters = station.RadiusMeters is > 0 ? station.RadiusMeters : _hr.DefaultRadiusMeters,
                    StationLatitude = station.Latitude, StationLongitude = station.Longitude,
                };
                var mine = await GetMineCore(null);
                if (mine.ResponseCode != 200 || mine.Data == null)
                {
                    model.Message = mine.ResponseMessage;
                    return Result<AttendanceQrResolveModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
                }
                var d = mine.Data;
                model.EmployeeId = d.EmployeeId;
                model.EmployeeName = d.EmployeeName;
                model.EmployeeCode = d.EmployeeCode;
                var db = _unitOfWork.DbContext;
                model.PositionName = await db.Employee.AsNoTracking().Where(e => e.Id == d.EmployeeId)
                    .Select(e => db.Position.Where(p => p.Id == e.PositionId).Select(p => p.Name).FirstOrDefault()).FirstOrDefaultAsync();
                DateTime now = _clock.Now;
                TimesheetDetailModel? shift = null;
                if (d.AllowedActions.Contains("checkOut"))
                {
                    model.NextAction = "checkOut";
                    shift = d.ListAssignment.Where(a => a.Status == ShiftAssignmentStatus.CheckedIn).OrderByDescending(a => a.PlannedStart).FirstOrDefault();
                }
                else if (d.AllowedActions.Contains("checkIn"))
                {
                    model.NextAction = "checkIn";
                    shift = d.ListAssignment.Where(a => a.PlannedStart != null).OrderBy(a => Math.Abs((a.PlannedStart!.Value - now).TotalMinutes)).FirstOrDefault();
                }
                else
                {
                    model.Message = string.Format(ConstantHelper.Message.HrNoShiftToCheckIn, d.EmployeeName);
                }
                if (shift != null)
                {
                    model.ShiftCode = shift.ShiftCode;
                    model.ShiftName = shift.ShiftName;
                    model.PlannedStart = shift.PlannedStart;
                    model.PlannedEnd = shift.PlannedEnd;
                }
                return Result<AttendanceQrResolveModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ResolveQr: ", ex.ToString()));
                throw;
            }
        }
    }
}
