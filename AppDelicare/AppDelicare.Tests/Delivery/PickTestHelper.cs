using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;

namespace AppDelicare.Tests.Delivery
{
    /// <summary>GV-1.1 (D-213 f): bước tài xế nhận suất (đếm đúng số đã xếp) giữa Xếp lên xe và Xuất bến – cho test gọi service trực tiếp.</summary>
    public static class PickTestHelper
    {
        public const string Photo = "api/DocumentFile/Download?id=00000000-0000-0000-0000-0000000000f1";

        public static async Task PickAllAsync(this IDeliveryRouteService routes, Guid routeId)
        {
            var detail = (await routes.GetDetail(routeId)).Data!;
            decimal total = detail.ListStop.Where(s => s.StopStatus == "Planned").Sum(s => s.LoadedQty ?? 0m);
            var r = await routes.Pick(new DeliveryRoutePickRequest { Id = routeId, TotalQuantity = total });
            if (r.ResponseCode != 200)
            {
                throw new InvalidOperationException("Nhận suất lỗi: " + r.ResponseMessage);
            }
        }
    }
}
