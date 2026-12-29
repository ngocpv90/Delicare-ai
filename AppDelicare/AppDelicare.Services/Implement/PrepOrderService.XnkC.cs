#nullable enable
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AppDelicare.Services.Implement
{
    /// <summary>XNK-1.5 (làn C – D-218 b, c): kho bấm Nhập kho sau sơ chế → hàng (mã đã sơ chế) vào tồn → cập nhật phiếu xuất ca (sau commit, lỗi chỉ thành cảnh báo).</summary>
    public partial class PrepOrderService
    {
        private readonly IServiceProvider? _services = services;

        /// <summary>Nhập kho phiếu sơ chế (<see cref="PostCoreAsync"/>), rồi báo "hàng vừa vào tồn" với <b>mã đã sơ chế</b> (FULL – có lô SC-).</summary>
        public async Task<IResult<PrepOrderModel>> Post(PrepOrderOutputRequest request)
        {
            var result = await PostCoreAsync(request);
            if (result.ResponseCode != 200)
            {
                return result;
            }
            var order = await _unitOfWork.DbContext.PrepOrder.AsNoTracking().FirstOrDefaultAsync(o => o.Id == request.Id);
            if (order is not { Status: PrepOrderStatus.Posted, OutputLotId: not null } || order.PreppedIngredientId is not { } prepped || order.Mode != PrepRulesOptions.Full)
            {
                return result;
            }
            var warnings = new List<string>();
            await ShiftStockArrival.NotifyAsync(_services?.GetService<IShiftIssueSyncService>(), [prepped], StockArrivalSource.PrepIntake, order.Id, order.PrepOrderNumber, warnings);
            if (warnings.Count > 0)
            {
                result.ResponseMessage = string.Join(" · ", new[] { result.ResponseMessage }.Concat(warnings).Where(s => !string.IsNullOrWhiteSpace(s)));
            }
            return result;
        }
    }
}
