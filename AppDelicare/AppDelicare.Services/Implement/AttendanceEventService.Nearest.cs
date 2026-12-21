using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class AttendanceEventService
    {
        /// <summary>
        /// PWA-1: điểm chấm công gần vị trí hiện tại nhất – để điện thoại báo "Bạn đang ở … – cách … m" TRƯỚC khi bấm Vào / Ra ca.
        /// Cùng luật chọn điểm và bán kính với <see cref="CheckIn"/> (HrRules.AttendancePoints, Hr:DefaultRadiusMeters, Hr:RejectOutsideRadius).
        /// Chỉ đọc; không lưu, không ghi log tọa độ (dữ liệu cá nhân). Trả tên điểm + khoảng cách, không trả tọa độ điểm.
        /// </summary>
        public async Task<IResult<AttendanceNearestModel>> GetNearest(decimal? latitude, decimal? longitude)
        {
            try
            {
                if (latitude is not { } lat || longitude is not { } lon || lat < -90 || lat > 90 || lon < -180 || lon > 180)
                {
                    return Result<AttendanceNearestModel>.Fail(ConstantHelper.Message.HrGpsRequired);
                }
                var db = _unitOfWork.DbContext;
                var stations = await db.KitchenWorkstation.AsNoTracking().Where(w => !w.IsDeleted && w.Status == "Active").ToListAsync();
                var points = HrRules.AttendancePoints(stations, out _);
                var model = new AttendanceNearestModel { HasPoint = points.Count > 0, RejectOutside = _hr.RejectOutsideRadius, RequirePhoto = _hr.RequireCheckPhoto };
                var pick = points.OrderBy(w => HrRules.DistanceMeters(lat, lon, w.Latitude!.Value, w.Longitude!.Value)).FirstOrDefault();
                if (pick != null)
                {
                    model.StationCode = pick.Code;
                    model.StationName = pick.Name;
                    model.AreaName = pick.AreaName;
                    model.DistanceMeters = Math.Round(HrRules.DistanceMeters(lat, lon, pick.Latitude!.Value, pick.Longitude!.Value), 0);
                    model.RadiusMeters = pick.RadiusMeters is > 0 ? pick.RadiusMeters.Value : _hr.DefaultRadiusMeters;
                    model.Inside = model.DistanceMeters <= model.RadiusMeters;
                }
                return Result<AttendanceNearestModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetNearest: ", ex.Message));
                throw;
            }
        }
    }
}
