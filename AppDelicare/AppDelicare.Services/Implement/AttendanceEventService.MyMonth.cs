using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// HOME-1.3 (D-200 d): khối ③ "Công của tôi" của Trang chủ – công tháng của <b>nhân viên gắn với chính tài khoản</b> (như LeaveRequest/GetMine, không cần quyền Chấm công).
    /// Dùng lại đúng cách tính của Bảng công (DetailsAsync – D-119). Tài khoản không có hồ sơ nhân viên → HasEmployee = false (giao diện ẩn khối).
    /// Phép: chưa có số dư phép năm (GAP-HR-LEAVE-1 chờ anh) → trả số ngày phép đã dùng trong năm (đơn Đã duyệt).
    /// </summary>
    public partial class AttendanceEventService
    {
        public async Task<IResult<AttendanceMyMonthModel>> GetMyMonth(DateTime? month)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var self = await HrRules.ResolveEmployeeAsync(db, _currentActor.RequireActor().UserId);
                DateTime today = _clock.Today;
                DateTime from = new((month ?? today).Year, (month ?? today).Month, 1), to = from.AddMonths(1).AddDays(-1);
                var m = new AttendanceMyMonthModel { Month = from, Today = today };
                if (self == null)
                {
                    return Result<AttendanceMyMonthModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
                }
                m.HasEmployee = true;
                m.EmployeeId = self.Id;
                m.EmployeeName = self.FullName;
                var rows = await db.ShiftAssignment.AsNoTracking().Where(a => !a.IsDeleted && a.EmployeeId == self.Id && a.WorkDate >= from && a.WorkDate <= to).ToListAsync();
                var details = await DetailsAsync(rows);
                var leaves = await HrRules.LeavesAsync(db, [self.Id], from, to, true);
                var yearLeaves = await HrRules.LeavesAsync(db, [self.Id], new DateTime(from.Year, 1, 1), new DateTime(from.Year, 12, 31), true);
                bool OnLeave(DateTime d) => leaves.Any(l => l.FromDate.Date <= d && l.ToDate.Date >= d);
                m.ScheduledDays = details.Select(d => d.WorkDate.Date).Distinct().Count();
                m.WorkedDays = details.Where(d => d.CheckInAt != null).Select(d => d.WorkDate.Date).Distinct().Count();
                m.WorkedMinutes = details.Sum(d => d.WorkedMinutes);
                m.WorkedHours = Math.Round(m.WorkedMinutes / 60m, 1);
                m.LateCount = details.Count(d => d.LateMinutes > 0);
                m.AbsentCount = details.Count(d => d.IsAbsent);
                m.LeaveDaysMonth = Enumerable.Range(0, (to - from).Days + 1).Select(i => from.AddDays(i)).Count(OnLeave);
                m.LeaveDaysUsedYear = yearLeaves.Sum(l =>
                {
                    DateTime f = l.FromDate.Date.Year < from.Year ? new DateTime(from.Year, 1, 1) : l.FromDate.Date, t = l.ToDate.Date.Year > from.Year ? new DateTime(from.Year, 12, 31) : l.ToDate.Date;
                    return t >= f ? (int)(t - f).TotalDays + 1 : 0;
                });
                m.ListToday = [.. details.Where(d => d.WorkDate.Date == today).OrderBy(d => d.PlannedStart)];
                for (DateTime d = from; d <= to; d = d.AddDays(1))
                {
                    var day = details.Where(x => x.WorkDate.Date == d).ToList();
                    m.ListDay.Add(new AttendanceMyDayModel
                    {
                        Date = d, ShiftCodes = string.Join(", ", day.Select(x => x.ShiftCode).Where(x => !string.IsNullOrWhiteSpace(x))), HasShift = day.Count > 0,
                        Present = day.Any(x => x.CheckInAt != null), Late = day.Any(x => x.LateMinutes > 0), Absent = day.Any(x => x.IsAbsent), MissingCheckOut = day.Any(x => x.MissingCheckOut),
                        OnLeave = OnLeave(d), WorkedMinutes = day.Sum(x => x.WorkedMinutes), IsFuture = d > today,
                    });
                }
                return Result<AttendanceMyMonthModel>.Success(m, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetMyMonth: ", ex.ToString()));
                throw;
            }
        }
    }
}
