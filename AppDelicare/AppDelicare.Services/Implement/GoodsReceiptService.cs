// Sinh bởi tools/AppDelicare.CodeGen (T05), nay là file của dev (T15: nhận hàng theo PO, ghi sổ sau QC) – CodeGen không ghi đè.
using AutoMapper;
using Dapper;
using AppDelicare.Data.Interface;
using AppDelicare.Data.Repositories;
using AppDelicare.Data.Share;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Helper;
using AppDelicare.Model.Model;
using AppDelicare.Model.Option;
using AppDelicare.Model.Request;
using AppDelicare.Model.Request.Custom;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Services.Interface;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Serilog;
using System.Globalization;
using System.Net;

namespace AppDelicare.Services.Implement
{
    public partial class GoodsReceiptService(IUnitOfWork unitOfWork, IDapperRepository dapperRepository, IMapper mapper
        , IAuditChangeService auditChangeService, IDocumentNumberService documentNumberService, IInventoryLedgerService ledger
        , IPurchaseOrderService purchaseOrderService, IClock clock, ICurrentActor currentActor, IOptions<BusinessRulesOptions> rules, IServiceProvider services) : IGoodsReceiptService
    {
        private readonly IUnitOfWork _unitOfWork = unitOfWork;
        private readonly IDapperRepository _dapperRepository = dapperRepository;
        private readonly IMapper _mapper = mapper;
        private readonly IAuditChangeService _auditChangeService = auditChangeService;
        private readonly IDocumentNumberService _documentNumberService = documentNumberService;
        private readonly IInventoryLedgerService _ledger = ledger;
        private readonly IPurchaseOrderService _purchaseOrderService = purchaseOrderService;
        private readonly IClock _clock = clock;
        private readonly ICurrentActor _currentActor = currentActor;
        private readonly BusinessRulesOptions _rules = rules.Value;

        public async Task<IResults<GoodsReceiptViewModel>> GetAll(GoodsReceiptSearchRequest request)
        {
            try
            {
                DynamicParameters dynamicParameters = new();
                dynamicParameters.Add("@SearchText", request.SearchText);
                dynamicParameters.Add("@PurchaseOrderId", request.PurchaseOrderId == Guid.Empty ? null : request.PurchaseOrderId);
                // T15: SupplierId trống = không lọc (trước đây Guid rỗng lọc mất mọi dòng).
                dynamicParameters.Add("@SupplierId", request.SupplierId == Guid.Empty ? null : request.SupplierId);
                dynamicParameters.Add("@ReceiptNumber", request.ReceiptNumber);
                dynamicParameters.Add("@ReceiptDate", request.ReceiptDate);
                dynamicParameters.Add("@WarehouseId", request.WarehouseId == Guid.Empty ? null : request.WarehouseId);
                dynamicParameters.Add("@Status", request.Status);
                dynamicParameters.Add("@FromReceiptDate", request.FromReceiptDate?.Date);
                dynamicParameters.Add("@ToReceiptDate", request.ToReceiptDate?.Date);
                dynamicParameters.Add("@Stage", string.IsNullOrWhiteSpace(request.Stage) ? null : request.Stage.Trim().ToUpperInvariant());
                dynamicParameters.Add("@PrepFull", _rules.Prep.IsFull);
                // MENU-4.7: lọc theo nguyên liệu (dòng chứng từ) – lấy hết kết quả thủ tục rồi lọc / phân trang ở IngredientDocumentFilter.
                var byIngredient = request.IngredientId is { } ingredientId && ingredientId != Guid.Empty
                    ? await IngredientDocumentFilter.SummarizeAsync(_unitOfWork.DbContext, await _unitOfWork.DbContext.GoodsReceiptLine.AsNoTracking()
                        .Where(l => l.IngredientId == ingredientId && !l.IsDeleted)
                        .Select(l => new IngredientDocumentFilter.LineQty(l.GoodsReceiptId, l.ReceivedQuantity, l.UnitId)).ToListAsync())
                    : null;
                dynamicParameters.Add(ConstantHelper.Page, byIngredient == null ? request.Page : 1);
                dynamicParameters.Add(ConstantHelper.PageSize, byIngredient == null ? request.PageSize : IngredientDocumentFilter.BatchSize);
                dynamicParameters.Add(ConstantHelper.SortField, request.SortField);
                dynamicParameters.Add(ConstantHelper.SortOrder, request.SortOrder);
                var list = byIngredient == null
                    ? (await _dapperRepository.QueryMultipleUsingStoreProcAsync<GoodsReceiptViewModel>("uspGoodsReceipt_GetAll", dynamicParameters)).ToList()
                    : await IngredientDocumentFilter.ReadAllAsync(async page =>
                    {
                        dynamicParameters.Add(ConstantHelper.Page, page);
                        return (await _dapperRepository.QueryMultipleUsingStoreProcAsync<GoodsReceiptViewModel>("uspGoodsReceipt_GetAll", dynamicParameters)).ToList();
                    });
                if (byIngredient != null)
                {
                    list = IngredientDocumentFilter.Apply(list, byIngredient, request.Page, request.PageSize);
                    // PM-2 (D-183 b): "Đang nhập – sơ chế" (Prep FULL – KHO-3): lô thô của dòng phiếu còn tồn = chưa nhập kho sau sơ chế.
                    if (_rules.Prep.IsFull && list.Count != 0)
                    {
                        var db = _unitOfWork.DbContext;
                        Guid ing = request.IngredientId!.Value;
                        if ((await InventoryLotRules.IntakeIngredientIdsAsync(db, [ing])).Count > 0)
                        {
                            var ids = list.Select(x => x.Id).ToList();
                            var open = await (from l in db.GoodsReceiptLine.AsNoTracking()
                                              join m in db.MaterialLot.AsNoTracking() on l.Id equals m.GoodsReceiptLineId
                                              join b in db.InventoryBalance.AsNoTracking() on m.Id equals b.MaterialLotId
                                              where ids.Contains(l.GoodsReceiptId) && l.IngredientId == ing && !l.IsDeleted && !b.IsDeleted && b.OnHandQuantity > 0
                                              select l.GoodsReceiptId).Distinct().ToListAsync();
                            list.ForEach(x => x.IngredientInIntake = open.Contains(x.Id));
                        }
                    }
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
                return new Results<GoodsReceiptViewModel>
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

        public IResults<GoodsReceipt> GetAllData()
        {
            try
            {
                var list = _unitOfWork.GoodsReceiptRepository.GetAll().Where(x => !x.IsDeleted).ToList();
                return new Results<GoodsReceipt>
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

        public async Task<IResult<bool>> Save(GoodsReceiptRequest request, string typeSave)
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

        /// <summary>T15: phiếu nhập chỉ lập qua <c>GoodsReceipt/Create</c> (theo PO đã duyệt, sinh số PH-, phiếu QC) – CRUD Insert không ghi.</summary>
        private Task<string> Insert(GoodsReceiptRequest request, string typeSave)
            => Task.FromResult(ConstantHelper.Message.GoodsReceiptInsertBlocked);

        /// <summary>T15: CRUD Update chỉ sửa ghi chú (phiếu chưa hủy); số, PO, NCC, kho, ngày, trạng thái chỉ đổi qua thao tác nghiệp vụ.</summary>
        private async Task<string> Update(GoodsReceiptRequest request, string typeSave)
        {
            var exist = _unitOfWork.GoodsReceiptRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
            if (request.Id == null || exist == null)
            {
                return ConstantHelper.Message.RecordNotFoundMessage;
            }
            if (exist.Status == GoodsReceiptStatus.Cancelled)
            {
                return InvalidStatus(exist, "sửa ghi chú phiếu nhập", GoodsReceiptStatus.QcPending, GoodsReceiptStatus.Accepted, GoodsReceiptStatus.PartiallyAccepted,
                    GoodsReceiptStatus.Rejected, GoodsReceiptStatus.Posted);
            }
            exist.Note = request.Note;
            _unitOfWork.GoodsReceiptRepository.Update(exist);
            await _unitOfWork.GoodsReceiptRepository.CommitAsync(typeSave);
            return string.Empty;
        }

        /// <summary>T15: không xóa phiếu nhập (chứng từ kho / truy xuất) – dùng Cancel khi chưa ghi sổ.</summary>
        private Task<string> Delete(Guid? id, string typeSave)
            => Task.FromResult(ConstantHelper.Message.GoodsReceiptDeleteBlocked);

        public async Task<IResult<GoodsReceipt>> GetById(Guid id)
        {
            try
            {
                var data = await _unitOfWork.GoodsReceiptRepository.GetSingleAsync(x => x.Id == id && !x.IsDeleted);
                if (data == null)
                {
                    return new Result<GoodsReceipt>
                    {
                        ResponseCode = Convert.ToInt32(HttpStatusCode.BadRequest),
                        ResponseMessage = ConstantHelper.Message.RecordNotFoundMessage,
                        Data = null,
                    };
                }
                return new Result<GoodsReceipt>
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

        // ============================================================ T15 – nhận hàng + ghi sổ sau QC (spec 7.3 receive, 7.4 post, BUSINESS_RULES §4)
        private static string InvalidStatus(GoodsReceipt receipt, string action, params string[] expected)
            => string.Format(ConstantHelper.Message.StatusActionInvalid, action, "phiếu nhập", string.Join(" / ", expected.Select(GoodsReceiptStatus.Label)), GoodsReceiptStatus.Label(receipt.Status));

        private static string Day(DateTime? date) => date?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? string.Empty;

        /// <summary>
        /// T15 (spec 7.3 receive, Pilot P6), 1 transaction: PO Đã duyệt / Đã gửi NCC / Nhận một phần (PO chưa duyệt → chặn). Mỗi dòng = 1 dòng PO,
        /// số nhận ≤ số đặt × (1 + <c>BusinessRules:GoodsReceiptOverReceivePct</c>%) − đã nhận − đang chờ (PROPOSED – GAP-PUR-04).
        /// Ghi: GoodsReceipt Chờ QC số <c>PH-YYMMDD-NNNN</c> (T11) + dòng (Quantity = ReceivedQuantity, UnitCost = đơn giá PO, số lô NCC, NSX / HSD –
        /// HSD trống = ngày nhận + ShelfLifeDays) + QCInspection (cùng số) + QCInspectionLine (nhiệt độ nhận). Nguyên liệu <c>QcRequired = false</c> → tự DAT.
        /// </summary>
        public async Task<IResult<GoodsReceiptDetailModel>> Create(GoodsReceiptCreateRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var warnings = new List<string>();
                var (receiptId, allAuto, error) = await CreateCoreAsync(request, warnings);
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<GoodsReceiptDetailModel>.Fail(error);
                }
                _unitOfWork.CommitTransaction();
                return await AfterCreateAsync(receiptId, allAuto, warnings);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Create: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>
        /// Lõi lập 1 phiếu nhập Chờ QC (kiểm + ghi, KHÔNG mở / đóng giao dịch, không tự ghi sổ) – dùng chung cho Create (1 đơn) và CreateMany (UI-6.50, nhiều đơn
        /// trong 1 giao dịch). Lỗi → (Guid.Empty, false, câu báo); người gọi hoàn tác.
        /// </summary>
        /// <param name="counter">
        /// SCB-1.3 (D-163 c #6 – nhận tại quầy, GoodsReceipt/CreateMany): kho chỉ ghi số đo; nhiệt độ vùng loại → dòng <b>tự Không đạt</b> (nhận xét bắt buộc, không nhập kho).
        /// Mọi dòng đã có kết quả tự động (tự đạt / tự Không đạt) → phiếu tự kết luận (Đạt / Đạt một phần / Không đạt); Không đạt cả phiếu → lập sự cố NCC ngay.
        /// GoodsReceipt/Create (API cũ T15) giữ hành vi cũ (vùng loại chỉ cảnh báo, QA kết luận).
        /// </param>
        /// <summary>KHO-3.6 (D-184 d): kho bảo quản (<c>WarehouseType = KITCHEN</c>) – không nhận hàng NCC thẳng vào.</summary>
        private static Task<bool> IsKitchenStoreAsync(AppDelicare.Data.Connection.DatabaseContext db, Guid warehouseId)
            => db.Warehouse.AsNoTracking().AnyAsync(w => w.Id == warehouseId && w.WarehouseType == WarehouseTodayService.KitchenStoreType);

        /// <summary>
        /// KHO-3.6 (D-184 c): chế độ sơ chế đầy đủ – dòng hàng cần sơ chế có "số trên phiếu giao NCC" mà số nhận = 0 (chưa cân) → tên mặt hàng (từ chối lưu).
        /// Hàng cần sơ chế phải cân số thực nhận; số trên phiếu giao NCC chỉ để đối chiếu.
        /// </summary>
        private async Task<string?> UnweighedPrepNameAsync(AppDelicare.Data.Connection.DatabaseContext db, IEnumerable<(Guid IngredientId, decimal Received, decimal? Declared)> lines, IReadOnlyDictionary<Guid, Ingredient> ingredients)
        {
            if (!_rules.Prep.IsFull)
            {
                return null;
            }
            var hits = lines.Where(l => l.Received <= 0 && l.Declared > 0 && ingredients.GetValueOrDefault(l.IngredientId) is { } i
                && i.RequiresPrep && i.ProcessState == IngredientService.ProcessStates.Raw).Select(l => l.IngredientId).Distinct().ToList();
            if (hits.Count == 0)
            {
                return null;
            }
            // KHO-3.5: cùng quy tắc "cần sơ chế" với luồng FULL (có mã sơ chế tương ứng – InventoryLotRules.IntakeIngredientIdsAsync); cờ bật mà chưa có mã sơ chế = hàng vào tồn thẳng.
            var intake = await InventoryLotRules.IntakeIngredientIdsAsync(db, hits);
            var hit = hits.FirstOrDefault(intake.Contains);
            return hit == Guid.Empty ? null : ingredients[hit].Name;
        }

        private async Task<(Guid ReceiptId, bool AllAuto, string? Error)> CreateCoreAsync(GoodsReceiptCreateRequest request, List<string> warnings, bool validateOnly = false, bool counter = false)
        {
            {
                var db = _unitOfWork.DbContext;
                // Rà soát BE: khóa theo PO – 2 phiếu nhập cùng PO tạo cùng lúc không cùng qua kiểm "nhập vượt".
                await DbLocks.DocumentAsync(db, "PurchaseOrderReceipt", request.PurchaseOrderId);
                var po = await db.PurchaseOrder.AsNoTracking().FirstOrDefaultAsync(x => x.Id == request.PurchaseOrderId && !x.IsDeleted);
                var inputs = (request.ListLine ?? []).Where(l => l.ReceivedQuantity != 0).ToList();
                string? error = po == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : !PurchaseOrderStatus.Receivable.Contains(po.Status)
                        ? string.Format(ConstantHelper.Message.GoodsReceiptPoNotReceivable, po.PurchaseOrderNumber ?? po.PONo, PurchaseOrderStatus.Label(po.Status))
                    : inputs.Count == 0 || inputs.Any(l => l.ReceivedQuantity < 0) ? ConstantHelper.Message.GoodsReceiptNeedsLine
                    : await InventoryLotRules.CheckPlaceAsync(db, request.WarehouseId, null)
                    // KHO-3.6 (D-184 d): hàng NCC chỉ nhận vào kho nhận hàng – không nhận thẳng vào kho bảo quản (áp cả bot).
                    ?? (await IsKitchenStoreAsync(db, request.WarehouseId) ? ConstantHelper.Message.ReceivingKitchenStoreBlocked : null);
                var duplicate = inputs.GroupBy(l => l.PurchaseOrderLineId).FirstOrDefault(g => g.Count() > 1);
                if (error == null && duplicate != null)
                {
                    error = string.Format(ConstantHelper.Message.GoodsReceiptDuplicateLine, duplicate.Key);
                }
                var poLines = po == null ? new Dictionary<Guid, PurchaseOrderLine>() : await db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted).ToDictionaryAsync(l => l.Id);
                var ingredientIds = poLines.Values.Select(l => l.IngredientId).Distinct().ToList();
                var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                DateTime receiptDate = request.ReceiptDate ?? _clock.Now;
                if (error == null && await UnweighedPrepNameAsync(db, (request.ListLine ?? []).Select(l => (poLines.TryGetValue(l.PurchaseOrderLineId, out var pl) ? pl.IngredientId : Guid.Empty, l.ReceivedQuantity, l.SupplierDeclaredQuantity)), ingredients) is { } unweighed)
                {
                    error = string.Format(ConstantHelper.Message.ReceivingPrepNotWeighed, unweighed);
                }
                if (error == null)
                {
                    var totals = await PurchasingRules.ReceiptTotalsAsync(db, po!.Id);
                    foreach (var input in inputs)
                    {
                        if (!poLines.TryGetValue(input.PurchaseOrderLineId, out var poLine))
                        {
                            error = string.Format(ConstantHelper.Message.PurchaseOrderLineNotInOrder, input.PurchaseOrderLineId);
                            break;
                        }
                        string name = ingredients.GetValueOrDefault(poLine.IngredientId)?.Name ?? poLine.IngredientId.ToString();
                        var (received, pending) = totals.TryGetValue(poLine.IngredientId, out var t) ? t : (0m, 0m);
                        decimal allowed = poLine.Quantity * (1m + _rules.GoodsReceiptOverReceivePct / 100m) - received - pending;
                        if (input.ReceivedQuantity > allowed)
                        {
                            error = string.Format(ConstantHelper.Message.GoodsReceiptOverReceive, name, PurchasingRules.Qty(input.ReceivedQuantity), PurchasingRules.Qty(Math.Max(0m, allowed)),
                                PurchasingRules.Qty(poLine.Quantity), PurchasingRules.Qty(_rules.GoodsReceiptOverReceivePct));
                            break;
                        }
                        if (input.ManufactureDate != null && input.ExpiryDate != null && input.ManufactureDate.Value.Date > input.ExpiryDate.Value.Date)
                        {
                            error = string.Format(ConstantHelper.Message.GoodsReceiptDateInvalid, name);
                            break;
                        }
                        // XNK-1.5 (D-218 l): hạn dùng đã qua ngày nhận → chặn cứng (trả NCC); còn dưới 30 ngày → chỉ cảnh báo (hàng hạn ngắn tự nhiên – rau, thịt – không cảnh báo).
                        if (input.ExpiryDate is { } exp && exp.Date < receiptDate.Date)
                        {
                            error = string.Format(ConstantHelper.Message.XnkReceiveExpired, name, exp.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), receiptDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture));
                            break;
                        }
                        if (!validateOnly && input.ExpiryDate is { } near && (near.Date - receiptDate.Date).TotalDays < _rules.Receiving.NearExpiryWarnDays
                            && !(ingredients.GetValueOrDefault(poLine.IngredientId)?.ShelfLifeDays is int shelf && shelf > 0 && shelf < _rules.Receiving.NearExpiryWarnDays))
                        {
                            warnings.Add(string.Format(ConstantHelper.Message.XnkReceiveNearExpiry, name, near.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), (int)(near.Date - receiptDate.Date).TotalDays));
                        }
                        if (input.SupplierDeclaredQuantity is < 0)
                        {
                            error = ConstantHelper.Message.GoodsReceiptNeedsLine;
                            break;
                        }
                        var rule = PurchasingRules.ReceivingTempRuleOf(_rules, ingredients.GetValueOrDefault(poLine.IngredientId)?.StorageType);
                        string zoneIn = PurchasingRules.TempZone(rule, input.TemperatureC);
                        if ((counter || _rules.Qc.IsPostReview) && zoneIn == ReceivingTempZone.Reject && (input.Remark?.Trim().Length ?? 0) < 3)
                        {
                            error = string.Format(ConstantHelper.Message.ReceivingRejectRemarkRequired, name, PurchasingRules.Qty(input.TemperatureC!.Value), PurchasingRules.Qty(rule!.ConditionalMax));
                            break;
                        }
                        // QA-1.1 (D-190 b ②): POST_REVIEW – kho tự xử lý vùng có điều kiện: bắt buộc ghi khắc phục (không chờ QA).
                        if (_rules.Qc.IsPostReview && zoneIn == ReceivingTempZone.Conditional && (input.Remark?.Trim().Length ?? 0) < 3)
                        {
                            error = string.Format(ConstantHelper.Message.ReceivingConditionalRemarkRequired, name, PurchasingRules.Qty(input.TemperatureC!.Value), PurchasingRules.Qty(rule!.AcceptMax));
                            break;
                        }
                    }
                }
                if (error != null || validateOnly)
                {
                    return (Guid.Empty, false, error);
                }

                string number = await _documentNumberService.NextAsync(DocumentKind.GoodsReceipt, receiptDate.Date);
                var receipt = new GoodsReceipt
                {
                    Id = Guid.NewGuid(), ReceiptNumber = number, ReceiptNo = number, PurchaseOrderId = po!.Id, SupplierId = po.SupplierId, WarehouseId = request.WarehouseId,
                    ReceiptDate = receiptDate, Status = GoodsReceiptStatus.QcPending, SupplierInvoiceNo = string.IsNullOrWhiteSpace(request.SupplierInvoiceNo) ? null : request.SupplierInvoiceNo.Trim(),
                    Note = PurchasingRules.AppendNote($"Nhận theo PO {po.PurchaseOrderNumber ?? po.PONo}", request.Note),
                };
                // MA-1.7 (D-63): phiếu QC có số riêng QC-YYMMDD-NNNN (trước đây dùng chung số phiếu nhập).
                string inspectionNumber = await _documentNumberService.NextAsync(DocumentKind.QcInspection, receiptDate.Date);
                var inspection = new QcInspection { Id = Guid.NewGuid(), GoodsReceiptId = receipt.Id, InspectionDate = receiptDate, InspectionNumber = inspectionNumber };
                _unitOfWork.GoodsReceiptRepository.Add(receipt);
                _unitOfWork.QcInspectionRepository.Add(inspection);
                bool allAuto = true, allDecided = true, anyRejected = false;
                // QA-1.1 (D-190 b ①): POST_REVIEW – mọi nguyên liệu tự đánh giá theo ngưỡng (QcRequired = "Hậu kiểm ưu tiên", không chặn); phiếu QC để trống = chờ QA hậu kiểm.
                bool postReview = _rules.Qc.IsPostReview;
                var rejectNotes = new List<string>();
                foreach (var input in inputs)
                {
                    var poLine = poLines[input.PurchaseOrderLineId];
                    ingredients.TryGetValue(poLine.IngredientId, out var ingredient);
                    DateTime? expiry = input.ExpiryDate ?? (ingredient?.ShelfLifeDays is > 0 ? receiptDate.Date.AddDays(ingredient.ShelfLifeDays.Value) : null);
                    var tempRule = PurchasingRules.ReceivingTempRuleOf(_rules, ingredient?.StorageType);
                    string zone = PurchasingRules.TempZone(tempRule, input.TemperatureC);
                    // spec 7.3: không yêu cầu QC → tự đạt (PROPOSED); GAP-MAP-01 (anh chốt 07/12/2026): nhiệt độ nhận không bắt buộc – chưa đo vẫn tự đạt,
                    // đã đo thì phải trong vùng đạt.
                    bool autoPass = postReview
                        ? zone is ReceivingTempZone.Accept or ReceivingTempZone.NotChecked or ReceivingTempZone.Missing or ReceivingTempZone.Conditional
                        : ingredient?.QcRequired == false && zone is ReceivingTempZone.Accept or ReceivingTempZone.NotChecked or ReceivingTempZone.Missing;
                    // SCB-1.3 (#6): nhận tại quầy – vùng loại → tự Không đạt (không nhập kho), kho đã ghi nhận xét.
                    bool autoReject = (counter || postReview) && zone == ReceivingTempZone.Reject;
                    allAuto &= autoPass;
                    allDecided &= autoPass || autoReject;
                    anyRejected |= autoReject;
                    string? remark = autoReject
                        ? string.Format(ConstantHelper.Message.ReceivingAutoRejectRemark, PurchasingRules.Qty(input.TemperatureC!.Value), PurchasingRules.Qty(tempRule!.ConditionalMax)) + " – " + input.Remark!.Trim()
                        : null;
                    if (autoReject)
                    {
                        rejectNotes.Add($"{ingredient?.Name}: nhận {PurchasingRules.Qty(input.ReceivedQuantity)}, nhiệt độ {PurchasingRules.Qty(input.TemperatureC!.Value)} °C > {PurchasingRules.Qty(tempRule!.ConditionalMax)} °C ({input.Remark!.Trim()})");
                    }
                    var line = new GoodsReceiptLine
                    {
                        Id = Guid.NewGuid(), GoodsReceiptId = receipt.Id, IngredientId = poLine.IngredientId, Quantity = input.ReceivedQuantity,
                        ReceivedQuantity = input.ReceivedQuantity, AcceptedQuantity = autoPass ? input.ReceivedQuantity : 0m, RejectedQuantity = autoReject ? input.ReceivedQuantity : 0m,
                        UnitId = poLine.UnitId, UomId = poLine.UnitId, UnitCost = poLine.UnitPrice,
                        LotNumber = string.IsNullOrWhiteSpace(input.SupplierLotNumber) ? null : input.SupplierLotNumber.Trim(),
                        ManufactureDate = input.ManufactureDate, ExpiryDate = expiry, QualityStatus = autoPass ? IncomingQcResult.Dat : autoReject ? IncomingQcResult.KhongDat : null,
                        SupplierDeclaredQuantity = input.SupplierDeclaredQuantity,
                    };
                    _unitOfWork.GoodsReceiptLineRepository.Add(line);
                    _unitOfWork.QcInspectionLineRepository.Add(new QcInspectionLine
                    {
                        Id = Guid.NewGuid(), QCInspectionId = inspection.Id, IngredientId = poLine.IngredientId, GoodsReceiptLineId = line.Id,
                        Temperature = input.TemperatureC, ExpiryDate = expiry,
                        Criterion = tempRule != null
                            ? $"Nhiệt độ nhận ({ingredient?.StorageType}): đạt ≤ {PurchasingRules.Qty(tempRule.AcceptMax)} °C, có điều kiện ≤ {PurchasingRules.Qty(tempRule.ConditionalMax)} °C, lớn hơn → loại"
                            : null,
                        Result = autoPass ? IncomingQcResult.Dat : autoReject ? IncomingQcResult.KhongDat : null,
                        Remark = !autoPass ? remark
                            : !postReview ? "Nguyên liệu không yêu cầu QC – tự đạt"
                            : zone == ReceivingTempZone.Conditional ? "Nhận có điều kiện – khắc phục: " + input.Remark!.Trim()
                            : "Vận hành tự đánh giá theo ngưỡng – chờ QA hậu kiểm",
                    });
                    switch (zone)
                    {
                        case ReceivingTempZone.Conditional:
                            warnings.Add(string.Format(ConstantHelper.Message.ReceivingTempConditional, ingredient?.Name, PurchasingRules.Qty(input.TemperatureC!.Value),
                                PurchasingRules.Qty(tempRule!.AcceptMax), PurchasingRules.Qty(tempRule.ConditionalMax)));
                            break;
                        case ReceivingTempZone.Reject:
                            warnings.Add(string.Format(ConstantHelper.Message.ReceivingTempOutOfRange, ingredient?.Name, PurchasingRules.Qty(input.TemperatureC!.Value),
                                PurchasingRules.Qty(tempRule!.ConditionalMax)));
                            break;
                    }
                }
                if (allAuto)
                {
                    receipt.Status = GoodsReceiptStatus.Accepted;
                    inspection.Result = postReview ? null : IncomingQcResult.Dat;
                }
                else if (allDecided)
                {
                    // SCB-1.3: mọi dòng có kết quả tự động, có dòng tự Không đạt → phiếu tự kết luận (không cần QA quyết định chất lượng).
                    bool allRejected = inputs.All(i => PurchasingRules.TempZone(PurchasingRules.ReceivingTempRuleOf(_rules, ingredients.GetValueOrDefault(poLines[i.PurchaseOrderLineId].IngredientId)?.StorageType), i.TemperatureC) == ReceivingTempZone.Reject);
                    receipt.Status = allRejected ? GoodsReceiptStatus.Rejected : GoodsReceiptStatus.PartiallyAccepted;
                    inspection.Result = postReview ? null : allRejected ? IncomingQcResult.KhongDat : IncomingQcResult.DatMotPhan;
                }
                if (anyRejected && (receipt.Status == GoodsReceiptStatus.Rejected || receipt.Status == GoodsReceiptStatus.QcPending || !_rules.GoodsReceiptAutoPostAfterQc))
                {
                    // Không ghi sổ ngay (Không đạt cả phiếu / còn chờ QA dòng khác) → lập sự cố NCC ngay (hàm dùng chung; Post sau đó không lập trùng).
                    await SupplierIssueRules.EnsureAsync(_unitOfWork, po.SupplierId, po.Id, receipt.Id, ReceivingCode.IssueTypeTemperature, ReceivingCode.SeverityHigh,
                        $"Phiếu nhập {number} (PO {po.PurchaseOrderNumber ?? po.PONo}) – hàng tự Không đạt theo nhiệt độ nhận: " + string.Join("; ", rejectNotes), _clock.Now, _rules.SupplierIssueDueDays);
                }
                await _unitOfWork.GoodsReceiptRepository.CommitAsync(ConstantHelper.TypeSave.Insert);
                return (receipt.Id, allAuto || allDecided, null);
            }
        }

        /// <summary>Sau khi lập phiếu (đã commit): mọi dòng tự đạt → tự ghi sổ (UI-6.29); trả chi tiết phiếu + cảnh báo.</summary>
        private async Task<IResult<GoodsReceiptDetailModel>> AfterCreateAsync(Guid receiptId, bool allAuto, List<string> warnings)
        {
            {
                // UI-6.29 (D-110): mọi dòng tự đạt (không yêu cầu QC + nhiệt độ đạt) → tự ghi sổ ngay như sau kết luận QC (GoodsReceiptAutoPostAfterQc);
                // ghi sổ lỗi → giữ phiếu Đạt + cảnh báo, kho bấm Ghi sổ tay.
                // SCB-1.3: phiếu tự kết luận Không đạt cả phiếu → không tự ghi sổ (như QA kết luận Không đạt – sự cố NCC đã lập, trả hàng / ghi sổ tay).
                bool rejected = allAuto && await _unitOfWork.DbContext.GoodsReceipt.AsNoTracking().AnyAsync(r => r.Id == receiptId && r.Status == GoodsReceiptStatus.Rejected);
                if (allAuto && !rejected && _rules.GoodsReceiptAutoPostAfterQc)
                {
                    var posted = await Post(new GoodsReceiptPostRequest { Id = receiptId, Note = "Hệ thống tự ghi sổ – mọi dòng đã có kết quả tự động" });
                    if (posted.ResponseCode == 200 && posted.Data != null)
                    {
                        posted.Data.ListWarning.InsertRange(0, warnings);
                        return Result<GoodsReceiptDetailModel>.Success(posted.Data, ConstantHelper.Message.GoodsReceiptAutoPosted);
                    }
                    warnings.Add(string.Format(ConstantHelper.Message.QcAutoPostFailed, posted.ResponseMessage));
                }
                var detail = await DetailAsync(receiptId);
                detail!.ListWarning.AddRange(warnings);
                return Result<GoodsReceiptDetailModel>.Success(detail, ConstantHelper.Message.SaveSuccess);
            }
        }

        /// <summary>
        /// T15 (spec 7.4 post, BUSINESS_RULES §4, Pilot P6), 1 transaction – phiếu đã kết luận QC (Đạt / Đạt một phần / Không đạt):
        /// <list type="bullet">
        /// <item>mỗi dòng 1 lô <c>NL-YYMMDD-&lt;mã NCC&gt;-NN</c> (T11; NCC chưa có mã → hậu tố NCC) – QcStatus = kết quả QC; KHONG_DAT → lô Tạm giữ (bị chặn xuất,
        /// chỉ trả NCC / hủy), còn lại Khả dụng; số lô NCC ghi vào Note của lô;</item>
        /// <item>bút toán RECEIPT qua <c>InventoryLedgerService</c> CHỈ cho số đạt (DAT_MOT_PHAN chỉ nhập phần đạt; KHONG_DAT không nhập);</item>
        /// <item>TemperatureLog RECEIVING (gắn lô) cho dòng có nhiệt độ – ngưỡng theo kiểu bảo quản, IsWithinRange tính ở server;</item>
        /// <item>có dòng DAT_MOT_PHAN / KHONG_DAT → 1 SupplierIssue (QUALITY, hoặc TEMPERATURE nếu có dòng vượt nhiệt độ; High nếu có KHONG_DAT);</item>
        /// <item>phiếu → Đã ghi sổ; PO → Nhận một phần / Đã nhận đủ (theo số đạt).</item>
        /// </list>
        /// </summary>
        public async Task<IResult<GoodsReceiptDetailModel>> Post(GoodsReceiptPostRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                var db = _unitOfWork.DbContext;
                await DbLocks.DocumentAsync(db, "GoodsReceipt", request.Id); // Rà soát BE: 2 lần ghi sổ cùng lúc chạy lần lượt.
                var receipt = _unitOfWork.GoodsReceiptRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                var po = receipt?.PurchaseOrderId is { } poId ? await db.PurchaseOrder.AsNoTracking().FirstOrDefaultAsync(p => p.Id == poId && !p.IsDeleted) : null;
                // ACC-4 (D-131 h): kỳ kế toán đã khóa → chặn.
                if (receipt != null && await AccountingPeriodRules.LockedMessageAsync(_unitOfWork.DbContext, receipt.ReceiptDate, "ghi sổ phiếu nhận") is { } periodLocked)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<GoodsReceiptDetailModel>.Fail(periodLocked);
                }
                string? error = receipt == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : receipt.Status == GoodsReceiptStatus.QcPending ? ConstantHelper.Message.GoodsReceiptNotConcluded
                    : !GoodsReceiptStatus.Concluded.Contains(receipt.Status)
                        ? InvalidStatus(receipt, "ghi sổ phiếu nhập", GoodsReceiptStatus.Accepted, GoodsReceiptStatus.PartiallyAccepted, GoodsReceiptStatus.Rejected)
                    : po == null || !PurchaseOrderStatus.Receivable.Contains(po.Status)
                        ? string.Format(ConstantHelper.Message.GoodsReceiptPoNotReceivable, po?.PurchaseOrderNumber ?? po?.PONo, PurchaseOrderStatus.Label(po?.Status))
                    : await InventoryLotRules.CheckPlaceAsync(db, receipt.WarehouseId, request.StorageLocationId);
                var lines = receipt == null ? [] : _unitOfWork.GoodsReceiptLineRepository.GetAll().Where(l => l.GoodsReceiptId == receipt.Id && !l.IsDeleted).ToList();
                var ingredientIds = lines.Select(l => l.IngredientId).Distinct().ToList();
                var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
                if (error == null)
                {
                    var missing = lines.Where(l => IncomingQcResult.Normalize(l.QualityStatus) == null).Select(l => ingredients.GetValueOrDefault(l.IngredientId)?.Name).ToList();
                    if (missing.Count != 0)
                    {
                        error = string.Format(ConstantHelper.Message.QcLineMissing, string.Join(", ", missing));
                    }
                }
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<GoodsReceiptDetailModel>.Fail(error);
                }
                var supplier = await db.Supplier.AsNoTracking().FirstOrDefaultAsync(s => s.Id == receipt!.SupplierId);
                var qcLines = await (from q in db.QcInspectionLine.AsNoTracking()
                                     join i in db.QcInspection.AsNoTracking() on q.QCInspectionId equals i.Id
                                     where i.GoodsReceiptId == receipt!.Id && !i.IsDeleted && !q.IsDeleted && q.GoodsReceiptLineId != null
                                     select q).ToListAsync();
                string number = receipt!.ReceiptNumber ?? receipt.ReceiptNo ?? receipt.Id.ToString("N")[..8];
                string suffix = string.IsNullOrWhiteSpace(supplier?.Code) ? "NCC" : supplier!.Code!;
                Guid actor = _currentActor.RequireActor().UserId;
                DateTime now = _clock.Now;
                var issueLines = new List<string>();
                bool temperatureIssue = false;
                bool anyRejected = false;
                var created = new List<(GoodsReceiptLine Line, MaterialLot Lot, string Result)>();
                var xnkWarnings = new List<string>();
                // XNK-1.5 (D-218 l): đơn vị mua ≠ đơn vị kho → sổ kho + lô theo đơn vị kho (hệ số quy đổi / số kho đã nhập lúc nhận).
                var factors = await ReceivingUnits.LineFactorsAsync(db, _services.GetRequiredService<IUomConversionService>(), lines, ingredients, receipt.ReceiptDate);
                // XNK-1.5 (D-218 b): FULL – hàng tươi khai sai danh mục (thiếu cờ Cần sơ chế / mã đã sơ chế) → lô giữ chờ khai lại danh mục, không vào tồn dùng được.
                var held = _rules.Prep.IsFull
                    ? (await ReceivingCatalogRules.CheckAsync(db, [.. lines.Where(l => l.AcceptedQuantity > 0 && IncomingQcResult.Normalize(l.QualityStatus) != IncomingQcResult.KhongDat).Select(l => l.IngredientId).Distinct()]))
                    : [];

                // 1) Lô nội bộ NL- cho mọi dòng (kể cả KHONG_DAT – để truy xuất, trả NCC).
                foreach (var line in lines.OrderBy(l => l.CreatedDate))
                {
                    string result = IncomingQcResult.Normalize(line.QualityStatus)!;
                    ingredients.TryGetValue(line.IngredientId, out var ingredient);
                    string lotNumber = await _documentNumberService.NextAsync(DocumentKind.MaterialLot, receipt.ReceiptDate.Date, suffix);
                    var qc = qcLines.FirstOrDefault(q => q.GoodsReceiptLineId == line.Id);
                    var tempRule = PurchasingRules.ReceivingTempRuleOf(_rules, ingredient?.StorageType);
                    string zone = PurchasingRules.TempZone(tempRule, qc?.Temperature);
                    // T15.1: nhận có điều kiện nhiệt độ (không phải KHONG_DAT) → lô "ưu tiên dùng trước" (cột MaterialLot.UseFirst – GAP-COL-1) + sự cố NCC.
                    bool conditional = zone == ReceivingTempZone.Conditional && result != IncomingQcResult.KhongDat;
                    string? conditionalNote = conditional
                        ? (PurchasingRules.IsConditionalNote(qc?.Note) ? PurchasingRules.StripUseFirst(qc!.Note) : PurchasingRules.ConditionalNote(tempRule!, qc!.Temperature!.Value, false))
                        : null;
                    var lot = new MaterialLot
                    {
                        Id = Guid.NewGuid(), LotNumber = lotNumber, LotNo = lotNumber, IngredientId = line.IngredientId, SupplierId = receipt.SupplierId,
                        ManufactureDate = line.ManufactureDate, ExpiryDate = line.ExpiryDate, ReceivedDate = receipt.ReceiptDate, UnitCost = line.UnitCost,
                        QcStatus = result, QualityStatus = result, GoodsReceiptLineId = line.Id, UseFirst = conditional,
                        Status = result == IncomingQcResult.KhongDat ? MaterialLotStatus.OnHold : MaterialLotStatus.Available,
                        Note = PurchasingRules.AppendNote(
                            PurchasingRules.AppendNote($"Phiếu nhập {number}", string.IsNullOrWhiteSpace(line.LotNumber) ? null : $"Lô NCC: {line.LotNumber}"),
                            conditionalNote),
                    };
                    var (factor, _, unresolved) = factors[line.Id];
                    if (factor != 1m && line.UnitCost is { } buyCost)
                    {
                        lot.UnitCost = Math.Round(buyCost / factor, 6);
                    }
                    if (unresolved && line.AcceptedQuantity > 0)
                    {
                        var names = await db.UnitMeasure.AsNoTracking().Where(u => u.Id == ReceivingUnits.UnitOf(line) || u.Id == ingredient!.BaseUnitId).ToDictionaryAsync(u => u.Id, u => u.Name ?? u.Code);
                        xnkWarnings.Add(string.Format(ConstantHelper.Message.XnkReceiveNoConversion, ingredient?.Name, names.GetValueOrDefault(ReceivingUnits.UnitOf(line)), ingredient?.BaseUnitId is { } bu ? names.GetValueOrDefault(bu) : null));
                    }
                    if (result != IncomingQcResult.KhongDat && held.TryGetValue(line.IngredientId, out var problem))
                    {
                        lot.Status = MaterialLotStatus.OnHold;
                        lot.Note = PurchasingRules.AppendNote(lot.Note, ReceivingCatalogRules.HoldTag + " " + string.Format(ConstantHelper.Message.XnkCatalogLotHeld, problem.Text));
                    }
                    _unitOfWork.MaterialLotRepository.Add(lot);
                    line.LotId = lot.Id;
                    _unitOfWork.GoodsReceiptLineRepository.Update(line);
                    created.Add((line, lot, result));
                    if (result != IncomingQcResult.Dat || conditional)
                    {
                        anyRejected |= result == IncomingQcResult.KhongDat;
                        issueLines.Add($"{ingredient?.Name} – lô {lotNumber}: {IncomingQcResult.Label(result)}, nhận {PurchasingRules.Qty(line.ReceivedQuantity)}, đạt {PurchasingRules.Qty(line.AcceptedQuantity)}, trả {PurchasingRules.Qty(line.RejectedQuantity)}"
                            + (zone is ReceivingTempZone.Conditional or ReceivingTempZone.Reject ? $", nhiệt độ {PurchasingRules.Qty(qc!.Temperature!.Value)} °C ({ReceivingTempZone.Label(zone)})" : string.Empty)
                            + (string.IsNullOrWhiteSpace(qc?.Remark) ? string.Empty : $" ({qc.Remark})"));
                    }
                }
                await _unitOfWork.MaterialLotRepository.CommitAsync(ConstantHelper.TypeSave.Insert);

                // 2) Nhập kho phần đạt + nhiệt độ nhận hàng.
                foreach (var (line, lot, result) in created)
                {
                    ingredients.TryGetValue(line.IngredientId, out var ingredient);
                    if (line.AcceptedQuantity > 0)
                    {
                        var (factor, stockUnit, _) = factors[line.Id];
                        await _ledger.PostAsync(new InventoryPostRequest
                        {
                            TransactionType = "RECEIPT", TransactionNumber = number, WarehouseId = receipt.WarehouseId, StorageLocationId = request.StorageLocationId,
                            IngredientId = line.IngredientId, MaterialLotId = lot.Id, UnitId = factor == 1m && stockUnit == ReceivingUnits.UnitOf(line) ? line.UnitId : stockUnit,
                            QuantityIn = factor == 1m ? line.AcceptedQuantity : Math.Round(line.AcceptedQuantity * factor, 6),
                            UnitCost = factor == 1m || line.UnitCost == null ? line.UnitCost : Math.Round(line.UnitCost.Value / factor, 6),
                            ReferenceType = ReceivingCode.GoodsReceiptReference, ReferenceId = receipt.Id, TransactionDate = receipt.ReceiptDate,
                            Note = $"Nhập kho theo phiếu {number} – lô {lot.LotNumber} ({IncomingQcResult.Label(result)})",
                        });
                    }
                    var qc = qcLines.FirstOrDefault(q => q.GoodsReceiptLineId == line.Id);
                    if (qc?.Temperature is { } temperature)
                    {
                        decimal? max = PurchasingRules.MaxReceivingTemp(_rules, ingredient?.StorageType);
                        bool within = max == null || temperature <= max;
                        temperatureIssue |= !within;
                        _unitOfWork.TemperatureLogRepository.Add(new TemperatureLog
                        {
                            Id = Guid.NewGuid(), MaterialLotId = lot.Id, StorageLocationId = request.StorageLocationId, MeasurementType = ReceivingCode.ReceivingMeasurement,
                            TemperatureC = temperature, MaxAllowedC = max, IsWithinRange = within, MeasuredAt = receipt.ReceiptDate, SourceChannel = "MANUAL",
                            RecordedBy = actor, CorrectiveAction = within ? null : (qc.Remark ?? IncomingQcResult.Label(result)),
                        });
                    }
                }

                // 3) Sự cố NCC khi có dòng không đạt / đạt một phần.
                Guid? issueId = null;
                if (issueLines.Count != 0)
                {
                    // SCB-1.3 / D-163 d: hàm dùng chung – QA kết luận Không đạt có thể đã lập sự cố cùng phiếu → không lập trùng.
                    string description = $"Phiếu nhập {number} (PO {po!.PurchaseOrderNumber ?? po.PONo}): " + string.Join("; ", issueLines);
                    (issueId, _) = await SupplierIssueRules.EnsureAsync(_unitOfWork, receipt.SupplierId, po.Id, receipt.Id,
                        temperatureIssue ? ReceivingCode.IssueTypeTemperature : ReceivingCode.IssueTypeQuality,
                        anyRejected ? ReceivingCode.SeverityHigh : ReceivingCode.SeverityMedium, description, now, _rules.SupplierIssueDueDays);
                }

                receipt.Status = GoodsReceiptStatus.Posted;
                receipt.Note = PurchasingRules.AppendNote(receipt.Note, request.Note);
                _unitOfWork.GoodsReceiptRepository.Update(receipt);
                await _unitOfWork.GoodsReceiptRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                await _purchaseOrderService.RefreshReceiptStatusAsync(po!.Id);
                _unitOfWork.CommitTransaction();
                // KHO-3 (D-182 c): ghi sổ xong → tự giao sơ chế dòng cần sơ chế (trừ dòng Kho để lại); lỗi giao không làm hỏng lần ghi sổ.
                string message = ConstantHelper.Message.SaveSuccess;
                var give = await _services.GetRequiredService<IPrepOrderService>().GiveAfterReceiptPost(receipt.Id);
                if (give is { ResponseCode: 200 })
                {
                    message = give.ResponseMessage ?? message;
                }
                // XNK-1.5 (D-218 b, c): sau commit – lô khai sai → việc cho người quản danh mục; hàng khô vào tồn → cập nhật phiếu xuất ca (lỗi chỉ thành cảnh báo).
                await XnkAfterPostAsync(receipt, number, lines, ingredients, held, xnkWarnings);
                var detail = await DetailAsync(receipt.Id);
                detail!.SupplierIssueId = issueId ?? detail.SupplierIssueId;
                if (give is { ResponseCode: not 200 })
                {
                    detail.ListWarning.Add(give.ResponseMessage ?? string.Empty);
                }
                detail.ListWarning.AddRange(xnkWarnings);
                return Result<GoodsReceiptDetailModel>.Success(detail, message);
            }
            catch (BusinessRuleException ex)
            {
                _unitOfWork.RollbackTransaction();
                return Result<GoodsReceiptDetailModel>.Fail(ex.Message);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Post: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>T15: hủy phiếu nhập chưa ghi sổ (Chờ QC / đã kết luận) – lý do bắt buộc (PROPOSED – GAP-PUR-05). Phiếu đã ghi sổ: sửa bằng bút toán đảo / trả NCC (sau Pilot).</summary>
        public async Task<IResult<GoodsReceiptDetailModel>> Cancel(PurchaseCancelRequest request)
        {
            using var tran = await _unitOfWork.OpenTransaction();
            try
            {
                string? reason = request.Reason?.Trim();
                await DbLocks.DocumentAsync(_unitOfWork.DbContext, "GoodsReceipt", request.Id); // Rà soát BE: hủy và ghi sổ cùng lúc chạy lần lượt.
                var receipt = _unitOfWork.GoodsReceiptRepository.GetSingle(x => x.Id == request.Id && !x.IsDeleted);
                // ACC-4 (D-131 h): kỳ kế toán đã khóa → chặn.
                if (receipt != null && await AccountingPeriodRules.LockedMessageAsync(_unitOfWork.DbContext, receipt.ReceiptDate, "hủy phiếu nhận") is { } periodLocked)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<GoodsReceiptDetailModel>.Fail(periodLocked);
                }
                string? error = string.IsNullOrEmpty(reason) || reason.Length < 3 ? ConstantHelper.Message.CancelReasonRequired
                    : receipt == null ? ConstantHelper.Message.RecordNotFoundMessage
                    : receipt.Status != GoodsReceiptStatus.QcPending && !GoodsReceiptStatus.Concluded.Contains(receipt.Status)
                        ? InvalidStatus(receipt, "hủy phiếu nhập", GoodsReceiptStatus.QcPending, GoodsReceiptStatus.Accepted, GoodsReceiptStatus.PartiallyAccepted, GoodsReceiptStatus.Rejected)
                    : null;
                if (error != null)
                {
                    _unitOfWork.RollbackTransaction();
                    return Result<GoodsReceiptDetailModel>.Fail(error);
                }
                receipt!.Status = GoodsReceiptStatus.Cancelled;
                receipt.Note = PurchasingRules.AppendNote(receipt.Note, "Hủy: " + reason);
                _unitOfWork.GoodsReceiptRepository.Update(receipt);
                await _unitOfWork.GoodsReceiptRepository.CommitAsync(ConstantHelper.TypeSave.Update);
                _unitOfWork.CommitTransaction();
                return Result<GoodsReceiptDetailModel>.Success(await DetailAsync(receipt.Id), ConstantHelper.Message.SaveSuccess);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " Cancel: ", ex.ToString()));
                _unitOfWork.RollbackTransaction();
                throw;
            }
        }

        /// <summary>Chi tiết phiếu nhập (spec 7.4 / 9.1 GET): dòng + số đặt, kết quả QC, nhiệt độ + ngưỡng + gợi ý kết quả, lô đã tạo, thao tác được phép.</summary>
        public async Task<IResult<GoodsReceiptDetailModel>> GetDetail(Guid id)
        {
            try
            {
                var detail = await DetailAsync(id);
                await XnkActorRules.FillReceiptAsync(_unitOfWork.DbContext, detail); // XNK-1.7 (D-218 i): người làm
                return detail == null
                    ? Result<GoodsReceiptDetailModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage)
                    : Result<GoodsReceiptDetailModel>.Success(detail, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetDetail: ", ex.ToString()));
                throw;
            }
        }

        /// <summary>UI-6 (D-80): trang chi tiết toàn màn phiếu nhập – dùng lại DetailAsync (GetDetail) + số dòng loại / lệch nhiệt độ + số lô + giá trị nhận / đạt.</summary>
        public async Task<IResult<GoodsReceiptOverviewModel>> GetOverview(Guid id)
        {
            try
            {
                var detail = await DetailAsync(id);
                await XnkActorRules.FillReceiptAsync(_unitOfWork.DbContext, detail); // XNK-1.7 (D-218 i): người làm ở trang chi tiết
                if (detail == null)
                {
                    return Result<GoodsReceiptOverviewModel>.Fail(ConstantHelper.Message.RecordNotFoundMessage);
                }
                var lines = detail.ListLine;
                return Result<GoodsReceiptOverviewModel>.Success(new GoodsReceiptOverviewModel
                {
                    Detail = detail, LineCount = lines.Count,
                    RejectedLineCount = lines.Count(l => l.RejectedQuantity > 0 || string.Equals(l.QualityStatus, IncomingQcResult.KhongDat, StringComparison.OrdinalIgnoreCase)),
                    TemperatureIssueCount = lines.Count(l => l.TemperatureZone is ReceivingTempZone.Conditional or ReceivingTempZone.Reject),
                    LotCount = lines.Count(l => l.MaterialLotId != null),
                    ReceivedValue = lines.Sum(l => l.ReceivedQuantity * (l.UnitCost ?? 0m)),
                    AcceptedValue = lines.Sum(l => l.AcceptedQuantity * (l.UnitCost ?? 0m)),
                }, ConstantHelper.Message.GetAllSuccessfully);
            }
            catch (Exception ex)
            {
                Log.Error(string.Concat("[", GetType().Name, "]", " GetOverview: ", ex.ToString()));
                throw;
            }
        }

        public async Task<GoodsReceiptDetailModel?> DetailAsync(Guid id)
        {
            var db = _unitOfWork.DbContext;
            var receipt = await db.GoodsReceipt.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted);
            if (receipt == null)
            {
                return null;
            }
            var lines = await db.GoodsReceiptLine.AsNoTracking().Where(l => l.GoodsReceiptId == id && !l.IsDeleted).OrderBy(l => l.CreatedDate).ToListAsync();
            var inspection = await db.QcInspection.AsNoTracking().Where(q => q.GoodsReceiptId == id && !q.IsDeleted).OrderByDescending(q => q.CreatedDate).FirstOrDefaultAsync();
            var qcLines = inspection == null ? [] : await db.QcInspectionLine.AsNoTracking().Where(q => q.QCInspectionId == inspection.Id && !q.IsDeleted).ToListAsync();
            var po = receipt.PurchaseOrderId is { } poId ? await db.PurchaseOrder.AsNoTracking().FirstOrDefaultAsync(p => p.Id == poId) : null;
            var poLines = po == null ? [] : await db.PurchaseOrderLine.AsNoTracking().Where(l => l.PurchaseOrderId == po.Id && !l.IsDeleted).ToListAsync();
            var ingredientIds = lines.Select(l => l.IngredientId).Distinct().ToList();
            var unitIds = lines.Select(l => l.UnitId).Distinct().ToList();
            var lotIds = lines.Where(l => l.LotId != null).Select(l => l.LotId!.Value).ToList();
            var ingredients = await db.Ingredient.AsNoTracking().Where(i => ingredientIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);
            var units = await db.UnitMeasure.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name);
            var lots = await db.MaterialLot.AsNoTracking().Where(l => lotIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id);
            var supplier = await db.Supplier.AsNoTracking().FirstOrDefaultAsync(s => s.Id == receipt.SupplierId);
            var warehouse = await db.Warehouse.AsNoTracking().Where(w => w.Id == receipt.WarehouseId).Select(w => w.Name).FirstOrDefaultAsync();
            // SCB-1.3: sự cố NCC của phiếu (FE chỉ báo theo danh sách này) + dòng đã giao sơ chế.
            var issues = await db.SupplierIssue.AsNoTracking().Where(s => s.GoodsReceiptId == id && !s.IsDeleted).OrderBy(s => s.CreatedDate)
                .Select(s => new { s.Id, s.IssueType }).ToListAsync();
            var lineIdList = lines.Select(l => l.Id).ToList();
            var prepByLine = (await (from pl in db.PrepOrderLine.AsNoTracking()
                                     join p in db.PrepOrder.AsNoTracking() on pl.PrepOrderId equals p.Id
                                     where !pl.IsDeleted && !p.IsDeleted && p.Status != PrepOrderStatus.Cancelled && pl.GoodsReceiptLineId != null && lineIdList.Contains(pl.GoodsReceiptLineId.Value)
                                     select new { LineId = pl.GoodsReceiptLineId!.Value, p.PrepOrderNumber }).ToListAsync())
                .GroupBy(x => x.LineId).ToDictionary(g => g.Key, g => g.First().PrepOrderNumber);
            var withPrepped = (await db.Ingredient.AsNoTracking()
                .Where(i => !i.IsDeleted && i.SourceIngredientId != null && ingredientIds.Contains(i.SourceIngredientId.Value) && i.ProcessState == IngredientService.ProcessStates.Prepped)
                .Select(i => i.SourceIngredientId!.Value).ToListAsync()).ToHashSet();
            var detail = new GoodsReceiptDetailModel
            {
                GoodsReceipt = receipt, StatusName = GoodsReceiptStatus.Label(receipt.Status), PurchaseOrderNumber = po?.PurchaseOrderNumber ?? po?.PONo,
                SupplierCode = supplier?.Code, SupplierName = supplier?.Name, WarehouseName = warehouse,
                QcInspectionId = inspection?.Id, InspectionNumber = inspection?.InspectionNumber, QcResult = inspection?.Result, QcResultName = IncomingQcResult.Label(inspection?.Result),
                SupplierIssueId = issues.Select(s => (Guid?)s.Id).FirstOrDefault(),
                ListIssue = [.. issues.Select(s => new ReceivingIssueModel
                {
                    Id = s.Id, IssueType = s.IssueType, IssueTypeName = SupplierIssueRules.TypeName(s.IssueType), GoodsReceiptId = id, PurchaseOrderNumber = po?.PurchaseOrderNumber ?? po?.PONo,
                })],
            };
            foreach (var l in lines)
            {
                ingredients.TryGetValue(l.IngredientId, out var ingredient);
                var qc = qcLines.FirstOrDefault(q => q.GoodsReceiptLineId == l.Id);
                var poLine = poLines.FirstOrDefault(p => p.IngredientId == l.IngredientId);
                var tempRule = PurchasingRules.ReceivingTempRuleOf(_rules, ingredient?.StorageType);
                decimal? max = tempRule?.AcceptMax;
                string zone = PurchasingRules.TempZone(tempRule, qc?.Temperature);
                MaterialLot? lot = l.LotId is { } lotId ? lots.GetValueOrDefault(lotId) : null;
                detail.ListLine.Add(new GoodsReceiptLineDetailModel
                {
                    Id = l.Id, PurchaseOrderLineId = poLine?.Id, IngredientId = l.IngredientId, IngredientCode = ingredient?.Code, IngredientName = ingredient?.Name,
                    StorageType = ingredient?.StorageType, UnitId = l.UnitId, UnitName = units.GetValueOrDefault(l.UnitId), OrderedQuantity = poLine?.Quantity,
                    ReceivedQuantity = l.ReceivedQuantity, AcceptedQuantity = l.AcceptedQuantity, RejectedQuantity = l.RejectedQuantity, UnitCost = l.UnitCost,
                    SupplierLotNumber = l.LotNumber, ManufactureDate = l.ManufactureDate, ExpiryDate = l.ExpiryDate,
                    QcInspectionLineId = qc?.Id, QualityStatus = l.QualityStatus, QualityStatusName = IncomingQcResult.Label(l.QualityStatus),
                    Temperature = qc?.Temperature, MaxAllowedTemperature = max,
                    TemperatureWithinRange = qc?.Temperature is { } temp && max != null ? temp <= max : null,
                    ConditionalMaxTemperature = tempRule?.ConditionalMax, TemperatureZone = zone, TemperatureZoneName = ReceivingTempZone.Label(zone),
                    NoThawConfirmationRequired = zone == ReceivingTempZone.Conditional && tempRule!.RequireNoThawConfirmation,
                    UseFirst = lot != null ? lot.UseFirst : PurchasingRules.IsConditionalNote(qc?.Note),
                    SuggestedResult = PurchasingRules.SuggestResult(zone, l.ExpiryDate, receipt.ReceiptDate),
                    Weight = qc?.Weight, Appearance = qc?.Appearance, Packaging = qc?.Packaging, Remark = qc?.Remark,
                    MaterialLotId = lot?.Id, LotNumber = lot?.LotNumber ?? lot?.LotNo, LotStatus = lot?.Status,
                    SupplierDeclaredQuantity = l.SupplierDeclaredQuantity, DeclaredDifference = l.SupplierDeclaredQuantity is { } dq ? l.ReceivedQuantity - dq : null,
                    RequiresPrep = ingredient?.RequiresPrep == true && ingredient.ProcessState == IngredientService.ProcessStates.Raw, PrepOrderNumber = prepByLine.GetValueOrDefault(l.Id), HasPreppedForm = withPrepped.Contains(l.IngredientId),
                });
            }
            detail.CanSendToPrep = _rules.Prep.Enabled && receipt.Status == GoodsReceiptStatus.Posted
                && detail.ListLine.Any(l => l.RequiresPrep && l.HasPreppedForm && l.PrepOrderNumber == null && l.MaterialLotId != null && l.AcceptedQuantity > 0);
            if (detail.CanSendToPrep)
            {
                detail.AllowedActions.Add("prep");
            }
            switch (receipt.Status)
            {
                case GoodsReceiptStatus.QcPending:
                    detail.AllowedActions.AddRange(["conclude", "cancel"]);
                    break;
                case GoodsReceiptStatus.Accepted:
                case GoodsReceiptStatus.PartiallyAccepted:
                case GoodsReceiptStatus.Rejected:
                    detail.AllowedActions.AddRange(["conclude", "post", "cancel"]);
                    break;
            }
            return detail;
        }
    }
}
