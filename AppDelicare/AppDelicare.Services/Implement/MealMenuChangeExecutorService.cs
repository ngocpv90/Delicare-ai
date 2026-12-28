using AppDelicare.Model.Entity;
using AppDelicare.Services.Interface;

namespace AppDelicare.Services.Implement
{
    /// <summary>
    /// YCD-1 (D-230 m, s – hợp đồng ở docs/claude/BAN_GIAO_DLM.md mục 4): áp yêu cầu đổi menu bằng chính hàm đổi menu cả khách D-227 (OrderService),
    /// chạy trong giao dịch của <see cref="MealSpecialRequestService"/>; kiểm lại điều kiện lúc duyệt.
    /// </summary>
    public class MealMenuChangeExecutorService(IOrderService orderService) : IMealMenuChangeExecutor
    {
        private readonly IOrderService _orderService = orderService;

        public Task<string?> ValidateAsync(MealSpecialRequest request) => _orderService.ValidateSpecialMenuAsync(request);

        public Task<string?> ApplyAsync(MealSpecialRequest request) => _orderService.ApplySpecialMenuAsync(request);

        public Task<string?> RevertAsync(MealSpecialRequest request) => _orderService.RevertSpecialMenuAsync(request);
    }
}