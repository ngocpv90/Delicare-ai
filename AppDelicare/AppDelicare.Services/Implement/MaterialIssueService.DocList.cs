using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AppDelicare.Services.Implement
{
    public partial class MaterialIssueService
    {
        /// <summary>
        /// PERF-1 đợt 3: danh sách Chứng từ kho › Xuất kho – chỉ phiếu có ngày xuất hoặc ngày lập từ <paramref name="fromDate"/> (mặc định 90 ngày, như <see cref="GetActorList"/>),
        /// dòng chưa xóa của các phiếu đó và lệnh sản xuất được tham chiếu. Giao diện vẫn lọc lại theo ngày như trước (kết quả không đổi), chỉ bớt dữ liệu tải về.
        /// </summary>
        public async Task<IResult<MaterialIssueDocListModel>> GetDocList(DateTime? fromDate)
        {
            try
            {
                var db = _unitOfWork.DbContext;
                var from = (fromDate ?? _clock.Today.AddDays(1 - ActorListDays)).Date;
                var issues = await db.MaterialIssue.AsNoTracking().Where(i => !i.IsDeleted && (i.IssueDate >= from || i.CreatedDate >= from))
                    .Select(i => new MaterialIssueDocRowModel { Id = i.Id, IssueNumber = i.IssueNumber, IssueNo = i.IssueNo, IssueDate = i.IssueDate, CreatedDate = i.CreatedDate, ProductionOrderId = i.ProductionOrderId, WarehouseId = i.WarehouseId, Status = i.Status, IssueKind = i.IssueKind, Note = i.Note })
                    .ToListAsync();
                var ids = issues.Select(i => i.Id).ToList();
                var lines = ids.Count == 0 ? [] : await db.MaterialIssueLine.AsNoTracking().Where(l => !l.IsDeleted && ids.Contains(l.MaterialIssueId))
                    .Select(l => new MaterialIssueDocLineModel { Id = l.Id, MaterialIssueId = l.MaterialIssueId, IngredientId = l.IngredientId, MaterialLotId = l.MaterialLotId, Quantity = l.Quantity }).ToListAsync();
                var poIds = issues.Where(i => i.ProductionOrderId != Guid.Empty).Select(i => i.ProductionOrderId).Distinct().ToList();
                var orders = poIds.Count == 0 ? [] : await db.ProductionOrder.AsNoTracking().Where(o => !o.IsDeleted && poIds.Contains(o.Id))
                    .Select(o => new MaterialIssueDocOrderModel { Id = o.Id, ProductionOrderNumber = o.ProductionOrderNumber }).ToListAsync();
                var model = new MaterialIssueDocListModel { FromDate = from, ListIssue = issues, ListLine = lines, ListProductionOrder = orders };
                return Result<MaterialIssueDocListModel>.Success(model, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDocList: ", ex.ToString()));
                throw;
            }
        }
    }
}
