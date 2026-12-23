using AppDelicare.Data.Interface;
using AppDelicare.Model.Entity;
using AppDelicare.Model.Request;
using AppDelicare.Model.SearchRequest;
using AppDelicare.Model.ViewModels;
using AppDelicare.Model.Model;
using AppDelicare.Model.Request.Custom;
using System;
using System.Threading.Tasks;

namespace AppDelicare.Services.Interface
{
    public partial interface IMaterialIssueService
    {
        /// <summary>BIZ-2.5: nhóm phiếu xuất theo ca (IssueKind = SHIFT, nhóm theo kế hoạch × ca) từ ngày cho trước.</summary>
        public Task<IResults<AppDelicare.Model.Model.MaterialIssueShiftGroupModel>> GetShiftGroups(DateTime? fromDate);
        /// <summary>BIZ-2.5: ghi sổ mọi phiếu Nháp của ca.</summary>
        public Task<IResult<int>> PostShift(AppDelicare.Model.Request.Custom.MaterialIssueShiftRequest request);
        public Task<IResults<MaterialIssueViewModel>> GetAll(MaterialIssueSearchRequest request);
        public Task<IResult<bool>> Save(MaterialIssueRequest request, string typeSave);
        public IResults<MaterialIssue> GetAllData();
        public Task<IResult<MaterialIssue>> GetById(Guid id);
        /// <summary>T16: gợi ý lô FEFO / FIFO cho 1 nguyên liệu.</summary>
        public Task<IResult<LotSuggestionModel>> SuggestLots(MaterialIssueSuggestRequest request);
        /// <summary>T16: tạo phiếu xuất Nháp (số PH-, kiểm lô, cảnh báo FEFO).</summary>
        public Task<IResult<MaterialIssueDetailModel>> Create(MaterialIssueCreateRequest request);
        /// <summary>T16: ghi sổ phiếu xuất (ISSUE), Draft → Issued.</summary>
        public Task<IResult<MaterialIssueDetailModel>> Post(InventoryDocumentActionRequest request);

        /// <summary>LOTX-1: lập + ghi sổ 1 bước – phiếu chỉ còn dòng hàng tươi chưa quét lô → giữ Nháp, trả cảnh báo (không lỗi); còn lại = <see cref="Post"/>.</summary>
        public Task<IResult<MaterialIssueDetailModel>> PostOrKeepDraft(Guid id, string? note = null);
        /// <summary>LOT-TAG-1 (D-152 e, f): quét tem lô trên phiếu xuất Nháp – xác nhận / đổi lô (lệch FEFO cần lý do).</summary>
        public Task<IResult<AppDelicare.Model.Model.MaterialIssueScanModel>> ScanLot(AppDelicare.Model.Model.MaterialIssueScanRequest request);
        /// <summary>LOT-TAG-1: thống kê dòng xuất chưa quét tem / lệch FEFO.</summary>
        public Task<IResult<AppDelicare.Model.Model.LotScanStatsModel>> GetLotScanStats(int? days);
        /// <summary>T16: hủy phiếu xuất (đã xuất → bút toán đảo).</summary>
        public Task<IResult<MaterialIssueDetailModel>> Cancel(MaterialIssueCancelRequest request);
        /// <summary>T16: chi tiết phiếu xuất.</summary>
        public Task<IResult<MaterialIssueDetailModel>> GetDetail(Guid id);
        /// <summary>XK-1 (D-195): sửa dòng / lô / số phiếu xuất Nháp (+ ghi sổ ngay nếu Post).</summary>
        public Task<IResult<MaterialIssueDetailModel>> UpdateDraft(MaterialIssueUpdateDraftRequest request);
        /// <summary>XK-1 (D-195 e): bếp xin xuất thêm = phiếu Bổ sung Nháp chưa chọn lô (gọi trong transaction của ProductionBatchService).</summary>
        public Task<IResult<MaterialIssueDetailModel>> CreateExtraRequestAsync(Guid batchId, Guid warehouseId, string reason, List<MaterialIssueCreateLineRequest> lines);
        /// <summary>XNK-1.3 (D-218 g): các ca của ngày – phiếu đã ghi sổ chờ bếp nhận / đã nhận (Bếp hôm nay).</summary>
        public Task<IResults<KitchenShiftReceiveModel>> GetKitchenShifts(DateTime date);
        /// <summary>XNK-1.3 (D-218 g, i): bếp nhận một lần cho cả ca – ghi người nhận, giờ nhận lên từng phiếu, số nhận lên từng dòng; người sau bấm → báo đã nhận.</summary>
        public Task<IResult<KitchenShiftReceiveResultModel>> KitchenReceiveShift(KitchenShiftReceiveRequest request);
        /// <summary>XNK-1.3 (D-218 h): dòng bếp nhận lệch cho kho xử lý.</summary>
        public Task<IResults<KitchenIssueDiffModel>> GetKitchenDiffs(DateTime? fromDate, bool onlyOpen);
        /// <summary>XNK-1.3 (D-218 h): kho xử lý dòng lệch – Kho xuất sai (bút toán điều chỉnh) / Hao hụt (lý do).</summary>
        public Task<IResult<string>> ResolveKitchenDiff(KitchenIssueDiffResolveRequest request);
    }
}
