using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class CustomerDeliveryLocationService
    {
        private static readonly string[] GpsEvents = [DeliveryCode.EventArrived, DeliveryCode.EventDelivered, DeliveryCode.EventTrayReturn, DeliveryCode.EventFailed];

        /// <summary>GV-3 (GAP-GV-03): tọa độ đề xuất của 1 điểm giao (không có GPS → Count = 0).</summary>
        public async Task<IResult<DeliveryGpsSuggestModel>> GetGpsSuggest(Guid id)
        {
            var list = await GpsSuggestAsync([id]);
            return Result<DeliveryGpsSuggestModel>.Success(list.FirstOrDefault() ?? new DeliveryGpsSuggestModel { LocationId = id }, ConstantHelper.Message.GetAllSuccessfully);
        }

        /// <summary>GV-3 (GAP-GV-03): điểm giao Hoạt động CHƯA có tọa độ mà đã có GPS lần giao trước – để xác nhận hàng loạt.</summary>
        public async Task<IResults<DeliveryGpsSuggestModel>> GetGpsSuggestions()
        {
            var db = _unitOfWork.DbContext;
            var ids = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => !l.IsDeleted && (l.Latitude == null || l.Longitude == null)
                && (l.Status == null || l.Status == "Active")).Select(l => l.Id).ToListAsync();
            var list = (await GpsSuggestAsync(ids)).Where(x => x.Count != 0).OrderBy(x => x.CustomerName).ThenBy(x => x.LocationName).ToList();
            int missing = ids.Count;
            return new Results<DeliveryGpsSuggestModel> { ResponseCode = 200, ResponseMessage = ConstantHelper.Message.GetAllSuccessfully, ListData = list, TotalRecords = missing };
        }

        /// <summary>GV-3 (GAP-GV-03): lưu tọa độ đề xuất cho các điểm người dùng đã chọn (chỉ điểm có GPS). Trả số điểm đã lưu.</summary>
        public async Task<IResult<int>> ApplyGpsSuggestions(List<Guid> ids)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var suggest = (await GpsSuggestAsync(ids.Distinct().ToList())).Where(x => x.Count != 0 && x.Latitude != null).ToDictionary(x => x.LocationId);
                int done = 0;
                foreach (var l in _unitOfWork.CustomerDeliveryLocationRepository.GetAll().Where(l => suggest.Keys.Contains(l.Id) && !l.IsDeleted).ToList())
                {
                    l.Latitude = suggest[l.Id].Latitude;
                    l.Longitude = suggest[l.Id].Longitude;
                    _unitOfWork.CustomerDeliveryLocationRepository.Update(l);
                    done++;
                }
                if (done == 0)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<int>.Fail(ConstantHelper.Message.GpsNothing);
                }
                await _unitOfWork.CustomerDeliveryLocationRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<int>.Success(done, string.Format(ConstantHelper.Message.GpsApplied, done));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ApplyGpsSuggestions: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                _unitOfWork.DbContext.ChangeTracker.Clear();
                throw;
            }
        }

        private async Task<List<DeliveryGpsSuggestModel>> GpsSuggestAsync(List<Guid> ids)
        {
            var db = _unitOfWork.DbContext;
            if (ids.Count == 0)
            {
                return [];
            }
            var locs = await db.CustomerDeliveryLocation.AsNoTracking().Where(l => ids.Contains(l.Id)).ToListAsync();
            var custIds = locs.Select(l => l.CustomerId).Distinct().ToList();
            var custs = await db.Customer.AsNoTracking().Where(c => custIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.DisplayName ?? c.Name);
            var pts = await (from e in db.DeliveryEvent.AsNoTracking()
                             join s in db.DeliveryStop.AsNoTracking() on e.DeliveryStopId equals s.Id
                             where !e.IsDeleted && e.Latitude != null && e.Longitude != null && GpsEvents.Contains(e.EventType) && s.DeliveryLocationId != null && ids.Contains(s.DeliveryLocationId.Value)
                             select new { LocationId = s.DeliveryLocationId!.Value, Lat = e.Latitude!.Value, Lng = e.Longitude!.Value, e.EventAt }).ToListAsync();
            static decimal Median(List<decimal> v) { v.Sort(); int n = v.Count; return n % 2 == 1 ? v[n / 2] : (v[n / 2 - 1] + v[n / 2]) / 2m; }
            var result = new List<DeliveryGpsSuggestModel>();
            foreach (var l in locs)
            {
                var mine = pts.Where(p => p.LocationId == l.Id).OrderByDescending(p => p.EventAt).Take(30).ToList();
                var m = new DeliveryGpsSuggestModel
                {
                    LocationId = l.Id, CustomerName = custs.GetValueOrDefault(l.CustomerId), LocationName = l.Name, Address = l.Address,
                    CurrentLatitude = l.Latitude, CurrentLongitude = l.Longitude, Count = mine.Count, LastAt = mine.FirstOrDefault()?.EventAt,
                };
                if (mine.Count != 0)
                {
                    m.Latitude = Math.Round(Median([.. mine.Select(p => p.Lat)]), 7);
                    m.Longitude = Math.Round(Median([.. mine.Select(p => p.Lng)]), 7);
                    if (l.Latitude is { } a && l.Longitude is { } b)
                    {
                        m.DistanceMeters = Math.Round((decimal)DeliveryRules.DistanceMeters(a, b, m.Latitude.Value, m.Longitude.Value));
                    }
                }
                result.Add(m);
            }
            return result;
        }
    }
}
