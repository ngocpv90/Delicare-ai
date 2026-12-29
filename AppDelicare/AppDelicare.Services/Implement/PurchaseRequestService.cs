using AutoMapper;
using Dapper;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Serilog;
using System.Net;

namespace AppDelicare.Services.Implement
{
    public partial class PurchaseRequestService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper
        , IAuditChangeService auditChangeService, IDocumentNumberService documentNumberService, IUomConversionService uomConversionService
        , IClock clock, IApprovalRequestService approvalRequestService, Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.BusinessRulesOptions> rules, INotificationService notifications, AppDelicare.Data.Share.ICurrentActor currentActor
        , Microsoft.Extensions.Options.IOptions<AppDelicare.Model.Option.PurchasePlanOptions> purchasePlan, IMaterialRequirementService materialRequirementService, IPermissionService permissionService) : IPurchaseRequestService
    {
        private readonly IPermissionService _permissionService = permissionService;
        private readonly IMaterialRequirementService _materialRequirementService = materialRequirementService;
        private readonly AppDelicare.Model.Option.PurchasePlanOptions _plan = purchasePlan.Value;
        private readonly INotificationService _notifications = notifications;
        private readonly AppDelicare.Data.Share.ICurrentActor _currentActor = currentActor;
        private readonly IApprovalRequestService _approvalRequestService = approvalRequestService;
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly IAuditChangeService _auditChangeService = auditChangeService;
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;
        private readonly IUomConversionService _uomConversionService = uomConversionService;
        private readonly IClock _clock = clock;
        private readonly AppDelicare.Model.Option.BusinessRulesOptions _rules = rules.Value;

        public async Task<IResults<PurchaseRequestViewModel>> GetAll(PurchaseRequestSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add("@RequestNumber", request.RequestNumber);
                dynamicParameters.Add("@RequestedByEmployeeId", request.RequestedByEmployeeId);
                dynamicParameters.Add("@RequestDate", request.RequestDate);
                dynamicParameters.Add("@RequiredDate", request.RequiredDate);
                dynamicParameters.Add("@Status", request.Status);
                //dynamicParameters.Add("@Note", request.Note);
                // MENU-4.7: lọc theo nguyên liệu (dòng chứng từ) – lấy hết kết quả thủ tục rồi lọc / phân trang ở IngredientDocumentFilter.
                var byIngredient = request.IngredientId is { } ingredientId && ingredientId != Guid.Empty
                    ? await IngredientDocumentFilter.SummarizeAsync(_unitOfWork.DbContext, await _unitOfWork.DbContext.PurchaseRequestLine.AsNoTracking()
                        .Where(l => l.IngredientId == ingredientId && !l.IsDeleted)
                        .Select(l => new IngredientDocumentFilter.LineQty(l.PurchaseRequestId, l.Quantity, l.UnitId)).ToListAsync())
                    : null;
                dynamicParameters.Add(ConstantHelper.Page, byIngredient == null ? request.Page : 1);
                dynamicParameters.Add(ConstantHelper.PageSize, byIngredient == null ? request.PageSize : IngredientDocumentFilter.BatchSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = byIngredient == null
                    ? (await _dapperRepository.QueryMultipleUsingStoreProcAsync<PurchaseRequestViewModel>("uspPurchaseRequest_GetAll", dynamicParameters)).ToList()
                    : await IngredientDocumentFilter.ReadAllAsync(async page =>
                    {
                        dynamicParameters.Add(ConstantHelper.Page, page);
                        return (await _dapperRepository.QueryMultipleUsingStoreProcAsync<PurchaseRequestViewModel>("uspPurchaseRequest_GetAll", dynamicParameters)).ToList();
                    });
                if (byIngredient != null)
                {
                    list = IngredientDocumentFilter.Apply(list, byIngredient, request.Page, request.PageSize);
                }
                if (list.Count != 0)
                {
                    int i = 0;
                    list.ForEach(x =>
                    {
                        i++;
                        x.STT = (request.Page - 1) * request.PageSize + i;
                    });
                }
                return new Results<PurchaseRequestViewModel>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.FirstOrDefault()?.TotalRow ?? 0
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAll: ", ex.ToString()));
                throw;
            }
        }

        public IResults<PurchaseRequest> GetAllData()
        {
            try
            {
                var list = _unitOfWork.PurchaseRequestRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<PurchaseRequest>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    ListData = list,
                    TotalRecords = list.Count
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetAllData: ", ex.ToString()));
                throw;
            }
        }

        public async Task<IResult<bool>> Save(PurchaseRequestRequest request, string typeSave)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var result = string.Empty;
                switch (typeSave)
                {
                    case ConstantHelper.TypeSave.Insert:
                        result = await Insert(request, typeSave);
                        break;
                    case ConstantHelper.TypeSave.Update:
                        result = await Update(request, typeSave);
                        break;
                    case ConstantHelper.TypeSave.Delete:
                        result = await Delete(request.Id, typeSave);
                        break;
                    default:
                        result = "Loại thao tác lưu dữ liệu không hợp lệ.";
                        break;
                }
                _unitOfWork.CommitTransaction();
                if (!string.IsNullOrEmpty(result))
                {
                    return new Result<bool>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = result,
                        Data = false
                    };
                }
                return new Result<bool>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = typeSave == ConstantHelper.TypeSave.Delete ? ConstantHelper.Message.DeleteSuccess : ConstantHelper.Message.SaveSuccess,
                    Data = true
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Save: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>T15: đề nghị mua tay – luôn Nháp, số MH- (T11 / D-63) máy chủ sinh, ghi song song RequestNo. Dòng thêm qua PurchaseRequestLine (khi Nháp).</summary>
        private async Task<string> Insert(PurchaseRequestRequest request, string typeSave)
        {
            var insert = _mapper.Map<PurchaseRequest>(request);
            // MA-1 (D-63 c): số MH-YYMMDD-NNNN luôn do máy chủ sinh – số gửi lên bị bỏ qua.
            string number = await _documentNumberService.NextAsync(DocumentKind.PurchaseRequest, _clock.Today);
            insert.RequestNumber = insert.RequestNo = number;
            insert.Status = PurchaseRequestStatus.Draft;
            if (insert.RequestDate == default)
            {
                insert.RequestDate = _clock.Now;
            }
            _unitOfWork.PurchaseRequestRepository.Add(insert);
            await _unitOfWork.PurchaseRequestRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        /// <summary>T15: chỉ sửa đề nghị Nháp (ngày cần, ghi chú, người đề nghị); số / trạng thái chỉ đổi qua thao tác nghiệp vụ.</summary>
        private async Task<string> Update(PurchaseRequestRequest request, string typeSave)
        {
            var exist = _unitOfWork.PurchaseRequestRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (request.Id == null || exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if (exist.Status != PurchaseRequestStatus.Draft)
            {
                return InvalidStatus(exist, "sửa đề nghị mua", PurchaseRequestStatus.Draft);
            }
            if (!string.IsNullOrWhiteSpace(request.Status) && request.Status != exist.Status)
            {
                return ConstantHelper.Message.PurchaseRequestStatusLocked;
            }
            exist.RequiredDate = request.RequiredDate;
            exist.Note = request.Note;
            exist.RequestedByEmployeeId = request.RequestedByEmployeeId;
            exist.RequesterId = request.RequestedByEmployeeId;
            _unitOfWork.PurchaseRequestRepository.Update(exist);
            await _unitOfWork.PurchaseRequestRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        /// <summary>T15: chỉ xóa (mềm) đề nghị Nháp, kèm dòng.</summary>
        private async Task<string> Delete(Guid? id, string typeSave)
        {
            if (id == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            var delete = _unitOfWork.PurchaseRequestRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (delete == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if (delete.Status != PurchaseRequestStatus.Draft)
            {
                return InvalidStatus(delete, "xóa đề nghị mua", PurchaseRequestStatus.Draft);
            }
            // T07: ReferenceGuard (quan hệ logic, truy vấn có tham số); dòng của chính đề nghị xóa cùng.
            if (await _auditChangeService.IsReferencedAsync(nameof(PurchaseRequest), (Guid)id, nameof(PurchaseRequestLine)))
            {
                return ConstantHelper.Message.DeleteExistFail;
            }
            foreach (var line in _unitOfWork.PurchaseRequestLineRepository.GetAll().Where(l => l.PurchaseRequestId == delete.Id && !l.IsDeleted).ToList())
            {
                _unitOfWork.PurchaseRequestLineRepository.Update(line);
            }
            _unitOfWork.PurchaseRequestRepository.Update(delete);
            await _unitOfWork.PurchaseRequestRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        public async Task<IResult<PurchaseRequest>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.PurchaseRequestRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<PurchaseRequest>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = null,
                    };
                }
                return new Result<PurchaseRequest>
                {
                    ResponseCode = Convert.ToInt32(HttpStatusCode.OK),
                    ResponseMessage = ConstantHelper.Message.GetAllSuccessfully,
                    Data = data,
                };
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetById: ", ex.ToString()));
                throw;
            }
        }

        // ============================================================ T15 – đề nghị mua → PO (spec 7.2, Pilot P6)
        private static string InvalidStatus(PurchaseRequest pr, string action, params string[] expected)
            => string.Format(ConstantHelper.Message.StatusActionInvalid, action, "đề nghị mua", string.Join(" / ", expected.Select(PurchaseRequestStatus.Label)), PurchaseRequestStatus.Label(pr.Status));

        private static decimal Ceil4(decimal value) => Math.Ceiling(value * 10000m) / 10000m;

        /// <summary>Chi tiết đề nghị mua: dòng + NCC gợi ý (bảng giá đang hiệu lực tại ngày cần hàng) + tiền ước tính + PO đã lập.</summary>
        public async Task<IResult<PurchaseRequestDetailModel>> GetDetail(Guid id)
        {
            try
            {
                var detail = await DetailAsync(id);
                return detail == null
                    ? Result<PurchaseRequestDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage)
                    : Result<PurchaseRequestDetailModel>.Success(detail, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>UI-6 (D-80): trang chi tiết toàn màn đề nghị mua – dùng lại DetailAsync (GetDetail) + yêu cầu duyệt mới nhất + người đề nghị + độ phủ NCC.</summary>
        public async Task<IResult<PurchaseRequestOverviewModel>> GetOverview(Guid id)
        {
            try
            {
                var detail = await DetailAsync(id);
                if (detail == null)
                {
                    return Result<PurchaseRequestOverviewModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var pr = detail.PurchaseRequest;
                string? requester = pr.RequestedByEmployeeId is { } eid
                    ? await _unitOfWork.DbContext.Employee.AsNoTracking().Where(e => e.Id == eid).Select(e => e.FullName).FirstOrDefaultAsync() : null;
                return Result<PurchaseRequestOverviewModel>.Success(new PurchaseRequestOverviewModel
                {
                    Detail = detail, ApprovalRequestId = await _approvalRequestService.LatestRequestIdAsync(PurchaseRequestStatus.BusinessType, id), RequesterName = requester,
                    LineCount = detail.ListLine.Count, SupplierCount = detail.ListLine.Where(l => l.SupplierId != null).Select(l => l.SupplierId).Distinct().Count(),
                    NoSupplierLineCount = detail.ListLine.Count(l => l.SupplierId == null || l.UnitPrice == null), PurchaseOrderCount = detail.ListPurchaseOrder.Count,
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetOverview: ", ex.ToString()));
                throw;
            }
        }

        private async Task<PurchaseRequestDetailModel?> DetailAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            var pr = await db.PurchaseRequest.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (pr == null)
            {
                return null;
            }
            var lines = await db.PurchaseRequestLine.AsNoTracking().Where(l => l.PurchaseRequestId == id && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
            var ingredientIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var offers = await PurchasingRules.SupplierOffersAsync(db, ingredientIds, pr.RequiredDate ?? _clock.Today);
            var unitIds = lines.Select(l => l.UnitId).Concat(offers.Where(o => o.Material.PurchaseUomId != null).Select(o => o.Material.PurchaseUomId!.Value)).Distinct().ToList();
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            var detail = new PurchaseRequestDetailModel { PurchaseRequest = pr, StatusName = PurchaseRequestStatus.Label(pr.Status) };
            foreach (var l in lines)
            {
                ingredients.TryGetValue(l.IngredientId, out var ingredient);
                var best = offers.FirstOrDefault(o => o.Material.IngredientId == l.IngredientId);
                var row = new PurchaseRequestLineDetailModel
                {
                    Id = l.Id, IngredientId = l.IngredientId, IngredientCode = ingredient?.Code, IngredientName = ingredient?.Name, Quantity = l.Quantity,
                    UnitId = l.UnitId, UnitName = units.GetValueOrDefault(l.UnitId), RequiredDate = l.RequiredDate, Note = l.Note,
                };
                if (best.Material != null)
                {
                    Guid purchaseUnit = best.Material.PurchaseUomId is { } pu && pu != Guid.Empty ? pu : l.UnitId;
                    row.SupplierId = best.Supplier.Id;
                    row.SupplierName = best.Supplier.Name;
                    row.UnitPrice = best.Material.UnitPrice;
                    row.PurchaseUnitName = units.GetValueOrDefault(purchaseUnit);
                    decimal? inPurchaseUnit = await _uomConversionService.ConvertAsync(l.Quantity, l.UnitId, purchaseUnit, pr.RequiredDate ?? _clock.Today);
                    row.EstimatedAmount = inPurchaseUnit != null && best.Material.UnitPrice != null ? Math.Round(inPurchaseUnit.Value * best.Material.UnitPrice.Value, 2) : null;
                }
                detail.ListLine.Add(row);
            }
            detail.EstimatedAmount = detail.ListLine.Sum(l => l.EstimatedAmount ?? 0m);
            // PUR-MERGE-1 (D-152 b): PO có dòng của đề nghị này (thẻ nguồn trên dòng PO gộp hoặc đầu PO).
            var linkedPoIds = (await PurchaseOrderMerge.LinksAsync(db, [id], includeCancelled: true)).Select(l => l.PurchaseOrderId).Distinct().ToList();
            detail.ListPurchaseOrder = await (from po in db.PurchaseOrder.AsNoTracking()
                                              join s in db.Supplier.AsNoTracking() on po.SupplierId equals s.Id into ss
                                              from s in ss.DefaultIfEmpty()
                                              where (po.PurchaseRequestId == id || linkedPoIds.Contains(po.Id)) && !po.IsDeleted
                                              orderby po.PurchaseOrderNumber
                                              select new PurchaseOrderBriefModel
                                              {
                                                  Id = po.Id, PurchaseOrderNumber = po.PurchaseOrderNumber ?? po.PONo, SupplierId = po.SupplierId, SupplierName = s != null ? s.Name : null,
                                                  Status = po.Status, TotalAmount = po.TotalAmount ?? 0m,
                                                  LineCount = db.PurchaseOrderLine.Count(x => x.PurchaseOrderId == po.Id && !x.IsDeleted),
                                              }).ToListAsync();
            detail.ListPurchaseOrder.ForEach(p => p.StatusName = PurchaseOrderStatus.Label(p.Status));
            // BE2.3 (D-46): Nháp → gửi duyệt (2 cấp); chỉ Đã duyệt mới lập PO.
            switch (pr.Status)
            {
                case PurchaseRequestStatus.Draft:
                    detail.AllowedActions.AddRange(["update", "updateLines", "submit", "cancel"]);
                    break;
                case PurchaseRequestStatus.PendingApproval:
                    detail.PendingApproval = await _approvalRequestService.OpenProgressAsync(PurchaseRequestStatus.BusinessType, pr.Id);
                    detail.AllowedActions.AddRange(["approve", "reject", "cancelApproval"]);
                    break;
                case PurchaseRequestStatus.Approved:
                    detail.AllowedActions.AddRange(["convertToPurchaseOrder", "cancel"]);
                    break;
            }
            return detail;
        }

        // ============================================================ BE2.3 (D-46) – đề nghị mua duyệt 2 cấp (PURCHASE_REQUEST)

        /// <summary>
        /// BE2.3 (spec 7.2 submit, D-46): đề nghị Nháp (kể cả do MRP lập) → Chờ duyệt + ApprovalRequest PURCHASE_REQUEST 2 cấp (cấp 1 Trưởng bộ phận Mua hàng
        /// <c>#/wf-inbox?type=scm-pr-l1</c> → cấp 2 Giám đốc vận hành <c>scm-pr-l2</c>). Phải có ≥ 1 dòng số lượng &gt; 0. 1 transaction.
        /// </summary>
        public async Task<IResult<PurchaseRequestDetailModel>> Submit(PurchaseActionRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var pr = _unitOfWork.PurchaseRequestRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                bool hasLine = pr != null && await _unitOfWork.DbContext.PurchaseRequestLine.AsNoTracking()
                    .AnyAsync(l => l.PurchaseRequestId == pr.Id && !l.IsDeleted && l.Quantity > 0 && l.LineKind != PurchaseLineKind.Decrease);
                // PM-1 (D-180 i): đề nghị Nháp = yêu cầu mua chờ Mua hàng đưa vào phiếu mua (màn Mua hàng) – không gửi duyệt riêng nữa.
                string? error = pr == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : pr.Status == PurchaseRequestStatus.Draft ? ConstantHelper.Message.PurchaseRequestUseSlip
                    : pr.Status != PurchaseRequestStatus.Draft ? InvalidStatus(pr, "gửi duyệt đề nghị mua", PurchaseRequestStatus.Draft)
                    : !hasLine ? ConstantHelper.Message.PurchaseRequestNeedsLine
                    : null;
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseRequestDetailModel>.Fail(error);
                }
                // Lưu trạng thái Chờ duyệt TRƯỚC khi tạo yêu cầu: nội dung được duyệt (hash) đọc từ DB.
                pr!.Status = PurchaseRequestStatus.PendingApproval;
                pr.Note = PurchasingRules.AppendNote(pr.Note, request.Note);
                _unitOfWork.PurchaseRequestRepository.Update(pr);
                await _unitOfWork.PurchaseRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                var (approval, approvalError) = await _approvalRequestService.CreateAsync(PurchaseRequestStatus.BusinessType, pr.Id);
                if (approvalError != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseRequestDetailModel>.Fail(approvalError);
                }
                int levels = await _unitOfWork.DbContext.ApprovalStep.CountAsync(s => s.ApprovalRequestId == approval!.Id && !s.IsDeleted);
                _unitOfWork.CommitTransaction();
                return Result<PurchaseRequestDetailModel>.Success(await DetailAsync(pr.Id), string.Format(ConstantHelper.Message.PurchaseRequestSubmitted, approval!.RequestNo, levels));
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Submit: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// BE2.3: duyệt / từ chối **cấp đang chờ** của đề nghị mua qua engine (<c>ApprovalRequestService.Decide</c>: quyền mục của cấp, hash nội dung,
        /// ApprovalDecision). Duyệt cấp 1 → chờ cấp 2; duyệt cấp 2 → Đã duyệt; từ chối ở cấp nào → về Nháp kèm lý do (D-46).
        /// </summary>
        public async Task<IResult<bool>> Decide(PurchaseActionRequest request, bool approve)
        {
            try
            {
                var pending = await _approvalRequestService.OpenProgressAsync(PurchaseRequestStatus.BusinessType, request.Id);
                if (pending == null)
                {
                    return Result<bool>.Fail(ConstantHelper.Message.PurchaseRequestNotPending, false);
                }
                return await _approvalRequestService.Decide(new ApprovalDecideRequest { Id = pending.Id, Approve = approve, Note = request.Note });
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Decide: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>Nội dung được duyệt của PURCHASE_REQUEST: trạng thái, ngày cần, từng dòng (nguyên liệu, số lượng, đơn vị, ngày cần). Sửa sau khi gửi → không duyệt được.</summary>
        public async Task<string?> BuildApprovalStateAsync(Guid id)
        {
            var pr = await _unitOfWork.DbContext.PurchaseRequest.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (pr == null)
            {
                return null;
            }
            var lines = await _unitOfWork.DbContext.PurchaseRequestLine.AsNoTracking().Where(l => l.PurchaseRequestId == id && !l.IsDeleted)
                .OrderBy(l => l.Id).ToListAsync();
            static string D(decimal v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            static string? Day(DateTime? d) => d?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            return Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                pr.Id, pr.Status, RequiredDate = Day(pr.RequiredDate),
                Lines = lines.Select(l => new { l.Id, l.IngredientId, Quantity = D(l.Quantity), l.UnitId, RequiredDate = Day(l.RequiredDate) }),
            });
        }

        /// <summary>Tiêu đề trong hộp duyệt: số đề nghị – ngày cần – số dòng – tiền ước tính (theo NCC gợi ý).</summary>
        public async Task<string?> DescribeAsync(Guid id)
        {
            var detail = await DetailAsync(id);
            if (detail == null)
            {
                return null;
            }
            var pr = detail.PurchaseRequest;
            string day = pr.RequiredDate?.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? "–";
            return $"Đề nghị mua {pr.RequestNumber ?? pr.RequestNo} – cần ngày {day} – {detail.ListLine.Count} dòng – ước tính {PurchasingRules.Money(detail.EstimatedAmount)} đ";
        }

        /// <summary>
        /// Thực thi quyết định ở cấp cuối (gọi từ <c>PurchaseRequestApprovalHandler</c>, TRONG transaction của engine): Chờ duyệt → Đã duyệt; từ chối / hủy
        /// ở bất kỳ cấp nào → về Nháp (D-46), lý do ghi vào Note.
        /// </summary>
        public async Task<string?> ApplyDecisionAsync(Guid id, bool approved, string? note)
        {
            var pr = _unitOfWork.PurchaseRequestRepository.GetSingle(x => x.Id == id && !x.IsDeleted);
            if (pr == null || pr.Status != PurchaseRequestStatus.PendingApproval)
            {
                return pr == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : InvalidStatus(pr, approved ? "duyệt đề nghị mua" : "từ chối đề nghị mua", PurchaseRequestStatus.PendingApproval);
            }
            if (PurchaseSlipRules.IsSlip(pr))
            {
                // PM-1 (D-180 d): phiếu mua – áp mọi nhóm NCC × ngày còn chờ rồi chốt trạng thái phiếu.
                return await ApplySlipDecisionAsync(pr, approved, note);
            }
            pr.Status = approved ? PurchaseRequestStatus.Approved : PurchaseRequestStatus.Draft;
            pr.Note = PurchasingRules.AppendNote(pr.Note, string.IsNullOrWhiteSpace(note) ? null : (approved ? "Duyệt: " : "Từ chối: ") + note.Trim());
            _unitOfWork.PurchaseRequestRepository.Update(pr);
            return null;
        }

        /// <summary>
        /// T15 (spec 7.2 convert-to-po), 1 transaction: BE2.3 (D-46) chỉ đề nghị **Đã duyệt** (2 cấp) – trước đây Nháp cũng lập được.
        /// Mỗi nguyên liệu chọn NCC theo bảng giá đang hiệu lực tại ngày cần hàng (ưu tiên → giá → lead time); nguyên liệu chưa có NCC → lỗi kèm danh sách.
        /// Mỗi NCC 1 PO Nháp số <c>PO-YYMMDD-NNNN</c>; dòng cùng nguyên liệu gộp lại; số lượng quy đổi sang đơn vị mua của bảng giá (thiếu quy đổi → giữ đơn vị
        /// của đề nghị, cảnh báo); đơn giá = SupplierMaterial.UnitPrice; dưới MOQ → cảnh báo. Đề nghị → Converted.
        /// </summary>
        public async Task<IResult<PurchaseRequestConvertResultModel>> ConvertToPurchaseOrder(PurchaseRequestConvertRequest request)
        {
            if (request != null)
            {
                // PM-1.4 (D-180 h): đơn mua chỉ sinh từ phiếu mua đã duyệt (PurchaseRequest/CreateSlip → DecideSlip).
                return Result<PurchaseRequestConvertResultModel>.Fail(ConstantHelper.Message.PurchaseOrderUseSlip);
            }
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                var pr = _unitOfWork.PurchaseRequestRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                // UI-6.18 B (D-99): duyệt cấp cuối đã tự lập PO → "Lập PO" tay trả lại PO hiện có (không lập trùng); đề nghị còn dòng chưa có PO → chỉ lập cho các dòng đó.
                // PUR-MERGE-1 (D-152 b): PO chứa dòng của đề nghị = thẻ nguồn trên dòng PO (PO gộp nhiều đề nghị) hoặc đầu PO (PO cũ).
                var links = pr == null ? [] : await PurchaseOrderMerge.LinksAsync(db, [pr.Id]);
                var existingPoIds = links.Select(x => x.PurchaseOrderId).Distinct().ToList();
                var existingPos = existingPoIds.Count == 0 ? [] : await db.PurchaseOrder.AsNoTracking().Where(o => existingPoIds.Contains(o.Id)).ToListAsync();
                var existingSupIds = existingPos.Select(o => o.SupplierId).Distinct().ToList();
                if (pr != null && pr.Status == PurchaseRequestStatus.Converted && existingPos.Count > 0)
                {
                    var names = await db.Supplier.AsNoTracking().Where(x => existingSupIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name);
                    var lineCounts = await db.PurchaseOrderLine.AsNoTracking().Where(l => existingPoIds.Contains(l.PurchaseOrderId) && !l.IsDeleted).GroupBy(l => l.PurchaseOrderId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.N);
                    var done = new PurchaseRequestConvertResultModel { PurchaseRequestId = pr.Id, RequestNumber = pr.RequestNumber ?? pr.RequestNo };
                    done.ListPurchaseOrder.AddRange(existingPos.Select(o => new PurchaseOrderBriefModel
                    {
                        Id = o.Id, PurchaseOrderNumber = o.PurchaseOrderNumber ?? o.PONo, SupplierId = o.SupplierId, SupplierName = names.GetValueOrDefault(o.SupplierId), Status = o.Status,
                        StatusName = PurchaseOrderStatus.Label(o.Status), TotalAmount = o.TotalAmount ?? 0m, LineCount = lineCounts.GetValueOrDefault(o.Id),
                    }));
                    return Result<PurchaseRequestConvertResultModel>.Success(done, string.Format(ConstantHelper.Message.PurchaseRequestAlreadyConverted, string.Join(", ", done.ListPurchaseOrder.Select(o => o.PurchaseOrderNumber))));
                }
                var coveredIngredients = links.Select(x => x.IngredientId).Distinct().ToList();
                List<PurchaseRequestLine> lines = pr == null ? [] : await db.PurchaseRequestLine.AsNoTracking()
                    .Where(l => l.PurchaseRequestId == pr.Id && !l.IsDeleted && l.Quantity > 0 && l.LineKind != PurchaseLineKind.Decrease && !coveredIngredients.Contains(l.IngredientId)).OrderBy(l => l.CreatedDate).ToListAsync();
                string? error = pr == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : pr.Status != PurchaseRequestStatus.Approved
                        ? InvalidStatus(pr, "lập PO từ đề nghị mua", PurchaseRequestStatus.Approved)
                    : lines.Count == 0 ? ConstantHelper.Message.PurchaseRequestNeedsLine
                    : null;
                var ingredientIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                DateTime date = (pr?.RequiredDate ?? _clock.Today).Date;
                // UI-6.18 C (D-99): NCC theo quy tắc gợi ý chung (SupplierPick) cho từng dòng; dòng không có NCC đủ điều kiện → không lập PO, đưa sang "Chọn nhà cung cấp".
                var picks = error != null ? [] : await SupplierPick.SuggestAsync(db, _uomConversionService, _rules, _clock.Today,
                    lines.Select(l => new SupplierPick.Need(l.Id, l.IngredientId, l.Quantity, l.UnitId != Guid.Empty ? l.UnitId : l.UomId, (l.RequiredDate ?? pr!.RequiredDate ?? _clock.Today).Date)).ToList(),
                    _plan.SplitMaxCorrectionPct);
                var pickedLines = lines.Where(l => picks.TryGetValue(l.Id, out var pk) && pk.SupplierId != null && pk.PriceId != null).ToList();
                // UI-6.51 (D-137 g): dòng có phần chia NCC → mỗi phần một dòng PO của NCC đó (bản sao dòng đề nghị với số lượng phần chia); không chia → 1 NCC như cũ.
                var allocations = new List<(PurchaseRequestLine Line, Guid SupplierId, Guid PriceId, bool Preferred)>();
                foreach (var l in pickedLines)
                {
                    var pk = picks[l.Id];
                    if (pk.ListSplit.Count > 0)
                    {
                        allocations.AddRange(pk.ListSplit.Where(s => s.PriceId != null && s.Quantity > 0).Select(s => (new PurchaseRequestLine
                        {
                            Id = l.Id, PurchaseRequestId = l.PurchaseRequestId, IngredientId = l.IngredientId, Quantity = s.Quantity, UnitId = l.UnitId, UomId = l.UomId, RequiredDate = l.RequiredDate,
                            Note = PurchasingRules.AppendNote(l.Note, $"Chia NCC {s.Pct:0.#}% (mục tiêu {s.TargetPct:0.#}%{(s.CumPct is { } cp ? $", lũy kế tháng {cp:0.#}%" : string.Empty)})"),
                        }, s.SupplierId, s.PriceId!.Value, s.IsPreferred || !pk.SplitManual)));
                    }
                    else
                    {
                        allocations.Add((l, pk.SupplierId!.Value, pk.PriceId!.Value, pk.ListCard.Any(c => c.Suggested && c.IsPreferred)));
                    }
                }
                bool systemAuto = PurchasePlan.PurchasePlanRules.IsAutoApproved(pr);
                if (error == null && pickedLines.Count == 0)
                {
                    error = string.Format(ConstantHelper.Message.PurchaseRequestNoSupplier, string.Join(", ", ingredientIds.Select(i => ingredients.GetValueOrDefault(i)?.Name ?? i.ToString())))
                        + " – " + string.Join("; ", picks.Values.Select(x => x.Reason).Where(x => !string.IsNullOrEmpty(x)).Distinct());
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseRequestConvertResultModel>.Fail(error);
                }
                string prNumber = pr!.RequestNumber ?? pr.RequestNo ?? string.Empty;
                var result = new PurchaseRequestConvertResultModel { PurchaseRequestId = pr.Id, RequestNumber = prNumber };
                DateTime orderDate = request.OrderDate?.Date ?? _clock.Today;
                var priceIds = allocations.Select(a => a.PriceId).Distinct().ToList();
                var priceRows = await db.SupplierMaterial.AsNoTracking().Where(m => priceIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id);
                var supplierIds = allocations.Select(a => a.SupplierId).Distinct().ToList();
                var supplierRows = await db.Supplier.AsNoTracking().Where(x => supplierIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
                // PUR-MERGE-1 (D-152 a): nhóm theo NCC + ngày giao (ngày cần của dòng) – gộp vào PO đang mở chưa gửi NCC cùng NCC + ngày giao, không có thì PO mới
                // (PO cùng ngày đã gửi NCC → "Đơn bổ sung"). Trạng thái theo tổng SAU gộp: không lách ngưỡng Giám đốc bằng tách đơn, không né bằng gộp.
                foreach (var bySupplierAlloc in allocations.GroupBy(a => (a.SupplierId, Day: (a.Line.RequiredDate ?? pr.RequiredDate)?.Date)))
                {
                    var supplier = supplierRows[bySupplierAlloc.Key.SupplierId];
                    DateTime? day = bySupplierAlloc.Key.Day;
                    var priceOf = bySupplierAlloc.GroupBy(a => a.Line.IngredientId).ToDictionary(g => g.Key, g => g.First().PriceId);
                    var bySupplier = bySupplierAlloc.Select(a => a.Line).ToList();
                    bool allPreferred = bySupplierAlloc.All(a => a.Preferred);
                    int warningsBefore = result.ListWarning.Count;
                    bool priced = true;
                    var newLines = new List<PurchaseOrderMerge.MergeLine>();
                    foreach (var byIngredient in bySupplier.GroupBy(l => l.IngredientId))
                    {
                        Guid ingredientId = byIngredient.Key;
                        var offer = priceRows[priceOf[byIngredient.Key]];
                        string name = ingredients.GetValueOrDefault(ingredientId)?.Name ?? ingredientId.ToString();
                        var mine = byIngredient.ToList();
                        Guid purchaseUnit = offer.PurchaseUomId is { } pu && pu != Guid.Empty ? pu : mine[0].UnitId;
                        Guid unit = purchaseUnit;
                        decimal quantity = 0m;
                        foreach (var l in mine)
                        {
                            decimal? converted = await _uomConversionService.ConvertAsync(l.Quantity, l.UnitId, purchaseUnit, date);
                            if (converted == null)
                            {
                                unit = Guid.Empty;
                                break;
                            }
                            quantity += converted.Value;
                        }
                        if (unit == Guid.Empty)
                        {
                            // Thiếu quy đổi sang đơn vị mua: giữ đơn vị của đề nghị (các dòng phải cùng đơn vị).
                            if (mine.Select(l => l.UnitId).Distinct().Count() > 1)
                            {
                                _unitOfWork.RollbackTransaction();
                                return Result<PurchaseRequestConvertResultModel>.Fail($"{name}: các dòng khác đơn vị và thiếu quy đổi sang đơn vị mua của NCC – sửa đề nghị mua hoặc thêm quy đổi đơn vị");
                            }
                            unit = mine[0].UnitId;
                            quantity = mine.Sum(l => l.Quantity);
                            result.ListWarning.Add($"{name}: thiếu quy đổi sang đơn vị mua của NCC – PO giữ đơn vị của đề nghị, kiểm tra lại đơn giá");
                        }
                        quantity = Ceil4(quantity);
                        decimal price = offer.UnitPrice ?? 0m;
                        if (offer.UnitPrice == null)
                        {
                            priced = false;
                            result.ListWarning.Add($"{name}: bảng giá NCC {supplier.Name} chưa có đơn giá – PO ghi 0, sửa bằng PurchaseOrder/UpdateLines");
                        }
                        decimal? moq = offer.MinimumOrderQuantity ?? offer.MinimumOrderQty;
                        if (moq is > 0 && unit == purchaseUnit && quantity < moq.Value)
                        {
                            result.ListWarning.Add($"{name}: số đặt {PurchasingRules.Qty(quantity)} dưới MOQ {PurchasingRules.Qty(moq.Value)} của NCC {supplier.Name}");
                        }
                        newLines.Add(new PurchaseOrderMerge.MergeLine(pr.Id, ingredientId, name, quantity, unit, price,
                            string.Join("; ", mine.Select(l => l.Note).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct()) is { Length: > 0 } n ? n : null));
                    }
                    var merge = await PurchaseOrderMerge.AddAsync(db, _uomConversionService, _rules, supplier.Id, day, async () =>
                    {
                        string number = await _documentNumberService.NextAsync(DocumentKind.PurchaseOrder, orderDate);
                        return new PurchaseOrder
                        {
                            Id = Guid.NewGuid(), PurchaseOrderNumber = number, PONo = number, SupplierId = supplier.Id, PurchaseRequestId = pr.Id,
                            OrderDate = orderDate, ExpectedDeliveryDate = day ?? pr.RequiredDate, ExpectedDate = day ?? pr.RequiredDate, Status = PurchaseOrderStatus.Draft,
                            Note = PurchasingRules.AppendNote($"Lập từ đề nghị mua {prNumber}", request.Note),
                        };
                    }, newLines, date);
                    var po = merge.Po;
                    // SCB-3.2 (D-161 f): đề nghị của đơn tuần → WEEKLY; PO mới của tuần đã chốt → đơn phát sinh (ADHOC) + lý do.
                    await PurchasePlan.WeeklyPurchaseRules.ApplyAsync(db, _rules, po, pr.WeeklyOrderNo, merge.Created);
                    result.ListWarning.AddRange(merge.ListWarning);
                    decimal total = po.TotalAmount ?? 0m;
                    // BIZ-2.2 (D-77 – B3, C2): PO lập đúng đề nghị (NCC gợi ý = NCC ưu tiên / bảng giá hiệu lực, giá bảng giá, số = đề nghị quy đổi, không cảnh báo đơn vị)
                    // và tổng < ngưỡng Giám đốc → tự Đã duyệt; sai một điều kiện → Nháp, gửi duyệt như cũ. MOQ chỉ cảnh báo (số vẫn ≤ đề nghị).
                    bool clean = result.ListWarning.Skip(warningsBefore).All(w => w.Contains("dưới MOQ"));
                    // UI-6.18 B (D-99): tự duyệt PO tự lập khi đủ 3 điều kiện – mọi dòng NCC ưu tiên, giá không cao hơn giá ước tính lúc duyệt (= giá bảng giá hiện hành), tổng < ngưỡng GĐ.
                    bool underDirector = total > 0 && total < _rules.PurchaseOrderDirectorApprovalAmount;
                    bool systemOk = systemAuto && priced && clean && underDirector;
                    bool requestOk = _rules.PurchaseOrderAutoApproveFromRequest && _rules.PurchaseOrderAutoApproveFromApprovedRequest && allPreferred && priced && clean && underDirector;
                    if (merge.Created)
                    {
                        if (systemOk)
                        {
                            // UI-6.51 (D-137 c): đề nghị do kế hoạch mua lập, đúng định mức → tự lập + tự duyệt PO (NCC theo quy tắc gợi ý / phần chia tỷ lệ).
                            po.Status = PurchaseOrderStatus.Approved;
                            po.Note = PurchasingRules.AppendNote(po.Note, PurchasePlan.PurchasePlanRules.AutoApprovedNote);
                        }
                        else if (requestOk)
                        {
                            po.Status = PurchaseOrderStatus.Approved;
                            po.AutoApproved = true;
                            po.Note = PurchasingRules.AppendNote(po.Note, string.Format(ConstantHelper.Message.PurchaseOrderAutoApprovedFromRequest, prNumber,
                                PurchasingRules.Money(total), PurchasingRules.Money(_rules.PurchaseOrderDirectorApprovalAmount)));
                        }
                    }
                    else
                    {
                        // PUR-MERGE-1: gộp vào PO đang mở – PO Đã duyệt giữ Đã duyệt chỉ khi phần thêm đủ điều kiện tự duyệt, giá không đổi và tổng mới < ngưỡng GĐ; không thì về Nháp, duyệt lại theo tổng mới.
                        po.Note = PurchasingRules.AppendNote(po.Note, PurchaseOrderMerge.MergedNote($"đề nghị mua {prNumber}", merge.PreviousTotal, total));
                        if (merge.PreviousStatus == PurchaseOrderStatus.Approved && !((systemOk || requestOk) && !merge.PriceChanged))
                        {
                            po.Status = PurchaseOrderStatus.Draft;
                            string why = !underDirector ? $"tổng mới {PurchasingRules.Money(total)} ≥ ngưỡng Giám đốc {PurchasingRules.Money(_rules.PurchaseOrderDirectorApprovalAmount)}" : "phần gộp thêm cần duyệt";
                            po.Note = PurchasingRules.AppendNote(po.Note, $"Về Nháp để duyệt lại – {why}");
                            result.ListWarning.Add($"{po.PurchaseOrderNumber ?? po.PONo} ({supplier.Name}): gộp thêm → về Nháp, cần gửi duyệt lại ({why})");
                        }
                    }
                    result.ListPurchaseOrder.Add(new PurchaseOrderBriefModel
                    {
                        Id = po.Id, PurchaseOrderNumber = po.PurchaseOrderNumber ?? po.PONo, SupplierId = supplier.Id, SupplierName = supplier.Name, Status = po.Status,
                        StatusName = PurchaseOrderStatus.Label(po.Status), TotalAmount = total, LineCount = merge.LineCount,
                        Merged = !merge.Created, SupplementOf = merge.SupplementOf, ExpectedDeliveryDate = po.ExpectedDeliveryDate,
                    });
                }
                // Dòng chưa có NCC đủ điều kiện → giữ đề nghị Đã duyệt (hiện ở tab "Chọn nhà cung cấp" của màn Đơn mua hàng).
                result.ListNeedPick = [.. lines.Where(l => !pickedLines.Contains(l)).Select(l => picks.GetValueOrDefault(l.Id)).Where(x => x != null).Select(x => x!)];
                foreach (var np in result.ListNeedPick)
                {
                    result.ListWarning.Add($"{np.IngredientName}: cần chọn NCC – {np.Reason}");
                }
                pr.Status = result.ListNeedPick.Count == 0 ? PurchaseRequestStatus.Converted : PurchaseRequestStatus.Approved;
                _unitOfWork.PurchaseRequestRepository.Update(pr);
                await _unitOfWork.PurchaseRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<PurchaseRequestConvertResultModel>.Success(result, ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " ConvertToPurchaseOrder: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// T15: hủy đề nghị Nháp / Đã duyệt (lý do bắt buộc, ghi "Hủy: …" vào Note). Tính lại MRP sẽ lập đề nghị mới (GAP-MRP-06).
        /// BE2.3: đề nghị đang Chờ duyệt không hủy thẳng được – người gửi hủy yêu cầu duyệt (<c>ApprovalRequest/Cancel</c>, về Nháp) hoặc người duyệt từ chối trước.
        /// </summary>
        public async Task<IResult<PurchaseRequestDetailModel>> Cancel(PurchaseCancelRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                string? reason = request.Reason?.Trim();
                var pr = _unitOfWork.PurchaseRequestRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                string? error = string.IsNullOrEmpty(reason) || reason.Length < 3 ? ConstantHelper.Message.CancelReasonRequired
                    : pr == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : pr.Status is not (PurchaseRequestStatus.Draft or PurchaseRequestStatus.Approved)
                        ? InvalidStatus(pr, "hủy đề nghị mua", PurchaseRequestStatus.Draft, PurchaseRequestStatus.Approved)
                    : null;
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<PurchaseRequestDetailModel>.Fail(error);
                }
                pr!.Status = PurchaseRequestStatus.Cancelled;
                pr.Note = PurchasingRules.AppendNote(pr.Note, "Hủy: " + reason);
                _unitOfWork.PurchaseRequestRepository.Update(pr);
                await _unitOfWork.PurchaseRequestRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<PurchaseRequestDetailModel>.Success(await DetailAsync(pr.Id), ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Cancel: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }
    }
}
