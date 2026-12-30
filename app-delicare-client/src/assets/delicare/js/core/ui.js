/* DELICARE – Thành phần giao diện dùng chung: badge, bảng dữ liệu, modal, drawer, toast, form, truy vết DB */
(function () {
  const U = UTIL, esc = U.esc, I = U.icon;
  const COLOR = {
    green: 'Active Approved Published Locked Passed PASS DELIVERED Delivered Completed Closed Posted Reconciled Matched Resolved Succeeded Success Processed Available OK Confirmed CheckedIn Issued Packed Accepted APPROVE Loaded CHECK_IN',
    orange: 'Pending PendingApproval Waiting Submitted QCPending HOLD OnHold InProgress Loading PartiallyReceived PartiallyAccepted PartiallyIssued Variance Shortage Queued Received Open Requested Counting Cooking Medium Running PARTIAL Maintenance SHORTAGE DIRTY',
    blue: 'InProduction InTransit DISPATCHED ARRIVED LOADED Released Sent Arrived Packing Reserved Returned Inspected Calculated Sufficient Expected CHECK_OUT',
    red: 'Rejected REJECT Failed FAILED Cancelled Expired Absent Error Terminated High DAMAGED REJECTED FAIL Revoked',
    purple: 'Converted Superseded'
  };
  const CMAP = {}; Object.entries(COLOR).forEach(([c, s]) => s.split(' ').forEach(k => CMAP[k] = c));
  const UI = {};
  // RESP-1.2 (D-156 d, g): bàn phím ảo trên điện thoại / máy tính bảng. --dc-vvh = chiều cao phần nhìn thấy (hộp thoại toàn màn co theo,
  // chân nút Lưu luôn trên bàn phím); body.dc-kb khi bàn phím đang mở (CSS thu nút robot / thanh hàng loạt); ô đang nhập trong
  // hộp thoại / ngăn chi tiết tự cuộn ra giữa.
  if (window.visualViewport) {
    const vv = window.visualViewport;
    const sync = () => { document.documentElement.style.setProperty('--dc-vvh', Math.round(vv.height) + 'px'); document.body && document.body.classList.toggle('dc-kb', innerHeight - vv.height * (vv.scale || 1) > 120); };
    vv.addEventListener('resize', sync); sync();
  }
  document.addEventListener('focusin', e => {
    const t = e.target;
    if (!t || !t.matches || !t.matches('input, select, textarea') || !matchMedia('(pointer:coarse)').matches || !t.closest('.modal-body, .drawer-body')) return;
    setTimeout(() => { try { t.scrollIntoView({ block: 'center', behavior: 'smooth' }); } catch (x) { /* trình duyệt cũ */ } }, 300);
  });
  // D-88 (FIX-1.5 – bản đầu, UI-6.10 rà đủ): từ điển trạng thái dùng chung khi bảng / cột chưa có định nghĩa riêng – không in mã tiếng Anh.
  UI.STATUS_VI = {
    PICKED: 'Nhận suất lên xe', TRAY_RETURN: 'Thu khay', TRAY_LEFT: 'Khay để lượt sau', FINISHED: 'Kết thúc chuyến', CORRECTED: 'Cập nhật lại số', RECOUNT: 'Đếm lại trên xe', ORDER_CHANGED: 'Đơn đổi số', ORDER_KEEP: 'Giữ số kế hoạch', ORDER_ACK: 'Cập nhật theo đơn', // GV-1 (D-213): sự kiện chuyến mới
    Active: 'Đang hoạt động', Inactive: 'Ngừng hoạt động', Draft: 'Nháp', Submitted: 'Đã gửi', Pending: 'Chờ xử lý', Approved: 'Đã duyệt', Rejected: 'Từ chối',
    Cancelled: 'Đã hủy', Canceled: 'Đã hủy', Confirmed: 'Đã xác nhận', Locked: 'Đã chốt', Published: 'Đã công bố', Superseded: 'Bị thay thế', Expired: 'Hết hiệu lực',
    Open: 'Đang mở', Closed: 'Đã đóng', InProgress: 'Đang thực hiện', Completed: 'Hoàn thành', Delivered: 'Đã giao', Failed: 'Thất bại', OnHold: 'Tạm giữ', Hold: 'Tạm giữ',
    Passed: 'Đạt', Pass: 'Đạt', Fail: 'Không đạt', Success: 'Thành công', Succeeded: 'Thành công', Skipped: 'Bỏ qua', Running: 'Đang chạy', Started: 'Đang chạy', Queued: 'Chờ gửi', Read: 'Đã đọc', Sent: 'Đã gửi',
    Received: 'Đã nhận', InTransit: 'Đang chuyển', Processed: 'Đã xử lý', Ignored: 'Bỏ qua', Linked: 'Đã liên kết', Revoked: 'Đã thu hồi', Unlinked: 'Đã gỡ liên kết', Resigned: 'Nghỉ việc', Suspended: 'Tạm ngừng',
    New: 'Mới', Planned: 'Kế hoạch', Released: 'Đã phát hành', Available: 'Khả dụng', Reserved: 'Đã giữ chỗ', Consumed: 'Đã dùng hết', Returned: 'Đã trả', Packed: 'Đã đóng gói',
    Paid: 'Đã thanh toán', Unpaid: 'Chưa thanh toán', Valid: 'Hợp lệ', Invalid: 'Không hợp lệ', Error: 'Lỗi', Warning: 'Cảnh báo', Info: 'Thông tin',
    DAT: 'Đạt', KHONG_DAT: 'Không đạt', TAM_GIU: 'Tạm giữ', PASS: 'Đạt', FAIL: 'Không đạt', HOLD: 'Tạm giữ', REJECT: 'Loại', DIRTY: 'Bẩn', DAMAGED: 'Hỏng', CLEAN: 'Sạch', GOOD: 'Tốt', DELIVERY: 'Giao hàng', CORE: 'Lõi', RECEIVING: 'Nhận hàng', STORAGE: 'Bảo quản', Duplicate: 'Trùng lặp', SANG: 'Sáng', TRUA: 'Trưa', TOI: 'Tối', DEM: 'Đêm',
    PendingApproval: 'Chờ duyệt', Terminated: 'Chấm dứt', READY: 'Sẵn sàng', PENDING_SOURCE: 'Chờ nghiệp vụ gốc', WAITING_AMIS: 'Chờ lập trên AMIS', CREATED_ON_AMIS: 'Đã lập trên AMIS', ERROR: 'Lỗi', CHANGED: 'Đã sửa – cần điều chỉnh', Exported: 'Đã tải Excel', MarkedCreated: 'Đánh dấu đã lập trên AMIS', Obsolete: 'Hết dùng', Posted: 'Đã ghi sổ', Issued: 'Đã xuất', Matched: 'Khớp', Variance: 'Chênh lệch',
    Added: 'Thêm', Modified: 'Sửa', Deleted: 'Xóa', Download: 'Tải xuống', Login: 'Đăng nhập', Logout: 'Đăng xuất',
    RoleSaveMany: 'Đổi quyền', ResignScheduled: 'Hẹn nghỉ việc', ResignCancelled: 'Hủy hẹn nghỉ việc', Resign: 'Nghỉ việc', ConfirmValid: 'Xác nhận hợp lệ', StatusChange: 'Đổi trạng thái', // UI-6.48 (hồi quy UI-6.49): mã hành động nhật ký mới
    // FIX-E2E-1.6 (#75): mã hành động nhật ký thay đổi (AuditChange.Action)
    Created: 'Tạo', Updated: 'Sửa', Update: 'Sửa', Saved: 'Lưu', Imported: 'Nhập file', Export: 'Xuất file', Print: 'In', MenuSync: 'Đồng bộ menu', AutoApprove: 'Tự duyệt', Manifest: 'Lập bảng kê', Executed: 'Đã thực hiện', Override: 'Ghi đè', Decide: 'Quyết định duyệt', ChangePasswordOnBehalf: 'Đổi mật khẩu hộ', ZaloLinkCode: 'Mã liên kết Zalo', AttendanceQrRotate: 'Đổi mã QR chấm công', AttendancePointSave: 'Lưu điểm chấm công', WEEK_ZERO: 'Xác nhận tuần 0 suất', SCB1_RequiresPrep: 'Đổi cần sơ chế', ORGLOC1_WorkstationKind: 'Đổi loại vị trí', UI655_GroupBlock: 'Đổi khối nhóm quyền',
    Low: 'Thấp', Medium: 'Trung bình', High: 'Cao', Critical: 'Nghiêm trọng', // FIX-E2E-1.6 (#30): mức độ phản ánh / sự cố
    Inbound: 'Đến', Outbound: 'Đi', IN: 'Đến', OUT: 'Đi', true: 'Có', false: 'Không',
    // GOLIVE-1.3 (IT-3.19-1): mã trạng thái nhật ký tích hợp (đăng ký tuần / gửi NCC / báo suất / bot từ chối sau giờ chốt) – khớp StatusLabels.Common.
    SENT: 'Đã gửi', AUTO: 'Hệ thống tự xác nhận', KD: 'Kinh doanh xác nhận thay khách', REFUSED: 'Bot từ chối', CONFIRMED: 'Đã xác nhận', CLOSED: 'Đã đóng', AGREE: 'Khách đồng ý', EDIT: 'Khách sửa số',
    Denied: 'Bị từ chối', Recorded: 'Đã ghi nhận', RAW: 'Thô', PREPPED: 'Đã sơ chế', COOKED: 'Đã nấu', MEASURE: 'Chỉ đo hao hụt', FULL: 'Đầy đủ', // SCB-1 (D-161): dạng nguyên liệu / chế độ phiếu sơ chế
    // AI-2 / AI-4 (D-133): nhật ký agent – bị từ chối quyền / sự cố gấp đã ghi (chưa đẩy Hermes)
  };
  // UI-6.10 (D-88): Active / Inactive một cách gọi duy nhất – bỏ biến thể cũ của danh mục (Hoạt động, Đang áp dụng, Ngừng, Không hoạt động).
  const UNIFY = { Active: ['Hoạt động', 'Đang áp dụng', 'Active'], Inactive: ['Ngừng', 'Không hoạt động', 'Ngừng áp dụng', 'Inactive'] };
  UI.statusVi = (t, col, v) => { const d = t && Store.statusDef(t, col); if (d) { const i = d.codes.indexOf(v); if (i >= 0 && d.vi[i]) return UNIFY[v] && UNIFY[v].includes(d.vi[i]) ? UI.STATUS_VI[v] : d.vi[i]; } return v != null && Object.prototype.hasOwnProperty.call(UI.STATUS_VI, v) ? UI.STATUS_VI[v] : (t && v != null && /^[A-Z][a-zA-Z]+$/.test(String(v)) && window.DC_HOST && /localhost|127.0.0.1/.test(location.host) ? '(chưa dịch: ' + v + ')' : v); };
  UI.badge = (v, t, col) => v === null || v === undefined || v === '' ? '<span class="muted">–</span>' : `<span class="badge ${CMAP[v] || 'gray'}" title="${esc(t && !Store.isLive ? t + '.' + col + ' = ' + v : (t ? UI.statusVi(t, col, v) : v))}">${esc(UI.statusVi(t, col, v))}</span>`;
  UI.tag = (v, c) => `<span class="tag ${c || ''}">${esc(v)}</span>`;
  // ---------- Hiển thị giá trị theo kiểu cột ----------
  UI.val = (t, col, v, row) => {
    const m = Store.colmeta[t] && Store.colmeta[t][col];
    if (v === null || v === undefined || v === '') return '<span class="muted">–</span>';
    if (!m) return esc(v);
    // UI-6.10 (D-88): nhật ký – tên bảng / hành động tiếng Việt.
    if (col === 'EntityName') return esc(UI.tableVi(v));
    if (col === 'JobCode' && UI.JOB_VI && UI.JOB_VI[v]) return esc(UI.JOB_VI[v]);
    if (/Message$/.test(col) && typeof v === 'string' && /KPI_(DAILY|MONTHLY)/.test(v)) v = v.replace(/KPI_DAILY/g, 'chỉ số ngày').replace(/KPI_MONTHLY/g, 'chỉ số tháng');
    if (t === 'AuditChange' && col === 'Action') return esc(UI.STATUS_VI[v] || v);
    // Lỗi UAT 2026-11-21: cột mã danh mục tham chiếu (ReferenceLists) hiện nhãn tiếng Việt.
    if (Store.isRefCol(t, col)) return UI.tag(UI.statusVi(t, col, v));
    if (m.usage.startsWith('Trạng thái') || ['MealType', 'TransactionType', 'CountType', 'WasteType', 'Severity', 'EventType', 'CustomerType', 'SupplierType', 'WarehouseType', 'StorageType', 'UnitType', 'BusinessType', 'DomainCode', 'LeaveTypeCode', 'DirectionCode', 'MeasurementType', 'PriorityCode', 'CategoryCode', 'IssueType', 'DataQualityStatus'].includes(col)) return m.usage.startsWith('Trạng thái') ? UI.badge(v, t, col) : UI.tag(v);
    if (col.endsWith('Id') && col !== 'Id') {
      const dst = Store.target(t, col);
      if (dst && Store.get(dst, v)) return `<a href="javascript:void 0" data-open="${dst}" data-id="${esc(v)}">${esc(Store.label(dst, v))}</a>`;
      // FIX-E2E-1.6 #12 / #60: bản ghi đích đã xóa → "(đã xóa)", không in GUID.
      return dst ? `<span class="muted">${esc(Store.label(dst, v))}</span>` : '–';
    }
    if (m.type === 'bit') return v ? '<span class="tag green">Có</span>' : '<span class="tag">Không</span>';
    // FIX-E2E-1.6 #12 / #60: trường chỉ ngày (D-100 e) hoặc giờ 00:00 → dd/MM/yyyy, không hiện giờ.
    if (/^(datetime|datetime2)/.test(m.type)) return esc(UI.isDateOnly(t, col) || /T00:00(:00(\.0+)?)?$/.test(v) || String(v).length <= 10 ? U.date(v) : U.dt(v));
    if (m.type === 'date') return esc(U.date(v));
    if (m.type.startsWith('time')) return esc(U.time(v));
    if (/Amount|Cost|Price|Revenue|Margin|Value$/.test(col) && /decimal/.test(m.type) && !/Percent/.test(col)) return esc(U.money(v));
    if (/decimal|int|bigint/.test(m.type)) return esc(U.num(v));
    if (/Json$/.test(col)) return `<span class="mono">${esc(String(v).slice(0, 80))}</span>`;
    if (/Url$/.test(col)) return `<span class="mono">${esc(v)}</span>`;
    return esc(v);
  };
  // UI-6.10 (D-88): tên bảng kỹ thuật (EntityName của nhật ký / xung đột) → tên màn tiếng Việt.
  UI.tableVi = name => { const f = name && Object.values((window.APP && APP.FN) || {}).find(x => x.table === name && !String(x.id).includes('-detail')); return f ? f.name : name; };
  // Hồi quy đợt 2 (D-88): mã job (AnalyticsRefreshLog.JobCode, Job tự động) → tên tiếng Việt – khớp IScheduledJob.Name ở AppDelicare.Services/Jobs.
  UI.JOB_VI = { "BriefingMorningBod": "Bản tin sáng – Ban GĐ", "BriefingEveningBod": "Báo cáo cuối ngày – Ban GĐ", "BriefingWarehouse": "Bản tin kho buổi sáng", "BriefingKitchen": "Bản tin bếp đầu ca", "BriefingOrderClose": "Nhắc chốt suất", "AgentEventPump": "Cảnh báo theo mẫu (5 phút)", "KnowledgeMaintenance": "Bảo trì kho tri thức", "PurchasePlan": "Kế hoạch mua tự động (lần 1)", "PurchasePlanEvening": "Kế hoạch mua tự động (lần 2 – sau chốt đơn)", "PurchasePlanSend": "Nhắc gửi đơn mua cho NCC", "PurchasePlanSupplement": "Kế hoạch mua – bổ sung trước giờ chốt NCC", "AgentProposalExpiry": "Đóng đề xuất agent quá hạn", "KnowledgeBriefMorning": "Bản tin sáng vào kho tri thức", "KnowledgeBriefEvening": "Báo cáo cuối ngày vào kho tri thức", "KnowledgeExport": "Xuất kho tri thức", "BillingMonthReady": "Báo bảng kê tháng trước", "BillingConfirmReminder": "Nhắc khách xác nhận bảng kê", "LeaveHandover": "Nhắc người duyệt trước ngày nghỉ", "DayCard": "Thẻ ngày (việc của tôi)", "MorningBrief": "Bản tin sáng (bot Điều hành)", "DailyReport": "Báo cáo cuối ngày (bot Điều hành)", "PeriodReport": "Báo cáo tuần / tháng (bot Điều hành)", "IngredientsTonight": "Nguyên liệu cho ngày mai (nhân viên kho)", "LockOrders": "Khóa đơn ngày mai", "Mrp": "Tính nhu cầu vật tư + đề nghị mua", "AccountLockResigned": "Khóa tài khoản nhân viên đã nghỉ", "LotExpiry": "Xử lý lô hết hạn", "ContractExpiry": "Hợp đồng hết hạn", "MarkAbsent": "Chốt vắng ca hôm qua", "ForecastAutoSuggest": "Tự tạo số gợi ý đăng ký suất", "MenuAutoDraft": "Tự lập nháp thực đơn tuần sau", "MenuDraftNotice": "Báo bếp thực đơn tuần sau đã có nháp", "OrderMissingReminder": "Thẻ việc Kinh doanh trước giờ chốt", "OrderMissingAtCutoff": "Báo đỏ điểm giao chưa có số lúc chốt", "OrderWeekClose": "Chốt lịch tuần sau", "MenuExpiry": "Thực đơn hết hiệu lực", "MenuWeekReminder": "Nhắc thực đơn chung tuần sau", "MenuNoDishReminder": "Nhắc bữa chưa có món", "MenuApproverReminder": "Nhắc COO duyệt thực đơn tuần sau", "MenuBackupApprove": "Mở quyền CEO duyệt thực đơn tuần sau", "OrderWeekReminder": "Nhắc khách chưa đăng ký suất tuần sau", "ProductionAutoClose": "Đóng lệnh sản xuất đã xong", "MealCostRecalc": "Tính lại giá vốn suất tạm tính", KPI_DAILY: "Chỉ số ngày", KPI_MONTHLY: "Chỉ số tháng" };
  const GUID_RE = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i; // FIX-E2E-1.6 (#75): mã GUID trần không lên giao diện
  UI.text = (t, col, v) => { if (v === null || v === undefined) return ''; if (col === 'JobCode' && UI.JOB_VI[v]) return UI.JOB_VI[v]; if (col === 'EntityName') return UI.tableVi(v); if (t === 'AuditChange' && col === 'Action') return UI.STATUS_VI[v] || v; if (Store.isLive && typeof v === 'string' && GUID_RE.test(v) && !Store.target(t, col)) return '–'; if (col.endsWith('Id') && Store.target(t, col)) return Store.label(Store.target(t, col), v); const m = Store.colmeta[t][col]; if (m && m.usage.startsWith('Trạng thái')) return UI.statusVi(t, col, v); return v; };
  // ---------- Toast ----------
  // Màn hình chuyên biệt cần dữ liệu nền (nhóm, ca, kho…) mà database chưa có.
  UI.emptyData = (tables, msg) => `<div class="card panel empty">${I('database')}<h2 class="mt">Chưa có dữ liệu để hiển thị màn hình này</h2><p class="muted">${msg ? esc(msg) + '<br>' : ''}Bảng chưa có dữ liệu: ${tables.map(t => '<code>dbo.' + esc(t) + '</code>' + (Store.srcOf(t) === 'api' ? ' (API ' + esc(Store.controllerOf(t)) + ')' : '')).join(', ')}. Nhập dữ liệu danh mục liên quan rồi mở lại.</p></div>`;
  UI.toast = (msg, kind) => {
    // Chế độ API: thao tác ghi thật xuống database → bỏ hậu tố "DEMO" của mockup.
    if (Store.hasHost && Store.mode === 'api') msg = String(msg).replace(/\s*\((DỮ LIỆU )?DEMO\)/g, '').replace(/\s*·\s*DEMO\)/g, ')').replace(/\s*<small>\(dbo\.[^)]*\)<\/small>/g, '');
    let box = document.getElementById('toasts'); const el = document.createElement('div');
    el.className = 'dc-toast ' + (kind || ''); el.innerHTML = I(kind === 'err' ? 'alert' : kind === 'warn' ? 'alert' : 'ok') + '<div>' + msg + '</div>';
    box.appendChild(el); setTimeout(() => el.remove(), 3600);
  };
  /* KHO-3.3 (D-182 b): thao tác ghi sổ làm ngay, không hộp "Bạn chắc chắn?" – thông báo kèm nút "Hoàn tác (n)" đếm lùi (UndoSeconds máy chủ trả, mặc định 10).
   * onUndo() → Promise; hết giờ thì nút biến mất (máy chủ vẫn chặn quá giờ / đã sang bước sau). */
  UI.undoToast = (msg, onUndo, seconds) => {
    let n = Math.max(1, Math.round(seconds || 10)), box = document.getElementById('toasts'); const el = document.createElement('div');
    el.className = 'dc-toast ok dc-undo'; el.innerHTML = I('ok') + `<div>${msg}</div><button type="button" class="btn sm" data-undo>Hoàn tác (${n})</button>`;
    box.appendChild(el);
    const b = el.querySelector('[data-undo]'), t = setInterval(() => { n--; if (n <= 0) { clearInterval(t); el.remove(); } else b.textContent = `Hoàn tác (${n})`; }, 1000);
    b.onclick = () => { clearInterval(t); b.disabled = true; Promise.resolve(onUndo && onUndo()).finally(() => el.remove()); };
  };
  // Chế độ thật: hộp thoại / ngăn chi tiết cũng bỏ chữ kỹ thuật của mockup như vùng nội dung chính (APP.cleanDemoText nạp sau ui.js).
  const cleanTech = root => { try { if (window.APP && APP.cleanDemoText) APP.cleanDemoText(root); } catch (e) { console.warn(e); } };
  // ---------- Modal ----------
  // locked (T45R.8): hộp thoại bắt buộc (vd. đổi mật khẩu tạm) – không có nút X, không đóng bằng bấm nền / Esc.
  UI.modal = ({ title, sub, body, foot, size, onMount, locked }) => {
    const ov = document.createElement('div'); ov.className = 'modal overlay show'; ov.style.display = 'block'; ov.tabIndex = -1;
    ov.innerHTML = `<div class="modal-dialog modal-dialog-centered modal-dialog-scrollable ${size === 'lg' ? 'modal-xl' : size === 'sm' ? '' : 'modal-lg'}" role="dialog" aria-modal="true"><div class="modal-content"><div class="modal-header"><div style="flex:1;min-width:0"><h5 class="modal-title">${title}</h5>${sub ? `<div class="panel-desc">${sub}</div>` : ''}</div>${locked ? '' : '<button type="button" class="btn-close" data-close aria-label="Đóng"></button>'}</div><div class="modal-body">${body || ''}</div>${foot !== false ? `<div class="modal-footer">${foot || '<button class="btn" data-close>Đóng</button>'}</div>` : ''}</div></div>`;
    if (locked) ov.dataset.locked = '1';
    document.body.appendChild(ov);
    const close = () => ov.remove();
    ov.addEventListener('click', e => { if (locked) return; if (e.target === ov || e.target.closest('[data-close]')) close(); });
    onMount && onMount(ov.querySelector('.modal-content'), close);
    cleanTech(ov);
    return close;
  };
  UI.confirm = (msg, onOk, opt = {}) => UI.modal({
    title: opt.title || 'Xác nhận thao tác', size: opt.size || 'sm',
    body: `<p style="margin-top:0">${msg}</p>${opt.input ? `<div class="field"><label>${opt.input}${opt.required ? ' <span class="req">*</span>' : ''}</label><textarea class="input" rows="3" id="cfmInput" placeholder="${opt.placeholder || ''}"></textarea><span class="err hide" id="cfmErr">${opt.minLength > 1 ? `Nhập ít nhất ${opt.minLength} ký tự` : 'Vui lòng nhập nội dung'}</span></div>` : ''}`,
    foot: `<button class="btn" data-close>Hủy</button><button class="btn ${opt.danger ? 'danger' : 'primary'}" id="cfmOk">${opt.ok || 'Đồng ý'}</button>`,
    onMount: (m, close) => m.querySelector('#cfmOk').onclick = () => { const v = opt.input ? m.querySelector('#cfmInput').value.trim() : null; if (opt.required && (!v || v.length < (opt.minLength || 1))) { m.querySelector('#cfmErr').classList.remove('hide'); return; } close(); onOk(v); }
  });
  // ---------- Drawer ----------
  // DKT-5: chọn tuần dùng chung – Thực đơn tuần (Lập thực đơn, D-224 a) và Đăng ký suất tuần (Lập tuần).
  // Năm ‹ › (không lùi quá năm nay) + tháng / Cả năm + ô tuần ISO (cả tuần 53); tuần đã qua khóa; tuần đã có dữ liệu nền xanh + nhãn, bấm → o.onHas(w).
  // o: { start, pick, info(w) → nhãn (đã có) | null / undefined (chưa có), legend, onChange(pick | null), onHas(w) }. Trả { pick, paint }.
  // MKT-FIX-1.1 (D-227 o): o.allowPast = mở được tuần đã qua + lùi năm (chỉ để xem – Đơn hàng theo ngày › Tuần); nhãn "Tuần này" / "Đã qua, xem lại".
  //   o.thisWeek = nút "Tuần này". Không truyền → khóa tuần đã qua như cũ (Lập tuần, Lập thực đơn).
  UI.weekPick = (box, o) => {
    const mon = d => U.addDays(d, -((new Date(d + 'T00:00').getDay() + 6) % 7));
    const isoNo = m => { const y = new Date(U.addDays(m, 3) + 'T00:00').getFullYear(); return [y, Math.round((new Date(m + 'T00:00') - new Date(mon(y + '-01-04') + 'T00:00')) / 6048e5) + 1]; };
    const dm = d => U.date(U.day(d)).slice(0, 5), monthOf = d => new Date(d + 'T00:00').getMonth();
    const today = Store.ctx.date, thisMon = mon(today), curYear = +today.slice(0, 4);
    const past = !!o.allowPast;
    const start = o.start && (past || o.start >= thisMon) ? o.start : U.addDays(thisMon, 7);
    const at = past ? U.addDays(start, 3) : start; // tuần cắt ngang năm: lấy năm / tháng của thứ Năm (năm ISO) khi xem tuần đã qua
    const s = { year: +at.slice(0, 4), month: monthOf(at), pick: o.pick && (past || o.pick >= thisMon) ? o.pick : null };
    const info = w => { const h = o.info ? o.info(w) : null; return h == null ? null : String(h); };
    const weeksIn = () => {
      const r = [];
      if (s.month < 0) { for (let m = mon(s.year + '-01-04'); isoNo(m)[0] === s.year; m = U.addDays(m, 7)) r.push(m); return r; }
      const first = `${s.year}-${String(s.month + 1).padStart(2, '0')}-01`, last = U.addDays(`${s.month === 11 ? s.year + 1 : s.year}-${String(s.month === 11 ? 1 : s.month + 2).padStart(2, '0')}-01`, -1);
      for (let m = mon(first); m <= last; m = U.addDays(m, 7)) r.push(m);
      return r;
    };
    const set = p => { s.pick = p; paint(); if (o.onChange) o.onChange(p); };
    function paint() {
      box.innerHTML = `<div class="mwc-yr"><button type="button" class="btn sm icon" data-yr="-1" ${!past && s.year <= curYear ? 'disabled' : ''} aria-label="Năm trước">‹</button><b>Năm ${s.year}</b><button type="button" class="btn sm icon" data-yr="1" aria-label="Năm sau">›</button>
        <select class="select mwc-mo" data-mo aria-label="Tháng">${Array.from({ length: 12 }, (_, i) => `<option value="${i}" ${s.month === i ? 'selected' : ''} ${!past && s.year === curYear && i < monthOf(thisMon) ? 'disabled' : ''}>Tháng ${i + 1}</option>`).join('')}<option value="-1" ${s.month < 0 ? 'selected' : ''}>Cả năm</option></select>
        ${o.thisWeek ? '<button type="button" class="btn sm mwc-now" data-now>Tuần này</button>' : ''}
        ${o.legend === '' ? '' : `<span class="small muted">${esc(o.legend || 'Tuần đã qua bị khóa · nền xanh: đã có dữ liệu')}</span>`}</div>
        <div class="mwc-wks">${weeksIn().map(w => { const old = w < thisMon, lock = old && !past, h = lock ? null : info(w);
          const tag = h ? esc(h) : past && w === thisMon ? 'Tuần này' : past && old ? 'Đã qua, xem lại' : '';
          return `<button type="button" data-w="${w}" ${lock ? 'disabled' : ''} class="${h != null ? 'has' : ''} ${past && old ? 'past' : ''} ${past && w === thisMon ? 'now' : ''} ${s.pick === w ? 'sel' : ''}" ${s.pick === w ? 'aria-current="true"' : ''}><b>Tuần ${isoNo(w)[1]}</b>${dm(w)} – ${dm(U.addDays(w, 6))}${tag ? `<span class="small">${tag}</span>` : ''}</button>`; }).join('')}</div>`;
      box.querySelectorAll('[data-yr]').forEach(b => b.onclick = () => { s.year += +b.dataset.yr; if (s.month >= 0) s.month = s.year === curYear ? monthOf(thisMon) : 0; set(null); });
      box.querySelector('[data-mo]').onchange = e => { s.month = +e.target.value; set(null); };
      const nb = box.querySelector('[data-now]'); if (nb) nb.onclick = () => { s.year = +U.addDays(thisMon, 3).slice(0, 4); s.month = monthOf(U.addDays(thisMon, 3)); set(thisMon); };
      box.querySelectorAll('[data-w]').forEach(b => b.onclick = () => { const w = b.dataset.w; if (info(w) != null && o.onHas) return o.onHas(w); set(w); });
    }
    paint();
    return { get pick() { return s.pick; }, paint, thisMon };
  };
  UI.drawer = ({ title, sub, badge, tabs, foot, onMount, width }) => {
    const w = document.createElement('div'); w.className = 'drawer-wrap show';
    w.innerHTML = `<aside class="drawer" ${width ? `style="width:min(${width}px,100%)"` : ''}><div class="drawer-head"><div class="t"><h2 style="margin-top:3px">${title} ${badge || ''}</h2></div><button type="button" class="btn-close" data-close aria-label="Đóng"></button></div><div class="drawer-body"><div class="tabs">${tabs.map((t, i) => `<button class="tab ${i ? '' : 'active'}" data-tab="${i}">${t.label}</button>`).join('')}</div>${tabs.map((t, i) => `<div class="tabpane ${i ? 'hide' : ''}" data-pane="${i}">${typeof t.html === 'function' ? '' : t.html}</div>`).join('')}</div>${foot ? `<div class="drawer-foot">${foot}</div>` : ''}</aside>`;
    document.body.appendChild(w);
    const close = () => w.remove();
    const loaded = {};
    const show = i => { w.querySelectorAll('.tab').forEach(b => b.classList.toggle('active', +b.dataset.tab === i)); w.querySelectorAll('.tabpane').forEach(p => p.classList.toggle('hide', +p.dataset.pane !== i)); if (typeof tabs[i].html === 'function' && !loaded[i]) { loaded[i] = 1; const p = w.querySelector(`[data-pane="${i}"]`); p.innerHTML = tabs[i].html(p); } cleanTech(w); };
    w.addEventListener('click', e => { if (e.target === w || e.target.closest('[data-close]')) close(); const gb = e.target.closest('[data-go]'); if (gb && !gb.onclick && window.APP) { close(); APP.go(gb.dataset.go); return; } const tb = e.target.closest('[data-tab]'); if (tb) show(+tb.dataset.tab); });
    show(0); onMount && onMount(w.querySelector('.drawer'), close);
    return close;
  };
  // ---------- Bảng dữ liệu: tìm kiếm, sắp xếp, phân trang, lọc ----------
  /* DMTC-1.1 (D-168 b): MỌI bảng tìm không dấu theo từ ("ca chim kho" → Cá chim kho tộ; dòng khớp khi chứa đủ các từ) + tô vàng chữ khớp.
   * cfg.list2 (mặc định tắt – chỉ màn bật mới đổi): khung danh sách gọn của phần mềm quản trị –
   *   { item: 'món', placeholder, tabs: [{ k, label, pred(r), warn } | { k, label, go(), count, warn } (tab liên kết – DMTC-4.4)], tabsEl (chỗ vẽ tab – DMTC-2.6: đặt TRONG khung .dl-card.dl-in, trước bảng),
   *     filters: [{ k, label, get(r) → giá trị | [giá trị], order: [giá trị…], fmt(v) → nhãn, foot: html chân danh sách }], searchText(r) → chữ tìm thêm }
   *   → ô tìm ~300 px · nút lọc thả xuống chọn nhiều (đếm theo các lọc khác, ô tìm khi > 8 lựa chọn, Bỏ chọn) · thẻ lọc ✕ + Xóa tất cả · tab lọc nhanh có số
   *   · số kết quả · chân bảng D-173 e: trái "1–20 / 651 món" (list2.unit), phải "Số dòng" 10 / 20 / 50 / 100 (mặc định 20, nhớ theo màn: localStorage dl.size.<navKey>) + nút trang. cfg.navKey: lưu danh sách id đang lọc + sắp xếp (UI._nav[navKey]) cho nút ‹ › của trang chi tiết.
   * cfg.select (DMTC-4.3, list2): chọn nhiều dòng – { set (Set id, tùy chọn), bar(ids) → html nút thao tác hàng loạt, wire(barEl, ids, clear) }
   *   → cột ô tích đầu bảng + ô "chọn cả trang"; thanh "Đã chọn n … · Chọn cả N đang lọc · Bỏ chọn" hiện trên bảng khi có dòng chọn; chọn giữ qua lọc / trang. */
  UI._nav = UI._nav || {};
  /** PERF-1: khung "đang tải" của danh sách – hiện ngay khi mở màn (vòng quay + chữ + dòng xám mô phỏng bảng), thay dòng chữ nhỏ "Đang tải…". */
  UI.listLoading = (text, rows = 6) => `<div class="dl-loading" role="status" aria-live="polite"><div class="dl-loading-h"><span class="dl-spin" aria-hidden="true"></span>${UTIL.esc(text || 'Đang tải dữ liệu…')}</div>`
    + Array.from({ length: rows }, (_, i) => `<div class="dl-sk" aria-hidden="true"><i style="width:${[22, 14, 18, 12, 16, 10][i % 6]}%"></i><i style="width:${[30, 26, 34, 22, 28, 24][i % 6]}%"></i><i style="width:${[12, 16, 10, 14, 12, 18][i % 6]}%"></i></div>`).join('') + '</div>';
  /** PERF-1: dòng báo đang tải tiếp phần còn lại / đang cập nhật ở nền (danh sách đã hiện, người dùng làm việc được ngay). */
  UI.listMore = text => text ? `<div class="dl-more" role="status" aria-live="polite"><span class="dl-spin sm" aria-hidden="true"></span>${UTIL.esc(text)}</div>` : '';
  UI.table = (el, cfg) => {
    const L2 = cfg.list2 || null;
    const SEL = L2 && cfg.select ? cfg.select : null, selSet = SEL ? (SEL.set || new Set()) : null;
    const canSel = r => !SEL || !SEL.can || SEL.can(r) !== false; // KHO-4.1: dòng không chọn được (vd lô Đang nhập – sơ chế)
    const L2_SIZES = [10, 20, 50, 100], sizeKey = L2 && cfg.navKey ? 'dl.size.' + cfg.navKey : null;
    const savedSize = (() => { try { const v = sizeKey ? +localStorage.getItem(sizeKey) : 0; return L2_SIZES.includes(v) ? v : 0; } catch (e) { return 0; } })();
    const st = { q: '', sort: cfg.sort || null, dir: cfg.dir || 1, page: 1, size: L2 ? (savedSize || cfg.pageSize || 20) : (cfg.pageSize || 10), f: Object.assign({}, cfg.initFilter || {}), tab: L2 && L2.tabs && L2.tabs.length ? L2.tabs[0].k : '', mf: {}, open: null };
    // UI-6 (D-80): nhớ tìm / lọc / sắp xếp / trang theo màn + bảng; quay lại từ trang chi tiết (APP._restoreList = màn) → khôi phục.
    const tkey = window.APP ? APP.current + '|' + (el.id || '') + '|' + (cfg.table || '') : null;
    UI._tbl = UI._tbl || {};
    if (tkey && window.APP && APP._restoreList === APP.current && UI._tbl[tkey]) { const sv = UI._tbl[tkey]; Object.assign(st, sv, { f: Object.assign({}, sv.f), mf: JSON.parse(JSON.stringify(sv.mf || {})), open: null }); }
    const cellText = (c, r) => String(c.text ? c.text(r) : (cfg.table ? UI.text(cfg.table, c.k, r[c.k]) : r[c.k]) ?? '');
    const vals = (fl, r) => { const v = fl.get(r); return (Array.isArray(v) ? v : [v]).filter(x => x !== null && x !== undefined && x !== '').map(String); };
    const fmt = (fl, v) => (fl.fmt ? fl.fmt(v) : v);
    // Lọc theo tab + nút lọc (bỏ qua 1 lọc khi đếm số lựa chọn của chính nó / số của tab).
    const pass = (r, skip) => (!L2 || ((skip === 'tab' || !st.tab || !L2.tabs) || (L2.tabs.find(t => t.k === st.tab) || { pred: () => true }).pred(r))
      && (L2.filters || []).every(fl => skip === fl.k || !(st.mf[fl.k] && st.mf[fl.k].length) || vals(fl, r).some(v => st.mf[fl.k].includes(v))));
    const searched = base => {
      const toks = U.foldToks(st.q); if (!toks.length) return base;
      return base.filter(r => { const s = U.fold(cfg.cols.map(c => cellText(c, r)).join(' ') + ' ' + (L2 && L2.searchText ? L2.searchText(r) : '')); return toks.every(t => s.includes(t)); });
    };
    const baseRows = () => {
      let rows = typeof cfg.rows === 'function' ? cfg.rows() : cfg.rows;
      // FIX-E2E-1.6: '__notin:a|b' = trừ các giá trị (chip "Còn hiệu lực").
      Object.entries(st.f).forEach(([k, v]) => { if (!v) return; if (String(v).startsWith('__notin:')) { const ex = String(v).slice(8).split('|'); rows = rows.filter(r => !ex.includes(String(r[k]))); } else if (String(v).startsWith('__in:')) { const inc = String(v).slice(5).split('|'); rows = rows.filter(r => inc.includes(String(r[k]))); } else rows = rows.filter(r => String(r[k]) === v); });
      return searched(rows);
    };
    const pagerHtml = (total, pages) => {
      const nums = Array.from({ length: pages }, (_, i) => i + 1).filter(p => p === 1 || p === pages || Math.abs(p - st.page) <= 1).map((p, i, a) => (i && p - a[i - 1] > 1 ? '<span>…</span>' : '') + `<button data-pg="${p}" class="${p === st.page ? 'active' : ''}">${p}</button>`).join('');
      const nav = `<span class="pages"><button data-pg="${st.page - 1}" ${st.page <= 1 ? 'disabled' : ''} aria-label="Trang trước">‹</button>${nums}<button data-pg="${st.page + 1}" ${st.page >= pages ? 'disabled' : ''} aria-label="Trang sau">›</button></span>`;
      const from = total ? (st.page - 1) * st.size + 1 : 0, to = Math.min(st.page * st.size, total);
      if (L2) {
        // D-173 e: ≤ 10 dòng chỉ hiện dòng đếm
        const cnt = `<span class="dl-cnt"><b>${from}–${to}</b> / ${U.num(total)}${L2.unit ? ' ' + esc(L2.unit) : ''}</span>`;
        if (total <= 10) return `<div class="pager dl-pager">${cnt}</div>`;
        // D-173 e2: ô số dòng nằm trái, nối dòng đếm (giống bảng cũ); phải chỉ nút trang
        return `<div class="pager dl-pager"><span class="dl-left">${cnt}<span class="dl-sep">·</span><select class="select" data-size aria-label="Số dòng mỗi trang">${L2_SIZES.map(s => `<option ${s === st.size ? 'selected' : ''}>${s}</option>`).join('')}</select> dòng/trang</span>${nav}</div>`;
      }
      return `<div class="pager"><span>Hiển thị ${from}–${to} / ${total} dòng · <select class="select" data-size style="min-height:26px;padding:2px 6px">${[5, 10, 20, 50].map(s => `<option ${s === st.size ? 'selected' : ''}>${s}</option>`).join('')}</select> dòng/trang</span>${nav}</div>`;
    };
    // Nút lọc thả xuống: danh sách giá trị (ô tích + số theo các lọc khác), ô tìm khi > 8 lựa chọn, chân "Bỏ chọn" (+ chân riêng của màn).
    const openPop = (k, all, keepQ) => {
      const fl = L2.filters.find(x => x.k === k), pop = el.querySelector('[data-dlpop]'), btn = el.querySelector(`[data-dd="${k}"]`);
      if (!fl || !pop || !btn) return;
      const cnt = {}; all.filter(r => pass(r, k)).forEach(r => vals(fl, r).forEach(v => { cnt[v] = (cnt[v] || 0) + 1; }));
      const sel = st.mf[k] || [];
      const opts = (fl.order || [...new Set(all.flatMap(r => vals(fl, r)))].sort((a, b) => (cnt[b] || 0) - (cnt[a] || 0) || String(fmt(fl, a)).localeCompare(String(fmt(fl, b)), 'vi'))).concat(sel.filter(v => !(fl.order || []).includes(v) && fl.order) );
      const pq = keepQ || '';
      const list = q => { const t = U.fold(q); return opts.filter(v => !t || U.fold(fmt(fl, v)).includes(t)).map(v => `<label class="${cnt[v] || sel.includes(v) ? '' : 'dis'}"><input type="checkbox" data-ck="${esc(k)}" value="${esc(v)}" ${sel.includes(v) ? 'checked' : ''}><span>${esc(fmt(fl, v))}</span><span class="n">${U.num(cnt[v] || 0)}</span></label>`).join('') || '<div class="muted small dl-none">Không có lựa chọn</div>'; };
      pop.innerHTML = `${opts.length > 8 ? `<div class="dl-ps"><input class="input" placeholder="Tìm ${esc(fl.label.toLowerCase())}…" value="${esc(pq)}" aria-label="Tìm trong lựa chọn"></div>` : ''}<div class="dl-pl">${list(pq)}</div><div class="dl-pf"><button type="button" class="lk" data-clr="${esc(k)}">Bỏ chọn</button>${fl.foot || ''}</div>`;
      const tool = el.querySelector('.dl-tool').getBoundingClientRect(), b = btn.getBoundingClientRect();
      pop.style.left = Math.max(0, Math.min(b.left - tool.left, tool.width - 300)) + 'px'; pop.style.top = (b.bottom - tool.top + 6) + 'px';
      pop.classList.remove('hide'); st.open = k;
      const pi = pop.querySelector('.dl-ps input');
      if (pi) { pi.oninput = () => { pop.querySelector('.dl-pl').innerHTML = list(pi.value); wirePop(); }; pi.focus(); pi.setSelectionRange(pi.value.length, pi.value.length); }
      const wirePop = () => pop.querySelectorAll('[data-ck]').forEach(c => c.onchange = () => { const a = st.mf[k] = st.mf[k] || []; if (c.checked) a.push(c.value); else a.splice(a.indexOf(c.value), 1); st.page = 1; render(pi ? pi.value : ''); });
      wirePop();
      pop.querySelector('[data-clr]').onclick = () => { st.mf[k] = []; st.page = 1; render(); };
      if (fl.onFoot) fl.onFoot(pop, () => { st.open = null; pop.classList.add('hide'); });
    };
    const render = popQ => {
      if (tkey) UI._tbl[tkey] = { q: st.q, sort: st.sort, dir: st.dir, page: st.page, size: st.size, f: Object.assign({}, st.f), tab: st.tab, mf: JSON.parse(JSON.stringify(st.mf)) };
      const all = L2 ? baseRows() : null;
      let rows = L2 ? all.filter(r => pass(r)) : baseRows();
      if (st.sort) {
        const c = cfg.cols.find(x => x.k === st.sort); const g = c && c.sortv ? c.sortv : (r => r[st.sort]);
        rows = rows.slice().sort((a, b) => { const x = g(a), y = g(b); if (L2 && typeof x === 'string' && typeof y === 'string') return x.localeCompare(y, 'vi') * st.dir; return (x > y ? 1 : x < y ? -1 : 0) * st.dir; });
      }
      // KHO-3.3: cfg.group = { key(r), head(r, rowsOfGroup) → html, order(r) } – dòng tiêu đề nhóm (vd. NCC ở Kho hôm nay); dòng giữ thứ tự nhóm (sắp xếp ổn định).
      if (cfg.group) { const go = cfg.group.order || cfg.group.key; rows = rows.map((r, i) => [r, i]).sort((a, b) => { const x = go(a[0]), y = go(b[0]); return (x > y ? 1 : x < y ? -1 : 0) || a[1] - b[1]; }).map(z => z[0]); }
      if (cfg.navKey) UI._nav[cfg.navKey] = rows.map(r => r.Id);
      // KH-TEST-1.2 (D-199 g – T4): quay lại từ trang chi tiết → nhảy tới trang có dòng vừa mở (danh sách có thể đã đổi thứ tự / thêm dòng).
      const hlId = window.APP && APP._restoreList === APP.current && APP._restoreHl ? String(APP._restoreHl) : null;
      const hlIdx = hlId ? rows.findIndex(r => String(r.Id) === hlId) : -1;
      if (hlIdx >= 0) st.page = Math.floor(hlIdx / st.size) + 1;
      const total = rows.length, pages = Math.max(1, Math.ceil(total / st.size)); if (st.page > pages) st.page = pages;
      const view = rows.slice((st.page - 1) * st.size, st.page * st.size);
      const filters = (cfg.filters || []).map(f => `<select class="select" data-f="${f.k}"><option value="">${f.label}: Tất cả</option>${f.options.map(o => `<option value="${esc(o.v)}" ${st.f[f.k] === String(o.v) ? 'selected' : ''}>${esc(o.l)}</option>`).join('')}</select>`).join('');
      let tool = '';
      if (cfg.toolbar !== false && L2) {
        const fullN = (typeof cfg.rows === 'function' ? cfg.rows() : cfg.rows).length;
        const dds = (L2.filters || []).map(fl => { const n = (st.mf[fl.k] || []).length; return `<button type="button" class="dl-dd ${n ? 'on' : ''}" data-dd="${esc(fl.k)}" aria-haspopup="true" aria-expanded="${st.open === fl.k}">${esc(fl.label)}${n ? `<span class="n">${n}</span>` : ''}<span class="dl-car" aria-hidden="true">▾</span></button>`; }).join('');
        const toks = (L2.filters || []).flatMap(fl => (st.mf[fl.k] || []).map(v => `<span class="dl-tok"><b>${esc(fl.label)}:</b> <span>${esc(fmt(fl, v))}</span><button type="button" data-rm="${esc(fl.k)}" data-v="${esc(v)}" aria-label="Bỏ lọc">✕</button></span>`));
        tool = `<div class="toolbar dl-tool"><div class="dl-search">${U.icon('search')}<input class="input" data-q placeholder="${esc(L2.placeholder || 'Tìm…')}" value="${esc(st.q)}" aria-label="Tìm kiếm">${st.q ? '<button type="button" class="dl-qx" data-qx aria-label="Xóa tìm">✕</button>' : ''}</div>${L2.pre || ''}${dds}${filters}<span class="grow"></span><span class="dl-res">${L2.res ? L2.res(rows, all) : (total === fullN ? U.num(total) : U.num(total) + ' / ' + U.num(fullN)) + ' ' + esc(L2.item || 'dòng')}</span>${cfg.tools || ''}</div>
          ${toks.length ? `<div class="dl-toks">${toks.join('')}<button type="button" class="lk" data-clrall>Xóa tất cả</button></div>` : ''}<div class="dl-pop hide" data-dlpop role="dialog"></div>`;
        if (L2.tabs && L2.tabsEl) {
          const tb = all.filter(r => pass(r, 'tab'));
          // DMTC-4.4: tab dạng liên kết { go(), count } – mở khung / trang khác (vd. Chờ IT xử lý ở Tài khoản), không lọc bảng
          L2.tabsEl.innerHTML = L2.tabs.map(t => `<button type="button" class="tab ${(t.go ? t.active : st.tab === t.k) ? 'active' : ''}" data-dltab="${esc(t.k)}">${esc(t.label)}<span class="dl-c ${t.warn && (!t.go || t.count) ? 'w' : ''}">${U.num(t.go ? (t.count || 0) : (t.total && t.total() != null ? t.total() : tb.filter(t.pred).length))}</span></button>`).join('');
          L2.tabsEl.querySelectorAll('[data-dltab]').forEach(b => b.onclick = () => { const t = L2.tabs.find(x => x.k === b.dataset.dltab); if (t && t.go) return t.go(); st.tab = b.dataset.dltab; st.page = 1; render(); });
        }
      } else if (cfg.toolbar !== false) tool = `<div class="toolbar"><input class="input search-in" placeholder="Tìm trong ${total} dòng…" value="${esc(st.q)}" data-q>${filters}<span class="grow"></span>${cfg.tools || ''}</div>`;
      const empty = L2 ? `Không có ${esc(L2.item || 'dòng')} nào khớp tìm kiếm / bộ lọc.${st.q || Object.values(st.mf).some(a => a && a.length) || (L2.tabs && st.tab !== L2.tabs[0].k) ? ' <button type="button" class="lk" data-clrall>Xóa tìm kiếm và bộ lọc</button>' : ''}` : 'Không có dữ liệu phù hợp bộ lọc';
      // DMTC-4.3: thanh thao tác hàng loạt (chỉ khi có dòng chọn)
      const pageSel = SEL && view.some(canSel) && view.filter(canSel).every(r => selSet.has(String(r.Id)));
      const bulk = SEL && selSet.size ? `<div class="dl-bulk" data-bulk><span class="dl-bn">Đã chọn <b>${U.num(selSet.size)}</b> ${esc(L2.unit || L2.item || 'dòng')}</span>${pageSel && total > view.length && !rows.filter(canSel).every(r => selSet.has(String(r.Id))) ? `<button type="button" class="lk" data-ckfilt>Chọn cả ${U.num(total)} ${esc(L2.unit || L2.item || 'dòng')} đang lọc</button>` : ''}<span class="dl-bb">${SEL.bar ? SEL.bar([...selSet]) : ''}</span><button type="button" class="btn sm" data-ckclr>Bỏ chọn</button></div>` : '';
      // Nhóm mở / gập (cfg.group.fold – mẫu nhóm dòng ▾ của Kế hoạch sản xuất): bấm dòng nhóm ẩn / hiện dòng con; cfg.group.closed = Set khóa nhóm đang gập (màn giữ qua lần vẽ lại).
      const GF = cfg.group && cfg.group.fold ? (cfg.group.closed = cfg.group.closed || new Set()) : null;
      el.classList.toggle('dl-host', !!L2);
      el.innerHTML = `${tool}${bulk}
      <div class="table-wrap table-responsive dt-sv"><table class="table dc-table dt"><thead><tr>${SEL ? `<th class="dl-ck"><input type="checkbox" data-ckall ${pageSel ? 'checked' : ''} aria-label="Chọn cả trang"></th>` : ''}${cfg.cols.map(c => `<th class="${c.num ? 'num' : ''} ${c.nosort ? '' : 'sortable'}${c.minor ? ' dt-minor' : ''}${c.hide ? ' net-hide-' + c.hide : ''}" data-sort="${c.k}">${c.label}${st.sort === c.k ? (st.dir > 0 ? ' ▲' : ' ▼') : ''}${c.col !== false && cfg.table && Store.colmeta[cfg.table][c.col || c.k] ? `<small>${c.col || c.k}</small>` : ''}</th>`).join('')}${cfg.actions ? '<th></th>' : ''}</tr></thead>
      <tbody>${view.length ? view.map((r, vi) => (cfg.group && (vi === 0 || cfg.group.key(view[vi - 1]) !== cfg.group.key(r)) ? `<tr class="dl-grp${GF ? ' dl-fold' + (GF.has(String(cfg.group.key(r))) ? ' closed' : '') : ''}" data-grp="${esc(cfg.group.key(r))}"${GF ? ` aria-expanded="${!GF.has(String(cfg.group.key(r)))}"` : ''}><td colspan="${cfg.cols.length + (cfg.actions ? 1 : 0) + (SEL ? 1 : 0)}">${GF ? `<div class="dl-gfold"><span class="fw-chev" aria-hidden="true">▾</span><div class="dl-gbody">` : ''}${cfg.group.head(r, rows.filter(x => cfg.group.key(x) === cfg.group.key(r)))}${GF ? '</div></div>' : ''}</td></tr>` : '') + (GF && GF.has(String(cfg.group.key(r))) ? '' : `<tr class="${cfg.onRow ? 'clickable' : ''}${GF ? ' dl-sub' : ''}${SEL && selSet.has(String(r.Id)) ? ' dl-on' : ''}" data-row="${esc(r.Id)}">${SEL ? `<td class="dl-ck">${canSel(r) ? `<input type="checkbox" data-ck="${esc(r.Id)}" ${selSet.has(String(r.Id)) ? 'checked' : ''} aria-label="Chọn">` : `<input type="checkbox" disabled aria-label="Không chọn được" title="${esc((SEL.why && SEL.why(r)) || 'Không chọn được')}">`}</td>` : ''}${cfg.cols.map(c => `<td class="${c.num ? 'num' : ''}${c.minor ? ' dt-minor' : ''}${c.hide ? ' net-hide-' + c.hide : ''}">${c.render ? c.render(r) : (cfg.table ? UI.val(cfg.table, c.k, r[c.k], r) : esc(r[c.k]))}</td>`).join('')}${cfg.actions ? `<td class="actions">${cfg.actions(r)}</td>` : ''}</tr>`)).join('') : `<tr><td colspan="${cfg.cols.length + 1 + (SEL ? 1 : 0)}" class="empty">${empty}</td></tr>`}</tbody></table></div>
      ${cfg.pager === false ? '' : pagerHtml(total, pages)}`;
      if (st.q) U.markIn(el.querySelector('tbody'), U.foldToks(st.q));
      const qi = el.querySelector('[data-q]'); if (qi) { qi.oninput = e => { st.q = e.target.value; st.page = 1; const pos = e.target.selectionStart; render(); const n = el.querySelector('[data-q]'); n.focus(); n.setSelectionRange(pos, pos); }; }
      el.querySelectorAll('[data-f]').forEach(s => s.onchange = e => { st.f[s.dataset.f] = e.target.value; st.page = 1; render(); });
      el.querySelectorAll('th.sortable').forEach(th => th.onclick = () => { const k = th.dataset.sort; if (st.sort === k) st.dir *= -1; else { st.sort = k; st.dir = 1; } render(); });
      if (GF) el.querySelectorAll('tr.dl-fold').forEach(tr => tr.onclick = e => { if (e.target.closest('button, a, input, select, label')) return; const k = tr.dataset.grp; GF.has(k) ? GF.delete(k) : GF.add(k); render(); });
      el.querySelectorAll('[data-pg]').forEach(b => b.onclick = () => { st.page = +b.dataset.pg; render(); if (L2) el.scrollIntoView({ block: 'start', behavior: 'smooth' }); });
      const sz = el.querySelector('[data-size]'); if (sz) sz.onchange = e => { st.size = +e.target.value; st.page = 1; if (sizeKey) { try { localStorage.setItem(sizeKey, String(st.size)); } catch (x) { /* bỏ qua */ } } render(); };
      if (cfg.onRow) el.querySelectorAll('tr[data-row]').forEach(tr => tr.onclick = e => { if (e.target.closest('button,a,input,select,label,.dl-ck')) return; UI.rememberRow(tr.dataset.row); cfg.onRow(tr.dataset.row); });
      // KH-TEST-1.2 (T4): cuộn tới + tô sáng dòng vừa mở (một lần); chưa có dòng (dữ liệu đang tải) → giữ để lần vẽ sau.
      if (hlIdx >= 0) { const tr = [...el.querySelectorAll('tr[data-row]')].find(x => x.dataset.row === hlId); if (tr) { APP._restoreHl = null; UI.flashRow(tr); } }
      if (L2) {
        const qx = el.querySelector('[data-qx]'); if (qx) qx.onclick = () => { st.q = ''; st.page = 1; render(); el.querySelector('[data-q]').focus(); };
        el.querySelectorAll('[data-dd]').forEach(b => b.onclick = e => { e.stopPropagation(); if (st.open === b.dataset.dd) { st.open = null; el.querySelector('[data-dlpop]').classList.add('hide'); return; } openPop(b.dataset.dd, all); });
        el.querySelectorAll('[data-rm]').forEach(b => b.onclick = () => { const a = st.mf[b.dataset.rm] || []; a.splice(a.indexOf(b.dataset.v), 1); st.page = 1; render(); });
        el.querySelectorAll('[data-clrall]').forEach(b => b.onclick = () => { st.mf = {}; st.q = ''; st.page = 1; if (L2.tabs) st.tab = L2.tabs[0].k; render(); });
        const pop = el.querySelector('[data-dlpop]'); if (pop) pop.onclick = e => e.stopPropagation();
        el._dlClose = () => { st.open = null; if (pop) pop.classList.add('hide'); };
        if (st.open) openPop(st.open, all, popQ);
      }
      if (SEL) {
        // ô chọn dòng – bỏ qua ô tích trong khung lọc thả xuống (cùng data-ck; trước đây bị gắn đè thành chọn dòng sau lần lọc đầu)
        el.querySelectorAll('[data-ck]').forEach(c => !c.closest('[data-dlpop]') && (c.onchange = () => { if (c.checked) selSet.add(c.dataset.ck); else selSet.delete(c.dataset.ck); render(); }));
        const ca = el.querySelector('[data-ckall]'); if (ca) ca.onchange = () => { view.filter(canSel).forEach(r => (ca.checked ? selSet.add(String(r.Id)) : selSet.delete(String(r.Id)))); render(); };
        const cf = el.querySelector('[data-ckfilt]'); if (cf) cf.onclick = () => { rows.filter(canSel).forEach(r => selSet.add(String(r.Id))); render(); };
        const cc = el.querySelector('[data-ckclr]'); if (cc) cc.onclick = () => { selSet.clear(); render(); };
        const bb = el.querySelector('[data-bulk]'); if (bb && SEL.wire) SEL.wire(bb, [...selSet], () => { selSet.clear(); render(); });
      }
      if (L2) UI.netFit(el);
      cfg.after && cfg.after(el, rows);
    };
    render();
    return { render, state: st, selected: () => (selSet ? [...selSet] : []), clearSel() { if (selSet) { selSet.clear(); render(); } }, setFilter(k, v) { st.f[k] = v; st.page = 1; render(); }, setMulti(k, arr) { st.mf[k] = arr; st.page = 1; render(); } };
  };
  /* KH-TEST-1.2 (D-199 g – T4): mọi bảng (UI.table) – bấm dòng ghi màn + địa chỉ (tab / lọc trên URL) + vị trí cuộn + id dòng; ‹ Danh sách (detail-page.js goBack)
   * khôi phục tìm / lọc / trang (UI._tbl), nhảy tới trang có dòng, cuộn tới giữa màn và tô sáng dòng vừa mở. */
  /* NET-1 (D-219): lớp `net` ở <html> do ThemeService (theme.service.ts NET_UI) gắn – chỉ đọc ở đây.
   * UI.netFit: bảng khuôn danh sách vừa khung (không cần cuộn ngang) → .table-wrap.net-fit (net.css bỏ khung cuộn để tiêu đề cột
   * đứng yên theo trang); bảng rộng hơn → giữ khung cuộn ngang như cũ. --net-top = chiều cao thật của thanh trên (vị trí dính).
   * Ô bảng bị cắt chữ (dấu ba chấm) → di chuột thấy chữ đầy đủ (title gắn khi rê, không đổi nội dung). */
  UI.isNet = () => document.documentElement.classList.contains('net');
  const netTop = () => { const h = document.querySelector('.header'); const v = h && getComputedStyle(h).position === 'fixed' ? Math.round(h.getBoundingClientRect().bottom) : 0; document.documentElement.style.setProperty('--net-top', v + 'px'); };
  UI.netFit = el => {
    if (!UI.isNet()) return;
    const w = el && el.querySelector('.table-wrap'); if (!w) return;
    requestAnimationFrame(() => { w.classList.remove('net-fit'); const t = w.querySelector('table'); if (t && t.scrollWidth <= w.clientWidth + 1) w.classList.add('net-fit'); netTop(); });
  };
  /* NET-2 (D-219 h): bảng trong màn có nhóm bố cục (#content[data-net]) – vừa khung (máy tính ≥ 1200) và không lớp cha nào cắt tràn
   * → .net-fit: net.css cho tiêu đề cột (và dòng tổng ở màn kế hoạch) đứng yên theo trang. Bảng rộng hơn khung giữ khung cuộn ngang như cũ.
   * Màn tự vẽ lại phần thân (tải dữ liệu, đổi tab) → theo dõi #content, đo lại sau 120 ms. */
  UI.netFitAll = () => {
    const c = document.getElementById('content'); if (!c || !UI.isNet()) return;
    // NET-1.7: bảng khuôn (NET-1.3, đo một lần lúc vẽ) rộng ra sau đó (dữ liệu dài, màn 1920) mà còn net-fit → tràn ngang cả trang → trả lại khung cuộn
    c.querySelectorAll('.dl-host .table-wrap.net-fit').forEach(w => { const t = w.querySelector('table'); if (t && t.scrollWidth > w.clientWidth + 1) w.classList.remove('net-fit'); });
    if (!c.dataset.net) return;
    c.querySelectorAll('.table-wrap').forEach(w => {
      if (w.closest('.dl-host, .modal, .drawer')) return;
      const t = w.querySelector(':scope > table'); if (!t) return;
      w.classList.remove('net-fit');
      let ok = innerWidth >= 1200 && t.scrollWidth <= w.clientWidth + 1;
      for (let p = w.parentElement; ok && p && p !== c; p = p.parentElement) { const o = getComputedStyle(p); if (o.overflowX !== 'visible' || o.overflowY !== 'visible') ok = false; }
      if (ok) w.classList.add('net-fit');
    });
    netTop();
  };
  let netObs = null, netT;
  UI.netWatch = el => {
    if (netObs || !el || typeof MutationObserver === 'undefined') return;
    netObs = new MutationObserver(() => { clearTimeout(netT); netT = setTimeout(UI.netFitAll, 120); });
    netObs.observe(el, { childList: true, subtree: true });
  };
  let netRz;
  addEventListener('resize', () => { clearTimeout(netRz); netRz = setTimeout(() => { if (!UI.isNet()) return; netTop(); document.querySelectorAll('.dl-host').forEach(UI.netFit); UI.netFitAll(); }, 150); });
  document.addEventListener('mouseover', e => {
    if (!UI.isNet()) return;
    const td = e.target.closest && e.target.closest('table.dt td'); if (!td || td.title) return;
    const cut = [td, ...td.children].some(x => x.scrollWidth > x.clientWidth + 1);
    if (cut) td.title = (td.innerText || '').replace(/\s+/g, ' ').trim();
  });
  UI.rememberRow = id => { if (!window.APP) return; APP._back = { screen: APP.current, hash: location.hash, scroll: window.scrollY, id }; };
  UI.flashRow = tr => {
    tr.classList.add('dl-hl');
    setTimeout(() => { try { tr.scrollIntoView({ block: 'center' }); } catch (x) { /* trình duyệt cũ */ } }, 60);
    setTimeout(() => tr.classList.remove('dl-hl'), 3500);
  };
  // Bấm ra ngoài → đóng nút lọc thả xuống đang mở (mọi bảng list2); Esc cũng đóng.
  document.addEventListener('click', () => document.querySelectorAll('.dl-host').forEach(h => h._dlClose && h._dlClose()));
  document.addEventListener('keydown', e => { if (e.key === 'Escape') document.querySelectorAll('.dl-host').forEach(h => h._dlClose && h._dlClose()); });
  // ---------- Form sinh từ schema ----------
  const SKIP = new Set(['Id', 'CreatedDate', 'CreatedBy', 'ModifiedDate', 'ModifiedBy', 'DeletedDate', 'DeletedBy', 'DeleteddBy', 'IsDeleted']);
  // UI-6.18 E (D-99 f, CLAUDE.md §4.5 điểm 11): chứng từ có luồng trạng thái – form tự sinh KHÔNG hiện ô trạng thái (đổi bằng nút nghiệp vụ), số chứng từ,
  // người lập / người đề nghị, ngày lập (máy chủ tự sinh, chỉ đọc). Ô chọn Đang hoạt động / Ngừng hoạt động chỉ dùng cho danh mục.
  const DOC_TABLES = new Set(['Order', 'Contract', 'PurchaseRequest', 'PurchaseOrder', 'GoodsReceipt', 'MaterialIssue', 'StockCount', 'ProductionPlan', 'ProductionOrder', 'ProductionBatche', 'PackingOrder', 'DeliveryOrder', 'DeliveryRoute', 'LeaveRequest', 'ShiftSwapRequest', 'CustomerComplaint', 'SupplierIssue', 'CleaningBatch', 'OrderReconciliation', 'MenuChangeRequest']);
  const DOC_AUTO = /^(Status|RequestStatus|ComplaintStatus|IssueStatus|[A-Za-z]*Number|[A-Za-z]*No|PONo|RequestDate|OrderDate|RequesterId|RequestedBy|RequestedByEmployeeId|CreatedBy|ApprovedBy|ApprovedAt|SubmittedAt)$/;
  UI.isDocTable = t => DOC_TABLES.has(t);
  UI.formFields = t => Object.values(Store.colmeta[t]).filter(m => !SKIP.has(m.name) && !Store.isDeprecated(t, m.name) && !UI.hidden(t, m.name) && m.usage !== 'Kỹ thuật' && m.usage !== 'Ẩn (bảo mật)' && m.usage !== 'Hệ thống (PK)' && !(DOC_TABLES.has(t) && DOC_AUTO.test(m.name)));
  // UI-5.4: nhãn tiếng Việt của bảng cho chữ "— Chọn … —" của ô chọn tham chiếu (không hiện tên bảng tiếng Anh).
  const TABLE_VI = {
    OrganizationUnit: 'đơn vị', User: 'người dùng', Employee: 'nhân viên', Person: 'hồ sơ', Company: 'công ty', Customer: 'khách hàng', Supplier: 'nhà cung cấp',
    Ingredient: 'nguyên liệu', Dishe: 'món ăn', Menu: 'thực đơn', Warehouse: 'kho', Vehicle: 'xe', Contract: 'hợp đồng', Order: 'đơn hàng', Shift: 'ca',
    CustomerDeliveryLocation: 'điểm giao', CustomerContact: 'người liên hệ', UnitOfMeasure: 'đơn vị tính', MaterialLot: 'lô nguyên liệu', Recipe: 'công thức',
  };
  UI.tableVi = t => TABLE_VI[t] || String(((Store.cat.funcs || []).find(f => f.table === t) || {}).name || 'giá trị').toLowerCase();
  // UI-5.2: cột datetime mà nghiệp vụ là NGÀY (tên kết thúc bằng Date / DateOfBirth) → ô chỉ chọn ngày, gửi yyyy-MM-dd.
  // Danh sách duy nhất – cột *Date cần cả giờ thì thêm vào DATETIME_KEEP.
  const DATETIME_KEEP = new Set([]);
  UI.isDateOnly = (t, name) => !DATETIME_KEEP.has(t + '.' + name) && /(Date|DateOfBirth)$/.test(name) && !/^(Created|Modified|Deleted)Date$/.test(name);
  // UI-5.5: trạng thái Active / Inactive → chữ tiếng Việt, mặc định Đang hoạt động, không có lựa chọn trống.
  const ACTIVE_VI = { Active: 'Đang hoạt động', Inactive: 'Ngừng hoạt động' };
  const isActiveInactive = codes => codes.length === 2 && codes.includes('Active') && codes.includes('Inactive');
  const activeSelect = (id, name, v) => `<select class="select" id="${id}" name="${name}">${['Active', 'Inactive'].concat(v && !ACTIVE_VI[v] ? [v] : []).map(c => `<option value="${esc(c)}" ${c === (v || 'Active') ? 'selected' : ''}>${esc(ACTIVE_VI[c] || c)}</option>`).join('')}</select>`;
  // Ô chọn từ danh mục: chỉ chữ tiếng Việt; giá trị cũ ngoài danh mục vẫn hiện (chọn sẵn) để không mất khi lưu.
  // Lỗi UAT 2026-11-21 (rà soát danh mục): ô chọn từ danh mục tham chiếu ReferenceLists (Store.refList) cho form riêng; giá trị cũ ngoài danh mục
  // hiện "(giá trị cũ)". Danh mục chưa tải (DEMO / lỗi mạng) → ô gõ thường để không chặn thao tác (máy chủ vẫn kiểm).
  UI.refSelect = (id, list, opt = {}) => {
    const items = Store.refList(list);
    if (!items.length) return `<input class="input" id="${id}" value="${esc(opt.value || '')}" maxlength="100" placeholder="${esc(opt.placeholder || '')}">`;
    return UI.catalogSelect(id, id, items, opt.value || '', !!opt.required, opt.placeholder || '— Chọn —');
  };
  UI.catalogSelect = (id, name, items, v, req, placeholder) => `<select class="select" id="${id}" name="${name}" ${req ? 'required' : ''}><option value="">${esc(placeholder || '— Chọn —')}</option>${items.map(x => `<option value="${esc(x.code)}" ${x.code === v ? 'selected' : ''}>${esc(x.name)}</option>`).join('')}${v && !items.some(x => x.code === v) ? `<option value="${esc(v)}" selected>${esc(v)} (giá trị cũ)</option>` : ''}</select>`;
  UI.input = (t, m, v) => {
    const id = 'f_' + m.name, req = !m.nullable && !m.def;
    if (m.name.endsWith('Id')) {
      const dst = Store.target(t, m.name);
      if (dst) return `<select class="select" id="${id}" name="${m.name}" ${req ? 'required' : ''}><option value="">— Chọn ${esc(UI.tableVi(dst))} —</option>${UI.liveRows(dst, v).slice(0, 400).map(r => `<option value="${esc(r.Id)}" ${r.Id === v ? 'selected' : ''}>${esc(Store.label(dst, r))}</option>`).join('')}</select>`;
      return `<input class="input mono" id="${id}" name="${m.name}" value="${esc(v || '')}" placeholder="Tham chiếu chưa xác định bảng đích (GAP)" ${req ? 'required' : ''}>`;
    }
    const sd = Store.statusDef(t, m.name);
    if (sd && isActiveInactive(sd.codes)) return activeSelect(id, m.name, v);
    if (sd) return `<select class="select" id="${id}" name="${m.name}" ${req ? 'required' : ''}><option value="">${sd.plain ? '— Chọn —' : '—'}</option>${sd.codes.map((c, i) => `<option value="${c}" ${c === v ? 'selected' : ''}>${esc(sd.vi[i] || c)}${sd.plain ? '' : ` (${c})`}</option>`).join('')}${sd.plain && v && !sd.codes.includes(v) ? `<option value="${esc(v)}" selected>${esc(v)} (giá trị cũ)</option>` : ''}</select>`;
    if (m.name === 'Status' || m.name.endsWith('Status')) return activeSelect(id, m.name, v);
    if (m.type === 'bit') return `<select class="select" id="${id}" name="${m.name}"><option value="1" ${v ? 'selected' : ''}>Có</option><option value="0" ${!v ? 'selected' : ''}>Không</option></select>`;
    if (m.type === 'date' || (/^datetime/.test(m.type) && UI.isDateOnly(t, m.name))) return `<input type="date" class="input" id="${id}" name="${m.name}" value="${esc(U.day(v))}" ${req ? 'required' : ''}>`;
    if (/^datetime/.test(m.type)) return `<input type="datetime-local" class="input" id="${id}" name="${m.name}" value="${esc(v ? String(v).slice(0, 16) : '')}" ${req ? 'required' : ''}>`;
    if (m.type.startsWith('time')) return `<input type="time" class="input" id="${id}" name="${m.name}" value="${esc(U.time(v))}">`;
    if (/decimal|int|bigint/.test(m.type)) return `<input type="number" step="any" class="input" id="${id}" name="${m.name}" value="${v ?? ''}" ${req ? 'required' : ''}>`;
    if (/max\)$/.test(m.type) && /Note|Description|Instructions|Reason|Resolution|Remark|Address|Changes|Comment/.test(m.name)) return `<textarea class="input" rows="2" id="${id}" name="${m.name}">${esc(v || '')}</textarea>`;
    const ml = (m.type.match(/\((\d+)\)/) || [])[1];
    return `<input class="input" id="${id}" name="${m.name}" value="${esc(v || '')}" ${ml ? `maxlength="${ml}"` : ''} ${req ? 'required' : ''}>`;
  };
  // ---------- MA-1 (D-63): cột ẩn + form khách hàng theo loại ----------
  // CIF = Code (máy chủ gán) – chỉ dùng cho môi trường ngân hàng, KHÔNG hiển thị ở form / danh sách / hồ sơ (D-63 h, j).
  // Segment (Phân khúc) – anh bỏ khỏi hệ thống 2026-11-22 (GAP-REF-05); cột DB giữ nguyên, không dùng.
  // UI-6.12 (D-90): mọi thực đơn là thực đơn chung – ẩn trường loại thực đơn trên form.
  // UI-6.21 (D-102): nhóm nguyên liệu / nhóm món chỉ 1 cấp – ẩn nhóm cha (không xóa cột).
  const HIDDEN = { Customer: new Set(['CIF', 'Segment']), Menu: new Set(['MenuType']), IngredientCategorie: new Set(['ParentId']), DishCategorie: new Set(['ParentId']) };
  UI.hidden = (t, col) => !!(HIDDEN[t] && HIDDEN[t].has(col));
  // D-63 g: trường theo loại khách hàng. req = bắt buộc trên giao diện (máy chủ kiểm lại; Chi nhánh chỉ bắt buộc khi đã có chi nhánh).
  const CUSTOMER_FIELDS = {
    BUSINESS: {
      req: ['LegalName', 'TaxCode', 'Address', 'PhoneNumber'],   // CUST-1.A (D-205): 4 trường bắt buộc; người đại diện / liên hệ ở bảng CustomerContact (form API: modules/customer-form.js)
      opt: ['BranchId', 'BusinessRegistrationNumber', 'RegistrationDate', 'RegistrationPlace', 'DisplayName', 'Email', 'Industry', 'CompanySize', 'Source', 'UserAssignId', 'Status', 'Note'],
    },
    INDIVIDUAL: {
      req: ['LastName', 'FirstName', 'Address', 'PhoneNumber'],
      opt: ['BranchId', 'Gender', 'DateOfBirth', 'IdentityNumber', 'IdentityDate', 'IdentityPlace', 'Occupation', 'Email', 'TaxCode', 'Source', 'UserAssignId', 'Status', 'Note'],
    },
  };
  const CUSTOMER_LABEL = {
    LegalName: 'Tên doanh nghiệp', DisplayName: 'Tên giao dịch', TaxCode: 'Mã số thuế', LegalRepresentativeName: 'Người đại diện pháp luật',
    ContactPersonName: 'Người liên hệ', ContactPersonPhone: 'SĐT người liên hệ', ContactPersonEmail: 'Email người liên hệ', PhoneNumber: 'Điện thoại',
    BranchId: 'Chi nhánh phục vụ', BusinessRegistrationNumber: 'Số ĐKKD (trống = MST)', RegistrationDate: 'Ngày cấp ĐKKD', RegistrationPlace: 'Nơi cấp ĐKKD',
    Industry: 'Ngành', CompanySize: 'Quy mô', Source: 'Nguồn', UserAssignId: 'NV phụ trách', LastName: 'Họ', FirstName: 'Tên',
    Gender: 'Giới tính', DateOfBirth: 'Ngày sinh', IdentityNumber: 'Số CCCD (12 số)', IdentityDate: 'Ngày cấp CCCD', IdentityPlace: 'Nơi cấp CCCD', Occupation: 'Nghề nghiệp',
  };
  const customerType = v => (String(v || '').toUpperCase() === 'INDIVIDUAL' ? 'INDIVIDUAL' : 'BUSINESS');
  // UI-5.7: kiểm tại ô – CÙNG quy tắc với máy chủ (nguồn: AppDelicare.Services/Implement/CustomerService.cs – CheckRules + các GeneratedRegex).
  const CUS_RX = { bizTax: /^\d{10}(-\d{3})?$/, personTax: /^\d{10}$/, identity: /^\d{12}$/, phone: /^(0\d{9}|\+84\d{9})$/, phoneSep: /[\s.\-()]/g, email: /^[^@\s]+@[^@\s]+\.[^@\s]+$/ };
  const CUS_DATE_NOT_FUTURE = new Set(['DateOfBirth', 'IdentityDate', 'RegistrationDate']);
  /** Lỗi của 1 ô khách hàng ('' = hợp lệ). vals = giá trị đang nhập của cả form (kiểm chéo ngày cấp CCCD ≥ ngày sinh). */
  UI.customerFieldError = (name, value, cusType, vals) => {
    const v = value === null || value === undefined ? '' : String(value).trim();
    if (!v) return '';
    if (name === 'TaxCode') return (cusType === 'INDIVIDUAL' ? CUS_RX.personTax : CUS_RX.bizTax).test(v) ? '' : (cusType === 'INDIVIDUAL' ? 'Mã số thuế cá nhân gồm 10 số' : 'Mã số thuế gồm 10 số hoặc 10-3 số (vd. 0312345678-001)');
    if (name === 'IdentityNumber') return CUS_RX.identity.test(v) ? '' : 'Số CCCD gồm đúng 12 số';
    if (name === 'PhoneNumber' || name === 'ContactPersonPhone') return CUS_RX.phone.test(v.replace(CUS_RX.phoneSep, '')) ? '' : 'Số điện thoại: 0 + 9 số hoặc +84 + 9 số';
    if (name === 'Email' || name === 'ContactPersonEmail') return CUS_RX.email.test(v) ? '' : 'Email không đúng định dạng';
    if (CUS_DATE_NOT_FUTURE.has(name)) {
      if (v > Store.ctx.date) return 'Không được sau hôm nay';
      if (name === 'IdentityDate' && vals && vals.DateOfBirth && v < String(vals.DateOfBirth)) return 'Ngày cấp CCCD phải từ ngày sinh trở đi';
    }
    return '';
  };
  // UI-5 (D-63 r): dữ liệu form khách hàng – chế độ API lấy Customer/GetFormOptions; DEMO dựng từ dữ liệu cục bộ + catalog.
  const localCustomerOptions = () => {
    const cat = c => { const d = Store.statusDef('Customer', c); return d ? d.codes.map((code, i) => ({ code, name: d.vi[i] || code })) : []; };
    const branches = Store.rows('OrganizationUnit').filter(u => u.UnitType === 'BRANCH');
    return {
      branchRequired: branches.length > 0,
      listBranch: branches.map(u => ({ code: u.Id, name: u.Name || u.Code, hint: u.Code })),
      listAssignee: Store.rows('User').filter(u => u.IsActive !== false && u.IsActive !== 0).map(u => ({ code: u.Id, name: Store.label('User', u), hint: u.UserName })),
      catalogs: { Industry: cat('Industry'), CompanySize: cat('CompanySize'), Gender: cat('Gender'), Source: cat('Source') },
    };
  };
  UI.customerOptions = () => (Store.isLive ? Store.query('Customer/GetFormOptions').then(x => (x.ok && x.data ? x.data : localCustomerOptions())) : Promise.resolve(localCustomerOptions()));
  // UI-5.8: khối Điểm giao đầu tiên (chỉ khi tạo mới) – khóa gửi lên FirstLocation.* (CustomerRequest.FirstLocation).
  const FIRST_LOC = [['Name', 'Tên điểm giao', 'text'], ['Address', 'Địa chỉ điểm giao', 'text'], ['DeliveryWindowFrom', 'Giờ nhận từ', 'time'], ['DeliveryWindowTo', 'Giờ nhận đến', 'time']];
  UI.form = (t, row, opt = {}) => {
    const editing = !!(row && row.Id), rec = Object.assign({}, opt.defaults || {}, row || {});
    const isCustomer = t === 'Customer' && !opt.fields;
    let cusType = customerType(rec.CustomerType);
    // UI-5.6: tạo mới khách hàng → chọn loại trước (2 nút lớn), chưa chọn sẵn; sửa → giữ loại (D-63 i).
    let typeChosen = !isCustomer || editing || !!(opt.defaults && opt.defaults.CustomerType);
    let cusOpt = isCustomer ? localCustomerOptions() : null;
    const firstLoc = { open: false, Name: '', Address: '', DeliveryWindowFrom: '', DeliveryWindowTo: '' };
    let autoDisplay = rec.DisplayName && rec.DisplayName === rec.LegalName ? rec.DisplayName : null;   // UI-5.9
    // Trường của form: khách hàng theo loại (D-63 g); bảng khác sinh từ schema như cũ.
    const fieldsOf = () => {
      if (!isCustomer) return (opt.fields ? opt.fields.map(f => Store.colmeta[t][f]).filter(Boolean) : UI.formFields(t));
      if (!typeChosen) return [];
      const d = CUSTOMER_FIELDS[cusType];
      // FIX-E2E-1.1 (D-163 h, #2): 0 – 1 chi nhánh → ẩn ô "Chi nhánh phục vụ" (1 chi nhánh: máy khách tự điền – dòng rec.BranchId bên dưới).
      const hideBranch = (cusOpt.listBranch || []).length <= 1;
      return ['Code', 'CustomerType'].concat(d.req, d.opt).filter(f => !(hideBranch && f === 'BranchId')).map(f => Store.colmeta[t][f]).filter(Boolean);
    };
    // opt.optional: cột NOT NULL nhưng máy chủ tự điền khi trống (vd. MENU-4.5 mã / thứ tự tiêu chí ATTP).
    const isReq = m => isCustomer ? CUSTOMER_FIELDS[cusType].req.includes(m.name) || m.name === 'CustomerType' || (m.name === 'BranchId' && !!cusOpt.branchRequired) : ((!m.nullable && !m.def && !(opt.optional || []).includes(m.name)) || (opt.required || []).includes(m.name));
    const labelOf = m => (isCustomer && CUSTOMER_LABEL[m.name]) || U.colLabel(m.name);
    // MA-1 (D-63 k): nhóm mã từ api/Common/GetCodeRules – G1 chỉ đọc "(tự sinh khi lưu)", G2 chữ hoa không dấu.
    const ruleOf = m => Store.codeRule(t, m.name);
    // UI-SELECT-1: ô tìm nằm trong danh sách thả xuống (UI.enhanceSelects) – không còn ô tìm riêng phía trên.
    const searchable = (id, selectHtml) => selectHtml;
    const customerInput = m => {
      const v = rec[m.name], id = 'f_' + m.name, cats = cusOpt.catalogs || {};
      if (m.name === 'BranchId') {
        const items = (cusOpt.listBranch || []).map(x => ({ code: x.code, name: x.name + (x.hint && x.hint !== x.name ? ' · ' + x.hint : '') }));
        const html = UI.catalogSelect(id, m.name, items, v, isReq(m), '— Chọn chi nhánh —');
        return items.length > 8 ? searchable(id, html, 'Tìm chi nhánh…') : html;
      }
      if (m.name === 'UserAssignId') {
        const items = (cusOpt.listAssignee || []).map(x => ({ code: x.code, name: x.name + (x.hint && x.hint !== x.name ? ' (' + x.hint + ')' : '') }));
        return searchable(id, UI.catalogSelect(id, m.name, items, v, false, '— Chọn nhân viên phụ trách —'), 'Tìm theo tên / tên đăng nhập…');
      }
      if (m.name === 'Status') return null;   // UI-5.5: UI.input → Đang hoạt động / Ngừng hoạt động, mặc định Đang hoạt động, không có ô trống
      if (cats[m.name]) return UI.catalogSelect(id, m.name, cats[m.name], v, isReq(m), '— Chọn ' + labelOf(m).toLowerCase() + ' —');
      return null;
    };
    // LOC-1 (2026-11-22): điểm giao của khách doanh nghiệp – Người nhận chọn trong danh sách người liên hệ của khách (máy chủ kiểm lại), chọn xong tự điền SĐT.
    const isLocation = t === 'CustomerDeliveryLocation';
    const recipientPick = () => {
      const cus = Store.get('Customer', valueOfRec('CustomerId'));
      if (!cus || String(cus.CustomerType || '').toUpperCase() !== 'BUSINESS') return null;
      const cts = Store.by('CustomerContact', 'CustomerId', cus.Id).filter(c => !c.IsDeleted && (!c.Status || c.Status === 'Active'))
        .sort((a, b) => (b.IsPrimary ? 1 : 0) - (a.IsPrimary ? 1 : 0) || String(a.FullName || a.Name).localeCompare(String(b.FullName || b.Name)));
      const cur = rec.ContactName || '';
      const nameOf = c => c.FullName || c.Name || '';
      const known = cts.some(c => nameOf(c).toLowerCase() === cur.toLowerCase());
      return `<select class="select" id="f_ContactName" name="ContactName" required data-recipient="1"><option value="">${cts.length ? '— Chọn người liên hệ —' : '— Khách chưa có người liên hệ –  thêm ở mục Người liên hệ —'}</option>${cur && !known ? `<option value="${esc(cur)}" data-phone="${esc(rec.ContactPhone || '')}" selected>${esc(cur)} (giá trị cũ)</option>` : ''}${cts.map(c => `<option value="${esc(nameOf(c))}" data-phone="${esc(c.Phone || '')}" ${nameOf(c).toLowerCase() === cur.toLowerCase() ? 'selected' : ''}>${esc(nameOf(c))}${c.Position ? ' – ' + esc(c.Position) : ''}${c.Phone ? ' · ' + esc(c.Phone) : ''}${c.IsPrimary ? ' (chính)' : ''}</option>`).join('')}</select>`;
    };
    function valueOfRec(name) { const el = document.querySelector('.modal #f_' + name); return el && el.value ? el.value : rec[name]; }
    // KH-TEST-1.3 (D-199 h – T9): vị trí điểm giao = hộp "Đặt vị trí" (vị trí máy / dán tọa độ / link Google Maps – modules/geo-pick.js) thay 2 ô số Vĩ độ / Kinh độ.
    const geoTxt = (la, lo) => (la !== null && la !== undefined && la !== '' && lo !== null && lo !== undefined && lo !== '' ? `${Math.round(la * 1e5) / 1e5}, ${Math.round(lo * 1e5) / 1e5}` : 'chưa đặt');
    const geoWidget = () => `<div class="geo-loc" data-geo-id="${esc(rec.Id || '')}"><input type="hidden" id="f_Latitude" value="${esc(rec.Latitude ?? '')}"><input type="hidden" id="f_Longitude" value="${esc(rec.Longitude ?? '')}">
      <button type="button" class="btn sm" data-geo-loc>📍 Đặt vị trí…</button><span class="small muted" data-geo-v>${esc(geoTxt(rec.Latitude, rec.Longitude))}</span><button type="button" class="lk small ${rec.Latitude != null && rec.Latitude !== '' ? '' : 'hide'}" data-geo-clr>Bỏ vị trí</button></div>`;
    const inputOf = m => {
      const r = ruleOf(m), v = rec[m.name];
      if (isLocation && m.name === 'Latitude' && Store.isLive && APP.geoPickDialog) return geoWidget();
      if (isLocation && m.name === 'ContactName') { const pick = recipientPick(); if (pick) return pick; }
      if (r && r.group === 'G1') return `<input class="input mono" id="f_${m.name}" name="${m.name}" value="${esc(v || '')}" placeholder="(tự sinh khi lưu)" readonly data-g1="1" title="Mã do máy chủ tự sinh${r.prefix ? ' – ' + esc(r.prefix) : ''}">`;
      if (isCustomer && m.name === 'CustomerType') {
        // Loại khách khóa sau khi lưu (D-63 i) – đổi loại chỉ khi chưa có hợp đồng / đơn, máy chủ kiểm và cấp mã mới.
        return `<select class="select" id="f_CustomerType" name="CustomerType" required ${editing && !opt.allowTypeChange ? 'data-locked="1"' : ''}>${['BUSINESS', 'INDIVIDUAL'].map(c => `<option value="${c}" ${c === cusType ? 'selected' : ''}>${c === 'BUSINESS' ? 'Doanh nghiệp' : 'Cá nhân'}</option>`).join('')}</select>`;
      }
      let html = (isCustomer && customerInput(m)) || UI.input(t, m, v);
      if ((opt.optional || []).includes(m.name)) html = html.replace(' required', '').replace('<input ', `<input placeholder="${m.name === 'SortOrder' ? '(cuối danh sách)' : '(tự sinh khi để trống)'}" `);
      return r && r.group === 'G2' ? html.replace('<input ', '<input data-g2="1" ') : html;
    };
    const fieldHtml = m => {
      if (isLocation && m.name === 'Longitude' && Store.isLive && APP.geoPickDialog) return '';
      if (isLocation && m.name === 'Latitude' && Store.isLive && APP.geoPickDialog) return `<div class="field"><label>Vị trí</label>${inputOf(m)}</div>`;
      const req = isReq(m) && !(ruleOf(m) && ruleOf(m).group === 'G1');
      const wide = /max\)$/.test(m.type) && /Note|Description|Instructions|Reason|Resolution|Address/.test(m.name);
      return `<div class="field ${wide ? 'full' : ''}"><label for="f_${m.name}">${esc(labelOf(m))}${req ? ' <span class="req">*</span>' : ''}${Store.isLive ? '' : ` <code>${m.name} · ${m.type}</code>`}</label>${inputOf(m)}${m.def && !Store.isLive ? `<span class="hint">DEFAULT ${esc(m.def)}</span>` : ''}<span class="err hide"></span></div>`;
    };
    const typePickHtml = () => `<div class="type-pick"><p class="muted">Chọn loại khách hàng trước – mỗi loại có bộ thông tin riêng (mã KHB- / KHC- do máy chủ cấp).</p><div class="type-pick-grid">
      <button type="button" class="type-pick-btn" data-pick="BUSINESS"><b>Doanh nghiệp</b><span>Công ty, bệnh viện, nhà máy, trường học… – có mã số thuế, người đại diện, người liên hệ</span></button>
      <button type="button" class="type-pick-btn" data-pick="INDIVIDUAL"><b>Cá nhân</b><span>Khách lẻ / hộ gia đình – họ tên, CCCD, ngày sinh</span></button></div></div>`;
    const firstLocHtml = () => (!isCustomer || editing || !Store.isLive) ? '' : `<div class="first-loc mt" id="flBox"><div class="spread"><span><b>Điểm giao đầu tiên</b> <span class="muted small">(tùy chọn – tạo cùng lúc với khách hàng)</span></span>
      <button type="button" class="btn xs" id="flToggle">${firstLoc.open ? 'Bỏ điểm giao' : I('plus') + ' Thêm điểm giao ngay'}</button></div>
      <div class="form-grid ${firstLoc.open ? '' : 'hide'}" id="flBody">${FIRST_LOC.map(([k, l, type]) => `<div class="field ${k === 'Address' ? 'full' : ''}"><label for="fl_${k}">${l}${k === 'Name' || k === 'Address' ? ' <span class="req">*</span>' : ''}</label><input class="input" type="${type}" id="fl_${k}" value="${esc(firstLoc[k] || '')}"><span class="err hide"></span></div>`).join('')}</div></div>`;
    let fields = fieldsOf();
    // BIZ-3.6 (D-77 – A10): nhóm Điều khoản – ngưỡng thất thoát khay % lưu Customer.ExternalData.containerLossMaxPct (trống = cấu hình chung).
    const extOf = () => { try { return JSON.parse((row && row.ExternalData) || '{}') || {}; } catch (e) { return {}; } };
    const termsHtml = () => !isCustomer ? '' : `<div class="mt"><div class="panel-title mb">Điều khoản</div><div class="form-grid"><div class="field"><label>Ngưỡng thất thoát khay (%)</label><input type="number" class="input" id="f_xLoss" min="0" max="100" step="0.1" value="${esc(extOf().containerLossMaxPct ?? '')}" placeholder="Theo cấu hình chung"><span class="err hide"></span><span class="small muted">Vượt ngưỡng → cảnh báo thất thoát khay của khách. Trống = theo cấu hình chung.</span></div></div></div>`;
    // HR-ACC-1.8 (D-82 f): tạo nhân viên → ô "Cấp tài khoản web" (lưu xong máy chủ tạo yêu cầu duyệt "Cấp tài khoản" cho IT; nhóm gợi ý theo chức danh).
    const accountHtml = () => (t !== 'Employee' || editing || !Store.isLive) ? '' : `<label class="check mt" style="display:flex;gap:8px;align-items:flex-start"><input type="checkbox" id="f_xWebAccount"><span><b>Cấp tài khoản web</b><span class="small muted" style="display:block">${accNow() ? 'Lưu xong mở hộp Tạo tài khoản – tạo ngay, không qua duyệt (tên đăng nhập gợi ý, nhóm quyền theo chức danh, mật khẩu tạm).' : 'Lưu xong gửi yêu cầu "Cấp tài khoản" cho IT duyệt – nhóm quyền gợi ý theo chức danh, IT xem mật khẩu tạm một lần sau khi tạo.'}</span></span></label>`;
    // anh 20/12/2026: người có quyền Thêm ở màn Tài khoản tạo thẳng (không gửi đề nghị chờ duyệt).
    const accNow = () => (Store.perm('adm-user') || {}).add === true && !!APP.accountCreate;
    const formHtml = () => (isCustomer && !typeChosen) ? typePickHtml() : `<div id="frmErr" class="notice warn hide"></div><form class="form-grid" novalidate>${fields.map(fieldHtml).join('')}</form>${termsHtml()}${firstLocHtml()}${accountHtml()}`;
    // Chế độ thật: không hiện ghi chú kỹ thuật của mockup (tên bảng, cột SQL) – CLAUDE.md 4.4.
    const body = `${Store.isLive ? '' : `<div class="notice info">${I('database')}<div><b>Form sinh từ cấu trúc bảng <code>dbo.${t}</code></b>Trường bắt buộc (<span class="req" style="color:var(--net-red-t,var(--red))">*</span>) = cột NOT NULL không có DEFAULT trong SQL. Tên cột SQL hiển thị cạnh nhãn. Cột deprecated không hiển thị.</div></div>`}<div id="frmBody">${formHtml()}</div>`;
    UI.modal({
      title: opt.plainTitle ? (opt.title || t) : (editing ? 'Chỉnh sửa – ' : 'Tạo mới – ') + (opt.title || t), sub: Store.isLive ? '' : `dbo.${t} · ${fields.length} trường`, size: 'lg', body,
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="frmSave">${I('ok')} ${opt.saveLabel || (editing ? 'Lưu thay đổi' : 'Tạo mới')}</button>`,
      onMount: (m, close) => {
        const host = m.querySelector('#frmBody');
        const btn = m.querySelector('#frmSave');
        const showErr = msg => { const box = m.querySelector('#frmErr'); if (!box) return; box.innerHTML = I('alert') + '<div>' + esc(msg) + '</div>'; box.classList.remove('hide'); box.scrollIntoView({ block: 'nearest' }); };
        const setErr = (el, msg) => { const fld = el && el.closest('.field'); if (!fld) return; const err = fld.querySelector('.err'); fld.classList.toggle('invalid', !!msg); err.textContent = msg || ''; err.classList.toggle('hide', !msg); };
        const valueOf = name => { const el = m.querySelector('#f_' + name); return el ? el.value : rec[name]; };
        const valuesNow = () => { const o = {}; fields.forEach(f => { o[f.name] = valueOf(f.name); }); return o; };
        // UI-5.7: lỗi định dạng hiện ngay khi rời ô (cùng quy tắc máy chủ).
        const checkField = name => { const el = m.querySelector('#f_' + name); if (!el || !isCustomer) return ''; const msg = UI.customerFieldError(name, el.value, cusType, valuesNow()); setErr(el, msg); return msg; };
        const checkFirstLoc = full => {
          if (!firstLoc.open) return true;
          let ok = true;
          const el = k => m.querySelector('#fl_' + k);
          ['Name', 'Address'].forEach(k => { const miss = full && !el(k).value.trim(); setErr(el(k), miss ? 'Bắt buộc' : ''); if (miss) ok = false; });
          const from = el('DeliveryWindowFrom').value, to = el('DeliveryWindowTo').value, bad = from && to && from >= to;
          setErr(el('DeliveryWindowTo'), bad ? 'Giờ nhận từ phải nhỏ hơn giờ nhận đến' : '');
          return ok && !bad;
        };
        // Giữ giá trị đã nhập khi vẽ lại form (đổi loại khách / tải xong dữ liệu form).
        const collect = () => {
          fields.forEach(f => { const el = m.querySelector('#f_' + f.name); if (el && !el.dataset.g1) rec[f.name] = el.value === '' ? null : el.value; });
          FIRST_LOC.forEach(([k]) => { const el = m.querySelector('#fl_' + k); if (el) firstLoc[k] = el.value; });
        };
        const redraw = () => { fields = fieldsOf(); host.innerHTML = formHtml(); wire(); };
        // Gắn sự kiện 1 lần cho mỗi phần tử (wire chạy lại sau khi thay từng ô – không gắn trùng).
        const fresh = el => !!el && !el.dataset.w && !!(el.dataset.w = '1');
        const wire = () => {
          btn.disabled = isCustomer && !typeChosen;
          host.querySelectorAll('[data-pick]').forEach(b => b.onclick = () => { cusType = b.dataset.pick; rec.CustomerType = cusType; typeChosen = true; redraw(); const first = host.querySelector('.form-grid input:not([readonly]), .form-grid select:not([disabled])'); first && first.focus(); });
          host.querySelectorAll('[data-g2]').forEach(el => fresh(el) && el.addEventListener('input', () => { const p = el.selectionStart, v = Store.userCode(el.value); if (v !== el.value) { el.value = v; try { el.setSelectionRange(p, p); } catch (e) { /* bỏ qua */ } } }));
          // Ô chọn có tìm kiếm: gõ để lọc danh sách (bỏ dấu, không phân biệt hoa thường).
          const fold = s => String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
          host.querySelectorAll('[data-search-for]').forEach(inp => fresh(inp) && inp.addEventListener('input', () => {
            const sel = host.querySelector('#' + inp.dataset.searchFor), q = fold(inp.value.trim());
            [...sel.options].forEach((o, i) => { o.hidden = i > 0 && !!q && !fold(o.textContent).includes(q) && !o.selected; });
            const hits = [...sel.options].filter((o, i) => i > 0 && !o.hidden);
            if (q && hits.length === 1) { sel.value = hits[0].value; }
          }));
          if (isCustomer) {
            fields.forEach(f => { const el = host.querySelector('#f_' + f.name); if (fresh(el)) el.addEventListener('blur', () => checkField(f.name)); });
            const dob = host.querySelector('#f_DateOfBirth'); if (dob && !dob.dataset.wd) { dob.dataset.wd = '1'; dob.addEventListener('change', () => checkField('IdentityDate')); }
            // UI-5.9: nhập Tên doanh nghiệp → tự điền Tên giao dịch khi ô này còn trống (hoặc vẫn là giá trị tự điền).
            const legal = host.querySelector('#f_LegalName'), disp = host.querySelector('#f_DisplayName');
            if (legal && disp && !legal.dataset.wl) legal.dataset.wl = '1', legal.addEventListener('input', () => { if (!disp.value || disp.value === autoDisplay) { disp.value = legal.value; autoDisplay = legal.value; } });
            const tg = host.querySelector('#flToggle');
            if (tg) tg.onclick = () => { collect(); firstLoc.open = !firstLoc.open; if (firstLoc.open && !firstLoc.Address) firstLoc.Address = valueOf('Address') || ''; redraw(); if (firstLoc.open) { const n = host.querySelector('#fl_Name'); n && n.focus(); } };
            host.querySelectorAll('#flBody input').forEach(el => fresh(el) && el.addEventListener('blur', () => checkFirstLoc(false)));
          }
          const ct = host.querySelector('#f_CustomerType');
          if (ct && isCustomer) {
            if (ct.dataset.locked) { ct.disabled = true; ct.title = 'Loại khách hàng khóa sau khi lưu (D-63 i)'; }
            ct.onchange = () => { collect(); cusType = customerType(ct.value); rec.CustomerType = cusType; redraw(); };
          }
        };
        // UI-5.4: chi nhánh đúng 1 → chọn sẵn khi tạo mới.
        const applyOptions = o => {
          cusOpt = o || cusOpt;
          if (!editing && !rec.BranchId && (cusOpt.listBranch || []).length === 1) rec.BranchId = cusOpt.listBranch[0].code;
        };
        if (isCustomer) applyOptions(cusOpt);
        wire();
        if (isLocation) {
          // Đổi khách → vẽ lại ô Người nhận; chọn người nhận → điền SĐT theo người liên hệ.
          const redrawRecipient = () => { const el = m.querySelector('#f_ContactName'), fld = el && el.closest('.field'); if (!fld) return; rec.ContactName = el.value || null; const meta = fields.find(f => f.name === 'ContactName'); if (!meta) return; const tmp = document.createElement('div'); tmp.innerHTML = fieldHtml(meta); fld.replaceWith(tmp.firstElementChild); };
          m.addEventListener('change', e => {
            if (e.target.id === 'f_CustomerId') { rec.CustomerId = e.target.value; redrawRecipient(); }
            if (e.target.id === 'f_ContactName' && e.target.dataset.recipient) { const o = e.target.selectedOptions[0], ph = m.querySelector('#f_ContactPhone'); if (o && ph && o.dataset.phone) ph.value = o.dataset.phone; }
          });
          Store.ensure('CustomerContact').then(() => { if (host.isConnected) redrawRecipient(); });
        }
        // Quy tắc mã / dữ liệu form tải xong sau khi mở form → CHỈ thay các ô phụ thuộc dữ liệu đó (ô mã, ô chọn danh mục / chi nhánh / NV phụ trách).
        // Không vẽ lại cả form: người dùng có thể đang mở hộp chọn ngày / đang gõ – thay ô sẽ làm mất giá trị vừa chọn (lỗi UAT 2026-11-21).
        const OPTION_FIELDS = new Set(['BranchId', 'UserAssignId', 'Industry', 'CompanySize', 'Gender', 'Source']);
        const softRefresh = () => {
          if (!host.isConnected || (isCustomer && !typeChosen)) return;
          fields.filter(f => ruleOf(f) || (isCustomer && OPTION_FIELDS.has(f.name)) || Store.isRefCol(t, f.name) || (f.name.endsWith('Id') && !!Store.target(t, f.name))).forEach(f => {
            const el = m.querySelector('#f_' + f.name), fld = el && el.closest('.field');
            if (!fld || fld.contains(document.activeElement)) return;
            if (!el.dataset.g1) rec[f.name] = el.value === '' ? null : el.value;
            const tmp = document.createElement('div'); tmp.innerHTML = fieldHtml(f);
            fld.replaceWith(tmp.firstElementChild);
          });
          wire();
        };
        // Lỗi UAT 2026-11-21: tải sẵn bảng đích của các ô tham chiếu (…Id) – ô chọn vẽ khi bảng chưa tải sẽ trống, tải xong vẽ lại ô đó.
        const fkTables = [...new Set(fields.filter(f => f.name.endsWith('Id') && Store.target(t, f.name)).map(f => Store.target(t, f.name)))];
        if (Store.isLive) Promise.all([Store.loadCodeRules(), Store.loadRefLists(), Promise.all(fkTables.map(x => Store.ensure(x))), isCustomer ? UI.customerOptions().then(applyOptions) : null]).then(softRefresh);
        // Lỗi máy chủ: hiện đầu form + tô đỏ ô có nhãn nằm trong thông báo (nhãn dài khớp trước, tránh "Email" ăn vào "Email người liên hệ").
        const markServer = msg => {
          let rest = String(msg || '');
          fields.map(f => ({ f, l: labelOf(f).replace(/\s*\(.*\)$/, '') })).sort((a, b) => b.l.length - a.l.length).forEach(({ f, l }) => {
            if (l && rest.includes(l)) { rest = rest.split(l).join(' '); setErr(m.querySelector('#f_' + f.name), ' '); }
          });
          if (/^Điểm giao đầu tiên/.test(String(msg || ''))) FIRST_LOC.forEach(([k]) => { const el = m.querySelector('#fl_' + k); if (el && (!el.value || /giờ/.test(msg))) setErr(el, ' '); });
        };
        btn.onclick = () => {
          if (isCustomer && !typeChosen) return;
          let ok = true; const out = {};
          const box = m.querySelector('#frmErr'); box && box.classList.add('hide');
          fields.forEach(f => {
            const el = m.querySelector('#f_' + f.name); if (!el) return;
            setErr(el, '');
            if (el.dataset.g1) return;   // G1: máy chủ sinh – không gửi
            let v = el.value;
            if (v === '') v = null;
            else if (f.type === 'bit') v = +v;
            else if (/decimal|int|bigint/.test(f.type)) v = Number(v);
            if (isReq(f) && v === null) { ok = false; setErr(el, 'Bắt buộc'); }
            else if (isCustomer && checkField(f.name)) ok = false;
            out[f.name] = v;
          });
          if (isCustomer) out.CustomerType = cusType;
          if (isCustomer) { const xl = m.querySelector('#f_xLoss'); if (xl) { const n = xl.value === '' ? null : Number(xl.value); if (n !== null && !(n >= 0 && n <= 100)) { ok = false; setErr(xl, 'Từ 0 đến 100'); } else out.ExternalData = JSON.stringify(Object.assign(extOf(), { containerLossMaxPct: n })); } }
          if (isCustomer && !checkFirstLoc(true)) ok = false;
          const v2 = opt.validate && opt.validate(out); if (v2) { ok = false; showErr(v2); }
          if (!ok) { const bad = m.querySelector('.field.invalid'); bad && bad.scrollIntoView({ block: 'nearest' }); return; }
          // opt.submit: màn hình tự lưu qua action nghiệp vụ (vd. LeaveRequest/Create) thay cho Insert / Update chung.
          if (opt.submit) return opt.submit(out, close);
          // MA-1.8: ghi CHỜ API – đóng form + báo thành công chỉ khi máy chủ xác nhận; lỗi → giữ form, hiện lỗi tại chỗ.
          const payload = editing ? Object.assign({}, row, out) : Object.assign({}, opt.defaults || {}, out);
          const waBox = m.querySelector('#f_xWebAccount'), waNow = !!(waBox && waBox.checked && accNow());
          if (waBox && waBox.checked && !waNow) payload.RequestWebAccount = true;
          if (isCustomer && !editing && firstLoc.open) FIRST_LOC.forEach(([k]) => { const el = m.querySelector('#fl_' + k); if (el && el.value.trim()) payload['FirstLocation.' + k] = el.value.trim(); });
          btn.disabled = true; btn.setAttribute('aria-busy', 'true'); const old = btn.innerHTML; btn.innerHTML = 'Đang lưu…'; // NET-FIX-2: trạng thái đang chạy (khác nút bị khóa)
          Store.save(t, editing ? 'Update' : 'Insert', payload).then(r => {
            btn.disabled = false; btn.removeAttribute('aria-busy'); btn.innerHTML = old;
            if (!r.ok) { showErr(r.message || 'Không lưu được'); markServer(r.message); return; }
            close();
            const saved = r.row || payload;
            // UI-5.8: khách mới có liên hệ chính / điểm giao do máy chủ tạo → tải lại 2 bảng con.
            if (isCustomer && !editing && Store.isLive) Store.reload(['CustomerContact', 'CustomerDeliveryLocation']);
            UI.toast(esc(r.message || ((editing ? 'Đã cập nhật ' : 'Đã tạo ') + (Store.label(t, saved) || ''))) + (r.demo ? ` <small>(dbo.${t} · DEMO)</small>` : ''), 'ok');
            opt.onSave && opt.onSave(saved);
            // Tạo ngay: Insert không trả Id → tìm nhân viên vừa tạo (cùng họ tên, mới nhất) sau khi tải lại bảng.
            if (waNow) {
              const e = Store.rows('Employee').filter(x => x.FullName === payload.FullName).sort((a, b) => String(b.CreatedDate || '').localeCompare(String(a.CreatedDate || '')))[0];
              if (e) APP.accountCreate({ employee: { id: e.Id, fullName: e.FullName, code: e.Code || e.EmployeeCode, positionId: e.PositionId, positionName: (Store.get('Position', e.PositionId) || {}).Name || '' }, mode: 'create', title: 'Tạo tài khoản web' });
              else UI.toast('Chưa mở được hộp tạo tài khoản – bấm "Tạo tài khoản" trên dòng nhân viên', 'warn');
            }
          });
        };
      }
    });
  };
  // ---------- UI-2R (D-69 b): khối thông tin rút gọn – thành phần chung của mọi màn chi tiết ----------
  // UI.infoPanel(cfg) → HTML; UI.wireInfoPanel(root, cfg) gắn sự kiện (gập / mở, nhớ nhóm mở, sao chép, Sửa, Bổ sung).
  // cfg = { key: 'customer' (nhớ nhóm mở theo loại màn), title, canEdit, onEdit(),
  //         core: [{ icon, html }]                     – dòng cốt lõi luôn hiện, html rỗng → ẩn,
  //         groups: [{ key, title, summary, rows: [[nhãn, giá trị html]], html, locked, open }] – nhóm gập; dòng giá trị rỗng → ẩn; nhóm rỗng → "Chưa có thông tin · Bổ sung" }
  const infoOpenKey = key => 'dc-info-open:' + key;
  const infoOpenGet = (key, def) => { try { const v = localStorage.getItem(infoOpenKey(key)); return v ? JSON.parse(v) : def; } catch (e) { return def; } };
  const infoOpenSet = (key, list) => { try { localStorage.setItem(infoOpenKey(key), JSON.stringify(list)); } catch (e) { /* trình duyệt chặn lưu – bỏ qua */ } };
  const filled = v => v !== null && v !== undefined && String(v).replace(/<[^>]*>/g, '').trim() !== '';
  // Điện thoại / email bấm được; sao chép.
  UI.tel = (phone, note) => (filled(phone) ? `<a href="tel:${esc(String(phone).replace(/[^\d+]/g, ''))}">${esc(phone)}</a>${note ? ` <span class="ip-muted">(${esc(note)})</span>` : ''}` : '');
  UI.mail = email => (filled(email) ? `<a href="mailto:${esc(email)}">${esc(email)}</a>` : '');
  UI.copyBtn = text => (filled(text) ? `<button type="button" class="ip-copy" data-copy="${esc(text)}" title="Sao chép" aria-label="Sao chép ${esc(text)}">${I('copy')}</button>` : '');
  UI.infoPanel = cfg => {
    const open = infoOpenGet(cfg.key, (cfg.groups || []).filter(g => g.open).map(g => g.key));
    const core = (cfg.core || []).filter(c => filled(c.html));
    const group = g => {
      const rows = (g.rows || []).filter(r => filled(r[1]));
      const body = rows.map(([l, v]) => `<div class="ip-r"><span>${esc(l)}</span><span>${v}</span></div>`).join('') + (filled(g.html) ? `<div class="ip-text">${g.html}</div>` : '');
      if (!body) {
        return `<div class="ip-sec ip-empty"><div class="ip-sh" aria-disabled="true"><span>${esc(g.title)}<small>Chưa có thông tin${cfg.canEdit ? ' · <a href="javascript:void 0" data-ip-edit>Bổ sung</a>' : ''}</small></span></div></div>`;
      }
      const isOpen = open.includes(g.key);
      return `<div class="ip-sec ${isOpen ? 'open' : ''}" data-ipk="${esc(g.key)}"><button type="button" class="ip-sh" aria-expanded="${isOpen}" aria-controls="ip-${esc(cfg.key)}-${esc(g.key)}">
        <span>${g.locked ? `<span class="ip-lock" title="Chỉ người có quyền xem">${I('lock')}</span>` : ''}${esc(g.title)}${filled(g.summary) ? `<small>${esc(g.summary)}</small>` : ''}</span>${I('chevron', 'ip-ch')}</button>
        <div class="ip-sb" id="ip-${esc(cfg.key)}-${esc(g.key)}">${body}</div></div>`;
    };
    return `<div class="card panel ip" data-ip="${esc(cfg.key)}"><div class="ip-h"><h3>${esc(cfg.title)}</h3>${cfg.canEdit ? `<button class="btn xs" data-ip-edit>${I('edit')} Sửa</button>` : ''}</div>
      ${core.length ? `<div class="ip-core">${core.map(c => `<div class="ip-row">${I(c.icon || 'clipboard')}<span>${c.html}</span></div>`).join('')}</div>` : ''}
      ${(cfg.groups || []).map(group).join('')}</div>`;
  };
  UI.wireInfoPanel = (root, cfg) => {
    const panel = root.querySelector(`[data-ip="${cfg.key}"]`); if (!panel) return;
    panel.querySelectorAll('.ip-sec[data-ipk] > .ip-sh').forEach(btn => btn.onclick = () => {
      const sec = btn.parentElement, now = !sec.classList.contains('open');
      sec.classList.toggle('open', now); btn.setAttribute('aria-expanded', String(now));
      infoOpenSet(cfg.key, [...panel.querySelectorAll('.ip-sec.open[data-ipk]')].map(s => s.dataset.ipk));
    });
    panel.querySelectorAll('[data-ip-edit]').forEach(b => b.onclick = e => { e.preventDefault(); cfg.onEdit && cfg.onEdit(); });
    panel.querySelectorAll('[data-copy]').forEach(b => b.onclick = e => {
      e.stopPropagation();
      const done = () => { b.classList.add('done'); b.innerHTML = I('check'); UI.toast('Đã sao chép ' + esc(b.dataset.copy), 'ok'); };
      try { navigator.clipboard.writeText(b.dataset.copy).then(done, () => UI.toast('Trình duyệt không cho sao chép', 'warn')); } catch (x) { UI.toast('Trình duyệt không cho sao chép', 'warn'); }
    });
  };
  // ---------- FE-E.2 (D-65): mã QR do máy chủ vẽ (Common/GetQrBatch – QRCoder) ----------
  // UI.qrSlot(text) → ô chờ; UI.fillQr(root) gom mọi ô chưa vẽ trong root, gọi 1 lần API rồi chèn SVG. Chế độ DEMO: hiện link chữ.
  UI.qrSlot = (text, size) => `<div class="qr-box" data-qr="${esc(text)}" style="width:${size || 160}px;height:${size || 160}px"><span class="muted small">QR…</span></div>`;
  UI.fillQr = root => {
    const slots = [...(root || document).querySelectorAll('[data-qr]:not([data-qr-done])')];
    if (!slots.length) return Promise.resolve();
    slots.forEach(s => s.dataset.qrDone = '1');
    if (!Store.isLive) { slots.forEach(s => { s.innerHTML = `<span class="small mono" style="word-break:break-all">${esc(s.dataset.qr)}</span>`; }); return Promise.resolve(); }
    const texts = [...new Set(slots.map(s => s.dataset.qr))];
    return Store.act('Common/GetQrBatch', { json: { listText: texts }, quiet: true }).then(r => {
      const list = (r.ok && r.res && (r.res.listData || r.res.ListData)) || [];
      const svgOf = {}; list.forEach(x => { if (x.svg) svgOf[x.text] = x.svg; });
      slots.forEach(s => { s.innerHTML = svgOf[s.dataset.qr] || '<span class="muted small">Không vẽ được mã QR</span>'; });
    });
  };
  // ---------- Truy vết DB: Module → Function → Screen → Table → Column ----------
  UI.traceHtml = (t, screenId) => {
    const T = Store.schema.tables[t]; if (!T) return '<div class="notice gap">Không có bảng vật lý tương ứng (GAP).</div>';
    const fns = Store.cat.funcs.filter(f => f.table === t || (f.rel || []).includes(t));
    const f = Store.cat.funcs.find(x => x.id === screenId) || fns.find(x => x.table === t) || fns[0];
    const out = Store.schema.rels.filter(r => r.src === t), inn = Store.relIn[t] || [], un = Store.schema.unres.filter(u => u.src === t);
    return `<div class="trace"><div class="chain">${f ? `<span>${f.ph}</span><i>→</i><span>${esc(f.grp)}</span><i>→</i><span>${esc(f.fn)}</span><i>→</i><span>#/${f.id}</span><i>→</i>` : ''}<span class="mono">dbo.${t}</span><i>→</i><span>${T.cols.length} cột</span></div>
      <div class="kv mb"><div><label>Nhóm phân loại</label><span>${esc(T.grp)}</span></div><div><label>Vai trò dữ liệu</label><span>${esc(T.role)}</span></div><div style="grid-column:1/-1"><label>Ý nghĩa bảng</label><span>${esc(T.desc)}</span><small class="muted">Nguồn: ${esc(T.dsrc)}</small></div><div><label>Primary Key</label><span class="mono">${T.pk}</span></div><div><label>UNIQUE</label><span class="mono">${esc(T.uniq || '–')}</span></div></div>
      <h3>Cột (${T.cols.length})</h3><div class="table-wrap" style="max-height:340px"><table><thead><tr><th>#</th><th>Cột</th><th>Kiểu</th><th>NULL</th><th>DEFAULT</th><th>Cách dùng</th></tr></thead><tbody>${T.cols.map((c, i) => `<tr style="${c[4] === 'Deprecated' ? 'opacity:.5' : ''}"><td>${i + 1}</td><td class="mono">${c[0]}${T.pk === c[0] ? ' <span class="tag green">PK</span>' : ''}</td><td class="mono">${c[1]}</td><td>${c[2] ? 'NULL' : '<b>NOT NULL</b>'}</td><td class="mono">${esc(c[3] || '')}</td><td>${esc(c[4])}${c[5] ? `<div class="muted small">${esc(c[5])}</div>` : ''}</td></tr>`).join('')}</tbody></table></div>
      <h3 class="mt">Quan hệ logic đi ra (${out.length}) <span class="muted small">– không phải FK vật lý</span></h3>${out.length ? `<table><tbody>${out.map(r => `<tr><td class="mono">${r.col}</td><td>→ <a href="#/dbx-explorer?t=${r.dst}" class="mono">${r.dst}</a>.${r.dcol}</td><td>${UI.tag(r.level, r.level.startsWith('PO') ? 'green' : 'orange')}</td></tr>`).join('')}</tbody></table>` : '<div class="muted small">Không có</div>'}
      <h3 class="mt">Được tham chiếu bởi (${inn.length})</h3>${inn.length ? `<div class="row-flex">${inn.map(r => `<a class="tag" href="#/dbx-explorer?t=${r.src}">${r.src}.${r.col}</a>`).join('')}</div>` : '<div class="muted small">Không có</div>'}
      ${un.length ? `<h3 class="mt">Tham chiếu chưa xác định (${un.length})</h3><table><tbody>${un.map(u => `<tr><td class="mono">${u.col}</td><td>${esc(u.reason)}</td><td class="muted">${esc(u.proposal || '')}</td></tr>`).join('')}</tbody></table>` : ''}
      <h3 class="mt">Màn hình sử dụng bảng</h3><div class="row-flex">${fns.map(x => `<a class="tag ${x.table === t ? 'green' : ''}" href="#/${x.id}">${x.ph} · ${esc(x.name)}</a>`).join('') || '<span class="muted small">Chỉ hiển thị trong Database Explorer</span>'}</div></div>`;
  };
  UI.trace = (t, screenId) => UI.modal({ title: 'Truy vết Database – dbo.' + t, sub: 'Module → Function → Screen → Table → Column', size: 'lg', body: UI.traceHtml(t, screenId) });
  // ---------- Drawer chi tiết bản ghi ----------
  UI.history = (t, id, pane) => {
    // Chế độ API: Common/GetHistory gộp AuditChange + quyết định duyệt + lịch sử phản ánh + tệp đính kèm (đã che dữ liệu nhạy cảm).
    // Vẽ ngay bản cục bộ, có kết quả server thì thay; bảng backend không hỗ trợ thì giữ bản cục bộ.
    // Chỉ gọi cho danh sách backend có đăng ký (Common/GetResources) – bảng khác trả 400 "không hỗ trợ chức năng này".
    if (pane && Store.isLive) (window.APP && APP.resources ? APP.resources() : Promise.resolve(null)).then(set => (set && set.size && !set.has(Store.controllerOf(t).toLowerCase())) ? { ok: false } : Store.query('Common/GetHistory', { resource: Store.controllerOf(t), id })).then(x => {
      if (!x.ok || !pane.isConnected) return;
      pane.innerHTML = x.list.length ? `<div class="timeline">${x.list.map(h => `<div class="tl ${/DELETE|REJECT/i.test(h.action || '') ? 'red' : /INSERT|CREATE/i.test(h.action || '') ? '' : 'orange'}"><b>${esc(h.actionName || h.action || '')}${h.referenceNo ? ' · ' + esc(h.referenceNo) : ''}</b><small>${esc(U.dt(String(h.at || '').replace(/\.\d+$/, '')))} · ${esc(h.byName || '')}${h.comment ? ' · ' + esc(h.comment) : ''} · ${esc(h.source || '')}</small></div>`).join('')}</div>` : '<div class="empty">Chưa có lịch sử</div>';
    });
    const a = Store.rows('AuditChange').filter(x => x.IdChange === id && (x.EntityName === t));
    const extra = [];
    if (t === 'CustomerComplaint') Store.by('ComplaintHistory', 'ComplaintId', id).forEach(h => extra.push({ at: h.EventAt, b: (h.OldStatus ? h.OldStatus + ' → ' : '') + (h.NewStatus || h.EventType), s: h.Comment + ' · dbo.ComplaintHistory' }));
    const appr = Store.by('ApprovalRequest', 'BusinessId', id);
    appr.forEach(ar => { extra.push({ at: ar.RequestedAt, b: 'Gửi phê duyệt ' + ar.RequestNo, s: (Store.isLive ? '' : 'dbo.ApprovalRequest · ') + (Store.isLive ? UI.statusVi('ApprovalRequest', 'RequestStatus', ar.RequestStatus) || ar.RequestStatus : ar.RequestStatus) }); Store.by('ApprovalDecision', 'ApprovalRequestId', ar.Id).forEach(dc => extra.push({ at: dc.DecidedAt, b: dc.DecisionCode + ' – ' + (dc.Comment || ''), s: (Store.isLive ? '' : 'dbo.ApprovalDecision · ') + Store.label('User', dc.DecidedBy) })); });
    const row = Store.get(t, id);
    const items = a.map(x => { let s = ''; try { s = JSON.parse(x.Changes).summary; } catch (e) { s = x.Changes; } return { at: x.CreatedDate, b: x.Action, s: s + (Store.isLive ? '' : ' · dbo.AuditChange'), c: x.Action === 'SOFT_DELETE' ? 'red' : x.Action === 'INSERT' ? '' : 'orange' }; }).concat(extra);
    if (row && row.CreatedDate) items.push({ at: row.CreatedDate, b: 'Tạo bản ghi', s: 'CreatedDate / CreatedBy', c: 'blue' });
    items.sort((x, y) => (y.at || '').localeCompare(x.at || ''));
    return items.length ? `<div class="timeline">${items.map(x => `<div class="tl ${x.c || ''}"><b>${esc(x.b)}</b><small>${esc(U.dt(x.at))} · ${esc(x.s)}</small></div>`).join('')}</div>` : '<div class="empty">Chưa có lịch sử</div>';
  };
  UI.kvHtml = (t, row, only) => `<div class="kv">${(only ? only.map(c => Store.colmeta[t][c]).filter(Boolean) : Object.values(Store.colmeta[t])).filter(m => !Store.isDeprecated(t, m.name) && !UI.hidden(t, m.name) && m.usage !== 'Ẩn (bảo mật)' && !(Store.isLive && (m.name === 'Id' || (/Id$/.test(m.name) && !Store.target(t, m.name)))) /* FIX-E2E-1.6 (#75): không hiện mã GUID trần */ && !(Store.isLive && !Store.target(t, m.name) && typeof row[m.name] === 'string' && GUID_RE.test(row[m.name])) /* FIX-E2E-1.6: giá trị GUID không phải tham chiếu (vd Bản ghi của nhật ký) */ && (only || !['ModifiedBy', 'DeletedBy', 'DeleteddBy', 'DeletedDate'].concat(Store.isLive ? ['IsDeleted'] : []).includes(m.name))).map(m => `<div ${/max\)$/.test(m.type) && /Note|Description|Instructions|Json|Changes/.test(m.name) ? 'style="grid-column:1/-1"' : ''}><label>${esc(U.colLabel(m.name))}<code>${m.name}</code></label><span>${Store.isLive && row[m.name] && (/Json$|^Changes$|^Payload/.test(m.name) || /^\s*[{[]"/.test(String(row[m.name]))) ? `<details data-raw><summary class="small muted">Dữ liệu kỹ thuật</summary><pre class="small" style="white-space:pre-wrap;word-break:break-all">${esc(String(row[m.name]))}</pre></details>` : UI.val(t, m.name, row[m.name], row)}</span></div>`).join('')}</div>`; // FIX-E2E-1.6 (#75): JSON thu gọn trong "Dữ liệu kỹ thuật"
  UI.children = (t, id) => {
    const inn = (Store.relIn[t] || []).filter(r => Store.data[r.src] && Store.data[r.src].some(x => x[r.col] === id));
    if (!inn.length) return '<div class="empty">Không có bản ghi liên quan</div>';
    return inn.map(r => { const rows = Store.by(r.src, r.col, id); return `<div class="mb"><div class="spread"><h3 style="margin:0">${r.src} <span class="muted small">qua ${r.col} · ${rows.length} dòng</span></h3></div>${rows.slice(0, 8).map(x => `<div class="spread" style="padding:6px 0;border-bottom:1px solid #F0F2ED"><a href="javascript:void 0" data-open="${r.src}" data-id="${x.Id}">${esc(Store.label(r.src, x))}</a>${Store.statusCol(r.src) ? UI.badge(x[Store.statusCol(r.src)], r.src, Store.statusCol(r.src)) : ''}</div>`).join('')}${rows.length > 8 ? `<div class="muted small">… và ${rows.length - 8} dòng khác</div>` : ''}</div>`; }).join('');
  };
  // Sổ chỉ ghi thêm (CLAUDE.md 3.3): dữ liệu thật không Sửa / Xóa – muốn sửa thì ghi bút toán đảo / điều chỉnh.
  UI.APPEND_ONLY = new Set(['InventoryTransaction', 'PackagingLedger', 'TemperatureLog', 'AuditChange', 'IntegrationLog', 'ApprovalDecision', 'AttendanceEvent', 'DeliveryEvent', 'ComplaintHistory',
    // Đối soát: máy chủ chặn thêm / sửa / xóa thẳng – chỉ ghi qua Ghi suất phục vụ / Ghi lại / Chốt (OrderReconciliation/Reconcile / Close).
    'OrderReconciliation']);
  // MENU-4 nhóm C (D-75 e): dữ liệu sinh từ thao tác nghiệp vụ – chỉ xem, không Thêm / Sửa tay: Sản lượng (ghi khi kết thúc mẻ nấu),
  // Xếp hàng lên xe (DeliveryRoute/Load), Xác nhận đã giao (màn Theo dõi chuyến / bot), Liên kết tài khoản chat (mã liên kết D-62 + nút Liên kết / Gỡ ở modules/ghep.js).
  UI.VIEW_ONLY = new Set(['ProductionOrder', 'ProductionOutput', 'DeliveryLoading', 'ProofOfDeliverie', 'UserExternalIdentity',
    'AuditChange', 'IntegrationLog']); // GOLIVE-1.2 (IT-3.19-2): sổ do hệ thống tự ghi – không có nút Tạo mới
  UI.viewOnly = t => Store.isLive && UI.VIEW_ONLY.has(t);
  UI.readOnly = t => Store.isLive && (UI.APPEND_ONLY.has(t) || UI.VIEW_ONLY.has(t));
  UI.detail = (t, id, opt = {}) => {
    const row = Store.get(t, id); if (!row) { UI.toast('Không tìm thấy bản ghi', 'err'); return; }
    const sc = Store.statusCol(t);
    const perm = opt.screen ? Store.perm(opt.screen) : { edit: true };
    // UI.liveTabs / UI.related (modules/be3.js): tab theo API BE-3 ở chế độ dữ liệu thật; không có thì dùng cách cũ.
    const tabs = [{ label: 'Thông tin', html: (opt.top || '') + UI.kvHtml(t, row) }].concat(opt.tabs || []).concat(UI.liveTabs ? UI.liveTabs(t, id) : []).concat([
      { label: 'Liên quan', html: p => (UI.related ? UI.related(t, id, p) : UI.children(t, id)) },
      { label: 'Lịch sử xử lý', html: p => UI.history(t, id, p) },
      { label: 'Truy vết DB', html: () => UI.traceHtml(t, opt.screen) }]).filter(x => !(Store.isLive && x.label === 'Truy vết DB'));
    UI.drawer({
      // FIX-E2E-1.6: bản ghi không có tên / số (vd nhật ký) → tiêu đề theo tên bảng + ngày tạo, không in "#mã".
      title: esc(Store.isLive && /^#[0-9a-f]{8}$/i.test(Store.label(t, row)) ? (UI.tableVi ? UI.tableVi(t) : t) + (row.CreatedDate ? ' · ' + U.dt(row.CreatedDate) : '') : Store.label(t, row)), sub: Store.isLive ? esc((opt.screen && window.APP && APP.FN[opt.screen] && APP.FN[opt.screen].name) || '') : 'dbo.' + t + (opt.screen ? ' · #/' + opt.screen : ''), badge: sc ? UI.badge(row[sc], t, sc) : '', tabs,
      foot: (opt.foot ? opt.foot(row) : '') + (UI.liveFoot ? UI.liveFoot(t, row, perm) : '') + (opt.noEdit || UI.readOnly(t) ? '' : `<button class="btn" data-act="edit" ${perm.edit === false ? 'disabled title="Tài khoản không có quyền Sửa"' : ''}>${I('edit')} Chỉnh sửa</button>`) + '<button class="btn primary" data-close>Đóng</button>',
      onMount: (d, close) => { d.addEventListener('click', e => { const b = e.target.closest('[data-act]'); if (!b) return; if (b.dataset.act === 'edit') { close(); UI.form(t, row, { onSave: () => { opt.onChange && opt.onChange(); APP.refresh(); } }); } else if (UI.liveAct && UI.liveAct(b.dataset.act, row, close, t)) { /* action nghiệp vụ ghép thêm (modules/ghep.js) */ } else if (opt.onAct) opt.onAct(b.dataset.act, row, close, b); }); }
    });
  };
  // mở chi tiết khi click link tham chiếu
  document.addEventListener('click', e => { const a = e.target.closest('[data-open]'); if (a) { e.preventDefault(); if (window.APP && APP.openDetail) APP.openDetail(a.dataset.open, a.dataset.id, APP.FN[APP.current]); else UI.detail(a.dataset.open, a.dataset.id); } });
  // ---------- Biểu đồ – Chart.js (CHART-1, D-94; D-86 a) ----------
  // Một hàm chung UI.chart(spec) trả khung HTML (figure + canvas); Chart.js vẽ khi khung đã gắn vào trang (MutationObserver),
  // hủy biểu đồ khi khung rời trang / vẽ lại (không rò bộ nhớ). Giữ chữ ký cũ UI.bars / UI.lines / UI.donut (+ UI.combo, UI.hbars, UI.spark).
  // spec: { type: 'bar' | 'line' | 'combo' | 'hbar' | 'donut' | 'spark', labels, series: [{ name, values, role?, color?, type?, dashed?, fill? }], stacked?,
  //         h, title, unit, min, max, pct, band: { min, max, label }, target: { v, label } | [..], badFn, total, totalLabel, dates }
  // role (màu theo nghĩa – D-94 c): plan / order (xanh nhạt) · deliver (xanh dương) · actual / receive (cam) · over (đỏ) · target (xám nét đứt) · ok (xanh lá).
  UI.CHART_COLORS = { plan: '#8DBBE8', order: '#8DBBE8', deliver: '#2F6FC4', actual: '#E8892B', receive: '#E8892B', served: '#5E9B3A', ok: '#5E9B3A', over: '#D64545', warn: '#E8892B', target: '#7D8590', neutral: '#9AA39B' };
  UI.CHART_SEQ = ['#2F6FC4', '#E8892B', '#5E9B3A', '#8E5CC4', '#C9A227', '#2BA3A3', '#C4577A', '#7D8590', '#8DBBE8', '#B5651D'];
  const CH = { seq: 0, cfg: new Map(), live: new Map() };
  const NF = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
  const NF1 = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 1 });
  UI.chartNum = v => (v === null || v === undefined || isNaN(v) ? '–' : NF.format(v));
  // Trục số rút gọn tiếng Việt (D-88): 15 N · 1,2 tr · 3 tỷ.
  UI.chartShort = v => { const a = Math.abs(v); return a >= 1e9 ? NF1.format(v / 1e9) + ' tỷ' : a >= 1e6 ? NF1.format(v / 1e6) + ' tr' : a >= 1e4 ? NF1.format(v / 1e3) + ' N' : NF1.format(v); };
  // NET-FIX-2: màu dạng var(--net-…,#cũ) (theo lớp net ở <html>) → mã màu thật cho canvas (Chart.js không đọc biến CSS); tắt net = #cũ
  UI.cssColor = c => { const m = typeof c === 'string' && c.match(/^var\((--[a-z0-9-]+)\s*,\s*([^)]+)\)$/i); if (!m) return c; try { return getComputedStyle(document.body).getPropertyValue(m[1]).trim() || m[2].trim(); } catch (e) { return m[2].trim(); } };
  const colorOf = (s, i) => UI.cssColor(s.color) || (s.role && UI.CHART_COLORS[s.role]) || UI.CHART_SEQ[i % UI.CHART_SEQ.length];
  const hasValues = sp => sp.type === 'donut' ? (sp.series || []).some(p => +p.v > 0) : (sp.labels || []).length > 0 && (sp.series || []).some(s => (s.values || []).some(v => v !== null && v !== undefined && !isNaN(v)));
  UI.chart = sp => {
    const id = 'dcc' + (++CH.seq), h = sp.h || (sp.type === 'spark' ? 46 : sp.type === 'donut' ? 200 : 240);
    CH.cfg.set(id, sp); if (CH.cfg.size > 400) CH.cfg.delete(CH.cfg.keys().next().value);
    const title = sp.title || 'Biểu đồ';
    if (!hasValues(sp)) return `<figure class="dc-chart empty" style="height:${h}px" aria-label="${esc(title)}"><div class="dc-chart-empty">Chưa có dữ liệu</div></figure>`;
    const tbl = sp.type === 'spark' || sp.noTable ? '' : `<figcaption class="dc-chart-foot"><button type="button" class="dc-chart-tbl" data-dcc-tbl="${id}" aria-expanded="false">Xem bảng số</button></figcaption>`;
    return `<figure class="dc-chart ${sp.type === 'spark' ? 'spark' : ''}" data-dcc="${id}"><div class="dc-chart-box" style="height:${h}px"><canvas role="img" aria-label="${esc(title)}"></canvas></div>${tbl}</figure>`;
  };
  // Bảng số liệu của biểu đồ (thay cho người không xem được màu – D-94 d).
  const dataTable = sp => {
    if (sp.type === 'donut') { const tot = sp.series.reduce((a, p) => a + (+p.v || 0), 0) || 1; return `<table class="table dc-chart-table"><thead><tr><th>Thành phần</th><th class="num">Giá trị</th><th class="num">%</th></tr></thead><tbody>${sp.series.map(p => `<tr><td>${esc(p.l)}</td><td class="num">${UI.chartNum(p.v)}</td><td class="num">${NF1.format(100 * (+p.v || 0) / tot)}%</td></tr>`).join('')}</tbody></table>`; }
    const ser = sp.series.filter(s => !s.noTable);
    return `<table class="table dc-chart-table"><thead><tr><th>${esc(sp.labelHead || (sp.type === 'hbar' ? 'Tên' : 'Ngày'))}</th>${ser.map(s => `<th class="num">${esc(s.name)}</th>`).join('')}</tr></thead><tbody>${sp.labels.map((l, i) => `<tr><td>${esc(sp.fullLabels ? sp.fullLabels[i] : l)}</td>${ser.map(s => `<td class="num">${UI.chartNum(s.values[i])}</td>`).join('')}</tr>`).join('')}</tbody></table>`;
  };
  document.addEventListener('click', e => {
    const b = e.target.closest('[data-dcc-tbl]'); if (!b) return;
    const fig = b.closest('figure.dc-chart'), sp = CH.cfg.get(b.dataset.dccTbl); if (!fig || !sp) return;
    const open = fig.querySelector('.dc-chart-tablewrap');
    if (open) { open.remove(); b.textContent = 'Xem bảng số'; b.setAttribute('aria-expanded', 'false'); return; }
    fig.insertAdjacentHTML('beforeend', `<div class="dc-chart-tablewrap">${dataTable(sp)}</div>`); b.textContent = 'Ẩn bảng số'; b.setAttribute('aria-expanded', 'true');
  });
  // Vùng ngưỡng min – max (nhiệt độ) + nhãn.
  const bandPlugin = { id: 'dcBand', beforeDatasetsDraw(c, a, o) { const b = o && o.band; if (!b) return; const y = c.scales.y, x = c.chartArea; if (!y) return; const t = y.getPixelForValue(b.max), bt = y.getPixelForValue(b.min); c.ctx.save(); c.ctx.fillStyle = 'rgba(94,155,58,.10)'; c.ctx.fillRect(x.left, Math.min(t, bt), x.right - x.left, Math.abs(bt - t)); c.ctx.strokeStyle = 'rgba(94,155,58,.45)'; c.ctx.setLineDash([4, 4]); [t, bt].forEach(p => { c.ctx.beginPath(); c.ctx.moveTo(x.left, p); c.ctx.lineTo(x.right, p); c.ctx.stroke(); }); if (b.label) { c.ctx.setLineDash([]); c.ctx.fillStyle = 'rgba(70,110,45,.9)'; c.ctx.font = '11px ' + (c.options.font && c.options.font.family || 'sans-serif'); c.ctx.fillText(b.label, x.left + 6, Math.min(t, bt) + 13); } c.ctx.restore(); } };
  // DSX-1.3 (D-176 d): chữ trên đầu cột / cuối thanh (topText), chấm dưới cột (marks), chữ giữa 2 thanh ngang (gaps) – dùng chung, chỉ vẽ khi spec có.
  const markPlugin = { id: 'dcMarks', afterDatasetsDraw(c, a, o) {
    const sp = o && o.key && CH.cfg.get(o.key); if (!sp || (!sp.topText && !sp.marks && !sp.gaps && !sp.barText)) return;
    // KHT-FIX-3: số trên đầu MỌI cột của mọi chuỗi (cột cạnh nhau) – barText(giá trị, khung hẹp).
    if (sp.barText) { const nr = c.width < 420, f = (c.options.font && c.options.font.family) || 'sans-serif'; c.ctx.save(); c.ctx.font = `${nr ? 9.5 : 11}px ` + f; c.ctx.fillStyle = '#55606C'; c.ctx.textAlign = 'center'; c.ctx.textBaseline = 'bottom'; c.data.datasets.forEach((ds, k) => { if (!c.isDatasetVisible(k)) return; c.getDatasetMeta(k).data.forEach((el, i) => { const t = sp.barText(ds.data[i], nr); if (t) c.ctx.fillText(t, el.x, el.y - 3); }); }); c.ctx.restore(); if (!sp.topText && !sp.marks && !sp.gaps) return; }
    const ctx = c.ctx, x = c.chartArea, horiz = c.options.indexAxis === 'y', meta = c.getDatasetMeta(sp.stacked ? c.data.datasets.length - 1 : 0), fam = (c.options.font && c.options.font.family) || 'sans-serif';
    ctx.save(); ctx.font = '600 10.5px ' + fam;
    (meta.data || []).forEach((el, i) => {
      const t = sp.topText && sp.topText(i);
      if (t && t.t) { ctx.fillStyle = UI.cssColor(t.c) || '#29352D'; if (horiz) { ctx.textAlign = 'left'; ctx.textBaseline = 'middle'; const w = ctx.measureText(t.t).width; const px = el.x + 6 + w > x.right ? el.x - 6 - w : el.x + 6; ctx.fillStyle = px < el.x ? '#fff' : (UI.cssColor(t.c) || '#29352D'); ctx.fillText(t.t, px, el.y); } else { ctx.textAlign = 'center'; ctx.textBaseline = 'bottom'; ctx.fillText(t.t, el.x, Math.max(x.top + 10, el.y - 4)); } }
      if (sp.marks && sp.marks(i) && !horiz) { ctx.fillStyle = sp.markColor || '#F0B567'; ctx.beginPath(); ctx.arc(el.x, x.bottom - 5, 3.5, 0, Math.PI * 2); ctx.fill(); }
    });
    if (sp.gaps && horiz) { const ys = (meta.data || []).map(el => el.y); ctx.font = '11px ' + fam; ctx.textAlign = 'left'; ctx.textBaseline = 'middle';
      sp.gaps.forEach((g, i) => { if (!g || !g.t || i < 1 || ys[i] === undefined) return; ctx.fillStyle = g.c || '#7D8590'; ctx.fillText(g.t, x.left + 6, (ys[i - 1] + ys[i]) / 2); }); }
    ctx.restore(); } };
  // Tổng ở tâm vành khuyên.
  const centerPlugin = { id: 'dcCenter', afterDraw(c, a, o) { if (!o || o.text === undefined) return; const m = c.getDatasetMeta(0); if (!m || !m.data[0]) return; const { x, y } = m.data[0]; c.ctx.save(); c.ctx.textAlign = 'center'; c.ctx.fillStyle = o.color || '#29352D'; c.ctx.font = '700 18px ' + (o.family || 'sans-serif'); c.ctx.fillText(o.text, x, y + 2); if (o.sub) { c.ctx.font = '11px ' + (o.family || 'sans-serif'); c.ctx.fillStyle = '#7D8590'; c.ctx.fillText(o.sub, x, y + 18); } c.ctx.restore(); } };
  function buildConfig(sp, fig) {
    const cs = getComputedStyle(fig), family = cs.fontFamily || 'sans-serif', ink = cs.color || '#29352D';
    // NET-1.5 (D-219 f): chữ trục / chú giải đạt 4,5:1 khi bật net (--net-chart-muted chỉ khai dưới html.net); màu dữ liệu giữ nguyên
    const muted = cs.getPropertyValue('--net-chart-muted').trim() || 'rgba(125,133,144,.9)', grid = 'rgba(125,133,144,.15)';
    const unit = sp.unit ? ' ' + sp.unit : '';
    const tip = { mode: sp.type === 'donut' ? 'point' : 'index', intersect: sp.type === 'donut', itemSort: (x, y) => x.datasetIndex - y.datasetIndex, callbacks: { label: c => { const v = sp.type === 'donut' ? c.parsed : (sp.type === 'hbar' ? c.parsed.x : c.parsed.y); if (sp.type === 'donut') { const tot = c.dataset.data.reduce((a, b) => a + (+b || 0), 0) || 1; return ` ${c.label}: ${UI.chartNum(v)}${unit} (${NF1.format(100 * v / tot)}%)`; } return ` ${c.dataset.label}: ${UI.chartNum(v)}${sp.pct ? ' %' : unit}`; }, title: items => items.length ? (sp.fullLabels ? sp.fullLabels[items[0].dataIndex] : items[0].label) : '' } };
    if (sp.tipExtra) tip.callbacks.afterBody = items => items.length ? sp.tipExtra(items[0].dataIndex) || '' : '';
    const legend = { display: sp.type !== 'spark' && (sp.legend !== false) && (sp.type === 'donut' || (sp.series || []).length > 1 || !!sp.target), position: sp.type === 'donut' ? 'right' : 'top', align: 'end', labels: { usePointStyle: true, pointStyle: 'circle', boxWidth: 8, boxHeight: 8, color: ink, font: { family, size: 12 }, sort: (a, b) => a.datasetIndex - b.datasetIndex } };
    if (sp.type === 'donut') {
      const tot = sp.series.reduce((a, p) => a + (+p.v || 0), 0) || 1;
      legend.labels.generateLabels = c => sp.series.map((p, i) => ({ text: `${p.l} · ${NF1.format(100 * (+p.v || 0) / tot)}%`, fillStyle: p.c || UI.CHART_SEQ[i % UI.CHART_SEQ.length], strokeStyle: 'transparent', pointStyle: 'circle', hidden: !c.getDataVisibility(i), index: i, fontColor: ink }));
      return { type: 'doughnut', data: { labels: sp.series.map(p => p.l), datasets: [{ data: sp.series.map(p => +p.v || 0), backgroundColor: sp.series.map((p, i) => p.c || UI.CHART_SEQ[i % UI.CHART_SEQ.length]), borderWidth: 2, borderColor: '#fff' }] },
        options: { responsive: true, maintainAspectRatio: false, cutout: '64%', animation: { duration: 300 }, font: { family }, plugins: { legend, tooltip: tip, dcCenter: { text: sp.total !== undefined ? sp.total : UI.chartShort(tot), sub: sp.totalLabel || 'tổng', family, color: ink } } }, plugins: [centerPlugin] };
    }
    const horiz = sp.type === 'hbar', spark = sp.type === 'spark';
    const base = sp.type === 'combo' ? null : (sp.type === 'bar' || horiz ? 'bar' : 'line');
    const n = sp.labels.length;
    const datasets = sp.series.map((s, i) => {
      const t = s.type || base || 'line', c = colorOf(s, i), bad = sp.badFn || (sp.band ? v => v < sp.band.min || v > sp.band.max : null);
      const d = { type: t, label: s.name, data: s.values.map(v => (v === undefined ? null : v)), backgroundColor: t === 'bar' ? c : (s.fill || s.fillTo !== undefined ? c + '2E' : c), borderColor: c, order: t === 'line' ? 1 : 2 };
      if (s.colors) { d.backgroundColor = s.colors; d.borderColor = s.colors; } // DSX-1.3: màu riêng từng thanh (vd chuỗi 5 khâu, lý do lỗi)
      if (s.axis === 'right' && !horiz && !spark) d.yAxisID = 'y2'; // RPT-2 (D-148 e): chuỗi đọc theo trục phải
      if (t === 'bar') Object.assign(d, { borderRadius: 4, maxBarThickness: horiz ? 18 : 26, categoryPercentage: .7, barPercentage: .9 });
      else Object.assign(d, { borderWidth: spark ? 1.6 : 2, tension: .3, spanGaps: true, fill: s.fillTo !== undefined ? s.fillTo : (s.fill ? 'origin' : false), borderDash: s.dashed ? [6, 4] : undefined,
        pointRadius: spark ? 0 : (ctx => { const v = ctx.raw; return bad && v !== null && bad(v) ? 4 : (n <= 31 ? 2.5 : 0); }), pointHoverRadius: 4,
        pointBackgroundColor: ctx => { const v = ctx.raw; return bad && v !== null && bad(v) ? (sp.badColor || UI.CHART_COLORS.over) : c; }, pointBorderColor: ctx => { const v = ctx.raw; return bad && v !== null && bad(v) ? (sp.badColor || UI.CHART_COLORS.over) : c; } });
      return d;
    });
    (Array.isArray(sp.target) ? sp.target : sp.target ? [sp.target] : []).forEach(tg => datasets.push({ type: 'line', label: tg.label || 'Mục tiêu', data: sp.labels.map(() => tg.v), borderColor: tg.color || UI.CHART_COLORS.target, backgroundColor: tg.color || UI.CHART_COLORS.target, borderDash: [6, 4], borderWidth: 1.5, pointRadius: 0, pointHoverRadius: 0, order: 0 }));
    const valAxis = { beginAtZero: sp.min === undefined && !sp.band, min: sp.min, max: sp.max, grid: { color: grid, drawTicks: false }, border: { display: false }, ticks: { color: muted, font: { family, size: 11 }, padding: 6, maxTicksLimit: 6, callback: v => sp.pct ? NF1.format(v) + '%' : UI.chartShort(v) } };
    const catAxis = { grid: { display: false }, border: { display: false }, ticks: { color: muted, font: { family, size: 11 }, autoSkip: true, maxRotation: 0, autoSkipPadding: 8, callback: function (v) { const l = this.getLabelForValue(v); return horiz && String(l).length > 22 ? String(l).slice(0, 21) + '…' : l; } } };
    if (sp.band) { const all = sp.series.flatMap(s => s.values).filter(v => v !== null && v !== undefined).concat([sp.band.min, sp.band.max]); delete valAxis.min; delete valAxis.max; valAxis.suggestedMin = sp.min !== undefined ? sp.min : Math.floor(Math.min(...all)); valAxis.suggestedMax = sp.max !== undefined ? sp.max : Math.ceil(Math.max(...all)); valAxis.grace = '8%'; valAxis.beginAtZero = false; }
    const scales = spark ? { x: { display: false }, y: { display: false, beginAtZero: false } } : horiz ? { x: valAxis, y: catAxis } : { x: catAxis, y: valAxis };
    // KHT-FIX-3: bare – bỏ trục số, vùng vẽ rộng hết khung (nhãn HTML 7 cột bên dưới thẳng với cột).
    if (sp.bare && !spark) { valAxis.display = false; valAxis.grace = '12%'; catAxis.ticks.autoSkip = false; }
    // HHN-1 (D-203 c): cột chồng (tiền hao hụt theo khâu) – sp.stacked; chữ tổng trên đỉnh cột qua sp.topText.
    if (sp.stacked && !spark) { scales.x.stacked = true; scales.y.stacked = true; }
    // RPT-2 (D-148 e): series { axis: 'right' } → trục phải riêng (không kẻ lưới), cùng cách rút gọn số.
    if (!spark && !horiz && sp.series.some(s => s.axis === 'right')) scales.y2 = Object.assign({}, valAxis, { position: 'right', min: undefined, max: undefined, grid: { display: false }, ticks: Object.assign({}, valAxis.ticks) });
    return { type: base || 'bar', data: { labels: sp.labels, datasets }, options: { responsive: true, maintainAspectRatio: false, indexAxis: horiz ? 'y' : 'x', animation: { duration: 300 }, font: { family }, interaction: { mode: 'index', intersect: false, axis: horiz ? 'y' : 'x' }, layout: { padding: spark ? 2 : sp.bare ? { top: 14, left: 0, right: 0 } : { top: 4, right: 8 } }, scales, plugins: { legend, tooltip: spark ? Object.assign(tip, { displayColors: false }) : tip, dcBand: { band: sp.band }, dcMarks: { key: fig.dataset.dcc } },
      // DSX-1.3: onPick(i) – bấm cột / thanh (cả vùng của nhãn đó) → màn tự lọc; con trỏ tay khi rê
      onClick: sp.onPick ? (e, els, ch) => { const p = ch.getElementsAtEventForMode(e, 'index', { intersect: false, axis: horiz ? 'y' : 'x' }, false); if (p.length) sp.onPick(p[0].index); } : undefined,
      onHover: sp.onPick ? (e, els, ch) => { ch.canvas.style.cursor = ch.getElementsAtEventForMode(e, 'index', { intersect: false, axis: horiz ? 'y' : 'x' }, false).length ? 'pointer' : 'default'; } : undefined }, plugins: [bandPlugin, markPlugin] };
  }
  // RESP-1.3 (D-156 h): khung hẹp (< 520 px – điện thoại, cột hẹp) → chú giải xuống dưới giữa, trục bớt nhãn (≤ 4 mốc số, ≤ 6 nhãn);
  // xoay màn / đổi cỡ → Chart.js tự co theo khung (responsive), hàm dưới tính lại chú giải + nhãn rồi vẽ lại không hiệu ứng.
  const CH_ORIG = new Map();
  const chartNarrow = fig => ((fig && fig.clientWidth) || innerWidth) < 520;
  function chartOrig(id, o) { const lg = o.plugins && o.plugins.legend; CH_ORIG.set(id, { lp: lg && lg.position, la: lg && lg.align, lim: Object.fromEntries(Object.entries(o.scales || {}).map(([k, sc]) => [k, sc && sc.ticks ? sc.ticks.maxTicksLimit : undefined])) }); }
  function respChart(id, o, narrow) {
    const g = CH_ORIG.get(id); if (!g) return;
    const lg = o.plugins && o.plugins.legend; if (lg) { lg.position = narrow ? 'bottom' : g.lp; lg.align = narrow ? 'center' : g.la; }
    Object.entries(o.scales || {}).forEach(([k, sc]) => { if (!sc || !sc.ticks || sc.display === false) return; const l = g.lim[k]; sc.ticks.maxTicksLimit = narrow ? (l ? Math.min(l, 4) : 6) : l; });
  }
  let chartRz = 0;
  addEventListener('resize', () => { clearTimeout(chartRz); chartRz = setTimeout(() => CH.live.forEach((ch, id) => { const fig = ch.canvas && ch.canvas.closest('figure'); if (!fig) return; const nw = chartNarrow(fig); if (String(nw) === fig.dataset.narrow) return; fig.dataset.narrow = nw; try { respChart(id, ch.options, nw); ch.update('none'); } catch (e) { console.warn('[UI.chart] resize', e); } }), 250); });
  // Gắn / hủy: quét khung biểu đồ mới gắn vào trang và biểu đồ đã rời trang.
  function chartScan() {
    CH.live.forEach((ch, id) => { if (!ch.canvas || !ch.canvas.isConnected) { ch.destroy(); CH.live.delete(id); CH.cfg.delete(id); CH_ORIG.delete(id); } });
    if (!window.Chart) return;
    document.querySelectorAll('figure.dc-chart[data-dcc]:not([data-on])').forEach(fig => {
      const id = fig.dataset.dcc, sp = CH.cfg.get(id), cv = fig.querySelector('canvas'); fig.setAttribute('data-on', '1');
      if (!sp || !cv) return;
      try { const cfg = buildConfig(sp, fig); chartOrig(id, cfg.options); const nw = chartNarrow(fig); fig.dataset.narrow = nw; respChart(id, cfg.options, nw); CH.live.set(id, new window.Chart(cv, cfg)); } catch (err) { console.error('[UI.chart]', err); fig.querySelector('.dc-chart-box').innerHTML = '<div class="dc-chart-empty">Không vẽ được biểu đồ</div>'; }
    });
  }
  let chartTick = 0;
  const chartQueue = () => { if (chartTick) return; chartTick = requestAnimationFrame(() => { chartTick = 0; chartScan(); }); };
  new MutationObserver(chartQueue).observe(document.documentElement, { childList: true, subtree: true });
  UI.chartScan = chartScan;
  // UI-6.10 (D-88 a, b): mọi khung .kpis tự mang data-n = số thẻ chỉ số → CSS co giãn / ẩn hàng 1 thẻ (không phải sửa từng chỗ ghép chuỗi .kpis).
  function kpiScan() { document.querySelectorAll('.kpis').forEach(k => { const n = String(k.querySelectorAll(':scope > .card.kpi, :scope > .kpi').length); if (k.dataset.n !== n) k.dataset.n = n; }); }
  let kpiTick = 0;
  new MutationObserver(() => { if (kpiTick) return; kpiTick = requestAnimationFrame(() => { kpiTick = 0; kpiScan(); }); }).observe(document.documentElement, { childList: true, subtree: true });
  UI.kpiScan = kpiScan;
  /** Hàm chung cho hàng chỉ số (luật §4.5 mục 2): cards = mảng chuỗi UI.kpi(...); cls = '' | 'compact'. < 2 thẻ → không vẽ gì. */
  UI.kpis = (cards, cls = '') => { const list = (cards || []).filter(Boolean); return list.length < 2 ? '' : `<div class="kpis ${cls}" data-n="${list.length}">${list.join('')}</div>`; };
  UI.chartCount = () => CH.live.size;
  // Chữ ký cũ (mọi chỗ gọi cũ tự đổi sang Chart.js): series [{ name, color, values }] / parts [{ l, v, c }].
  UI.bars = (labels, series, opt = {}) => UI.chart(Object.assign({ type: 'bar', labels, series }, opt));
  UI.lines = (labels, series, opt = {}) => UI.chart(Object.assign({ type: 'line', labels, series, band: opt.bands && opt.bands[0] ? { min: Math.min(...opt.bands[0]), max: Math.max(...opt.bands[0]), label: opt.bandLabel } : opt.band, target: opt.refs ? opt.refs.map(r => ({ v: r.v, label: r.label, color: r.color })) : opt.target }, opt, { bands: undefined, refs: undefined }));
  UI.donut = (parts, opt = {}) => UI.chart(Object.assign({ type: 'donut', series: parts, totalLabel: opt.label, h: opt.size ? Math.max(opt.size + 40, 170) : undefined }, opt));
  UI.combo = (labels, series, opt = {}) => UI.chart(Object.assign({ type: 'combo', labels, series }, opt));
  UI.hbars = (labels, series, opt = {}) => UI.chart(Object.assign({ type: 'hbar', labels, series, labelHead: 'Tên' }, opt));
  UI.spark = (labels, series, opt = {}) => UI.chart(Object.assign({ type: 'spark', labels, series, legend: false }, opt));
  // UI-1 (D-64 c): thẻ chỉ số – ô biểu tượng bên trái; nhãn, số chính + số phụ bên phải; không còn dòng chú thích chân.
  // Giữ chữ ký cũ: tham số thứ 3 (trước là chú thích chân) nay là SỐ PHỤ ngắn hiện cùng dòng sau số chính (vd "/ 2 · 100%").
  // value rỗng / null / undefined → "–" (đang tải). color: green | lime | blue | orange | red | purple | gray.
  // UI-1R (D-64 c): số phụ ngắn (≤ 20 ký tự, vd. "/ 2 · 100%", "96 đơn"); câu dài / chữ kỹ thuật (tên bảng, cột, mã tiếng Anh) → chú thích khi rê chuột.
  const KPI_TECH = /\b[A-Z][a-z]+[A-Z][A-Za-z]*\b|\bdbo\.|Σ|=\s*[A-Z_]{3,}|\b[A-Z]{2,}_[A-Z_]+\b/;
  UI.kpi = (label, value, sub, icon, color, link) => {
    const v = value === null || value === undefined || value === '' ? '–' : value;
    const plain = String(sub || '').replace(/<[^>]*>/g, '').replace(/&[a-z]+;/g, ' ').trim();
    const long = plain.length > 20 || KPI_TECH.test(plain);
    const tip = String(label).replace(/<[^>]*>/g, '') + (plain && long && !KPI_TECH.test(plain) ? ' – ' + plain : '');
    if (long) sub = '';
    return `<article class="card kpi ${link ? 'link' : ''}" title="${esc(tip)}" ${link ? `data-go="${link}" role="link" tabindex="0"` : ''}><span class="kpi-icon ${color || 'green'}">${I(icon || 'chart')}</span><div class="kpi-body"><div class="kpi-label">${label}</div><div class="kpi-line"><span class="kpi-value">${v}</span>${sub ? `<span class="kpi-sub">${sub}</span>` : ''}</div></div></article>`;
  };
  UI.gapNote = f => f && f.st !== 'MAPPED' && f.note ? `<div class="notice ${f.st === 'GAP' ? 'gap' : 'warn'}">${I('alert')}<div><b>${f.st === 'GAP' ? 'DATABASE GAP – chưa có bảng hỗ trợ' : 'PARTIAL – có bảng nhưng thiếu cột/quan hệ'} · BA/PO CONFIRM</b>${esc(f.note)}</div></div>` : (f && f.note ? `<div class="notice info">${I('database')}<div>${esc(f.note)}</div></div>` : '');
  UI.stepper = (steps, cur, failed) => `<div class="stepper">${steps.map((s, i) => `<div class="step ${i < cur ? 'done' : i === cur ? (failed ? 'fail' : 'current') : ''}"><div class="dot">${i < cur ? '✓' : i + 1}</div><div class="lbl">${s.l || s}</div>${s.s ? `<small>${s.s}</small>` : ''}</div>`).join('')}</div>`;
  // ---------- RESP-1.3 (D-156 c, e, f): tăng cường dùng chung cho điện thoại / máy tính bảng ----------
  // Chạy cho MỌI bảng / thanh lọc / phần đầu trang (UI.table, D.table, APP.genericList, bảng tự vẽ của module) – MutationObserver, không sửa từng màn.
  // 1) Bảng .dt (dc-table): điện thoại < 768 = THẺ (cột chính = tiêu đề, cột 2 = dòng phụ, cột trạng thái = góc phải, còn lại "nhãn: giá trị");
  //    bảng số / ma trận (≥ 4 cột số, tiêu đề 2 tầng, .matrix) = cuộn trong khung + cột đầu ghim. Cột có class dt-minor ẩn ở < 1200.
  //    Bảng nhập liệu (ô nhập trong dòng) = thẻ nhãn: ô. Bảng không muốn thành thẻ: class no-card.
  // 2) Ô thao tác trên dòng có ≥ 2 nút → gom vào ⋯ ở < 1200 (menu nổi, chạm ngoài để đóng). Nút chỉ có biểu tượng mang chữ từ title / data-*.
  // 3) Phần đầu trang (.heading-actions): mọi cỡ màn hiện TỐI ĐA 3 nút (nút chính luôn hiện, rồi nút phụ theo thứ tự), còn lại vào ⋯ ngoài cùng bên phải
  //    (anh chốt 10/12/2026); điện thoại: ≥ 2 nút phụ → chỉ giữ nút chính, mọi nút phụ vào ⋯ (D-80 d).
  // 4) Thanh lọc (.toolbar của UI.table, .c360-filter của D.filterBar): ≥ 2 ô lọc → điện thoại thành nút "Lọc (n)" mở tấm trượt đáy.
  // 5) Hàng tab cuộn ngang (CSS) + tab đang chọn tự cuộn vào giữa.
  const RESP_MATRIX = '.mw-table, .fw-table, .pp2-tbl, #sfBody table';
  const RESP_NO_CARD = '.no-card, .matrix, .dc-chart-table, .pp-table, .fw-table, .ow-grid, .cm-table, .qs-m, .ac-mon-t, .bb-tl';
  const ACT_NAME = { view: 'Xem', edit: 'Sửa', del: 'Xóa', next: 'Chuyển trạng thái', print: 'In', copy: 'Sao chép', open: 'Mở' };
  const cellLabel = th => [...th.childNodes].filter(n => n.nodeType === 3 || (n.nodeType === 1 && !n.matches('small, input, .sr-only'))).map(n => n.textContent).join('').replace(/[▲▼]/g, '').replace(/\s+/g, ' ').trim();
  const onlyCheck = c => { const k = [...c.querySelectorAll('input, button, a, select, textarea')]; return k.length === 1 && k[0].matches('input[type=checkbox], input[type=radio]') && !c.textContent.trim(); };
  // ô trống (dòng không chọn được, vd. đơn đã đóng) vẫn thuộc cột chọn
  const noCtl = c => !c.textContent.trim() && !c.querySelector('input, button, a, select, textarea');
  function respTable(t) {
    t.dataset.rc = '1';
    // ô chỉ có 1 ô chọn (đầu dòng / chọn tất cả) → cả ô là vùng chạm – mọi bảng, kể cả bảng số / ma trận
    t.querySelectorAll(':scope > thead > tr > th, :scope > tbody > tr > td').forEach(c => { if (onlyCheck(c)) c.classList.add('dt-sel'); });
    // RESP-1.5: ma trận ngày × dòng của màn quản lý (Thực đơn tuần, Đăng ký suất tuần, Kế hoạch mua 7 ngày, Phân ca) – < 1200 vuốt ngang trong khung, cột đầu (tên dòng) đứng yên
    if (t.matches(RESP_MATRIX)) { t.classList.add('dt-pin'); return; }
    if (!t.matches('.dt, .dc-table')) return;
    if (t.closest(RESP_NO_CARD) || t.matches(RESP_NO_CARD)) { if (t.matches('.matrix') || t.closest('.matrix')) t.classList.add('dt-pin'); return; }
    const head = t.tHead, body = t.tBodies[0];
    if (!head || !body || !head.rows.length) return;
    const hr = head.rows[head.rows.length - 1], ths = [...hr.cells];
    const nums = ths.filter(th => th.classList.contains('num')).length;
    // DMTC-3.4: bảng khuôn danh sách gọn (.dl-card – list2) luôn thành thẻ trên điện thoại kể cả ≥ 4 cột số (NCC: mặt hàng, NL chỉ NCC này, đơn mua, sự cố).
    if (head.rows.length > 1 || ths.some(th => th.colSpan > 1) || (nums >= 4 && !t.closest('.dl-card'))) { t.classList.add('dt-pin'); return; }
    const rows = [...body.rows].filter(r => r.cells.length === ths.length);
    const labels = ths.map(cellLabel);
    const form = rows.some(r => r.querySelector('td input:not([type=checkbox]):not([type=radio]):not([type=hidden]), td select, td textarea'));
    const role = ths.map((th, i) => {
      const cells = rows.map(r => r.cells[i]);
      if (th.classList.contains('dt-minor')) return 'minor';
      if ((th.querySelector('input[type=checkbox]') || !labels[i]) && cells.some(onlyCheck) && cells.every(c => onlyCheck(c) || noCtl(c))) return 'sel';
      if (!labels[i] && cells.some(c => c.querySelector('button, a.btn, .btn'))) return 'act';
      if (cells.length && cells.some(c => c.classList.contains('actions'))) return 'act';
      return '';
    });
    if (!form) {
      const st = ths.findIndex((th, i) => !role[i] && (/^(Trạng thái|Tình trạng|Kết quả)/i.test(labels[i]) || (rows.length && rows.filter(r => r.cells[i].querySelector('.badge')).length * 2 >= rows.length && i > 0)));
      const free = role.map((r, i) => r ? -1 : i).filter(i => i >= 0 && i !== st);
      if (free[0] !== undefined) role[free[0]] = 'ti';
      if (free[1] !== undefined && !/^(Ngày|Số|Tổng|SL|Giá|Thành tiền)/i.test(labels[free[1]]) && !ths[free[1]].classList.contains('num')) role[free[1]] = 'sub';
      if (st >= 0) role[st] = 'st';
    }
    t.classList.add('dt-card'); if (form) t.classList.add('dt-form');
    // RESP-1.4: bảng nhập liệu nhiều cột (≥ 6) trong hộp thoại / ngăn chi tiết – máy tính bảng cũng thành thẻ 2 cột (vd. Nhận hàng: cột QC / ghi chú không bị đẩy khuất phải)
    if (form && ths.length >= 6 && t.closest('.modal-content, .drawer')) t.classList.add('dt-tcard');
    [...body.rows].forEach(r => {
      if (r.cells.length !== ths.length) { [...r.cells].forEach(c => c.classList.add('dt-full')); return; }
      [...r.cells].forEach((c, i) => {
        if (labels[i] && !c.dataset.label) c.dataset.label = labels[i];
        if (role[i]) c.classList.add('dt-' + role[i]);
        if (role[i] === 'sel') r.classList.add('dt-hassel');
      });
    });
    ths.forEach((th, i) => { if (role[i] === 'minor') hr.cells[i].classList.add('dt-minor'); if (role[i] === 'sel') th.classList.add('dt-sel'); });
  }
  // nút chỉ có biểu tượng → chữ cho menu ⋯
  const btnName = b => b.getAttribute('title') || b.getAttribute('aria-label') || (Object.keys(ACT_NAME).find(k => b.hasAttribute('data-' + k)) ? ACT_NAME[Object.keys(ACT_NAME).find(k => b.hasAttribute('data-' + k))] : '');
  function foldInto(box, items, cls) {
    const menu = document.createElement('div'); menu.className = 'acts-menu'; menu.setAttribute('role', 'menu');
    items.forEach(b => { if (!b.textContent.trim()) { const n = btnName(b); if (n) b.insertAdjacentHTML('beforeend', `<span class="acts-lb">${esc(n)}</span>`); } menu.appendChild(b); });
    [...box.childNodes].forEach(n => { if (n.nodeType === 3 && !n.textContent.trim()) n.remove(); });
    const more = document.createElement('button'); more.type = 'button'; more.className = 'btn more acts-more'; more.setAttribute('aria-label', 'Thao tác khác'); more.setAttribute('aria-haspopup', 'menu'); more.textContent = '⋯';
    box.classList.add('acts-fold', cls); box.append(more, menu);
  }
  function respActs(td) {
    td.dataset.rc = '1';
    const items = [...td.children].filter(e => e.matches('button, a.btn, a[data-act], .btn') && !e.matches('.acts-more'));
    if (items.length >= 2) foldInto(td, items, 'row-fold');
  }
  const HEAD_MAX = 3;
  const isBtn = e => e.matches('button, a.btn, .btn') && !e.matches('.acts-more, .hdr-proxy, .help-q');
  const shown = e => !e.hidden && !e.classList.contains('hide') && e.style.display !== 'none';
  // Chạy lại được: nút do module chèn muộn (Xuất Excel, nút theo quyền…) → lần quét sau xếp lại; chữ ký = số nút ngoài + trong menu.
  function respHead(h) {
    const menu = h.querySelector(':scope > .acts-menu');
    const out = [...h.children].filter(isBtn), inMenu = menu ? [...menu.children].filter(isBtn) : [];
    const sig = out.length + '|' + inMenu.length + '|' + out.concat(inMenu).filter(shown).length;
    if (h.dataset.rc === sig) return;
    const all = out.concat(inMenu), vis = all.filter(shown);
    const prim = vis.filter(b => b.matches('.primary, .orange, .btn-primary')), sec = vis.filter(b => !prim.includes(b));
    const keep = sec.slice(0, Math.max(0, (Number(h.dataset.max) || HEAD_MAX) - prim.length)), over = sec.slice(keep.length);
    if (sec.length < 2 && !over.length) {
      // không cần ⋯: trả nút về hàng, bỏ ⋯ nếu có
      if (menu) { inMenu.forEach(b => h.insertBefore(b, menu)); menu.remove(); }
      h.querySelector(':scope > .acts-more')?.remove(); h.classList.remove('acts-fold', 'hdr-fold', 'hdr-over');
      h.dataset.rc = out.length + inMenu.length + '|0|' + vis.length; return;
    }
    let more = h.querySelector(':scope > .acts-more'), m = menu;
    if (!m) { m = document.createElement('div'); m.className = 'acts-menu'; m.setAttribute('role', 'menu'); }
    if (!more) { more = document.createElement('button'); more.type = 'button'; more.className = 'btn more acts-more'; more.setAttribute('aria-label', 'Thao tác khác'); more.setAttribute('aria-haspopup', 'menu'); more.textContent = '⋯'; }
    m.querySelectorAll(':scope > .hdr-proxy').forEach(p => p.remove());
    // hàng: nút ẩn + nút chính + nút phụ được giữ (thứ tự gốc) → ⋯ → menu
    all.filter(b => !over.includes(b)).forEach(b => { h.appendChild(b); b.classList.toggle('hdr-keep', keep.includes(b)); });
    [...h.childNodes].forEach(n => { if (n.nodeType === 3 && !n.textContent.trim()) n.remove(); });
    h.append(more, m);
    // điện thoại: nút phụ được giữ cũng vào ⋯ → bản sao bấm hộ nút gốc (giữ nguyên trình xử lý của module)
    keep.forEach(b => {
      const p = document.createElement('button'); p.type = 'button'; p.className = 'btn hdr-proxy'; p.innerHTML = b.innerHTML;
      if (!p.textContent.trim()) p.insertAdjacentHTML('beforeend', `<span class="acts-lb">${esc(btnName(b))}</span>`);
      p.disabled = !!b.disabled; p.onclick = () => b.click(); m.appendChild(p);
    });
    over.forEach(b => { b.classList.remove('hdr-keep'); if (!b.textContent.trim()) { const n = btnName(b); if (n && !b.querySelector('.acts-lb')) b.insertAdjacentHTML('beforeend', `<span class="acts-lb">${esc(n)}</span>`); } m.appendChild(b); });
    h.classList.add('acts-fold', 'hdr-fold'); h.classList.toggle('hdr-over', over.length > 0);
    const o2 = [...h.children].filter(isBtn), i2 = [...m.children].filter(isBtn);
    h.dataset.rc = o2.length + '|' + i2.length + '|' + o2.concat(i2).filter(shown).length;
  }
  const FILTER_CTL = 'select, input[type=date], input[type=month], input[type=week], input[type=time], input[type=number], input[type=datetime-local]';
  function respFilter(bar) {
    const ctls = [...bar.children].filter(e => e.matches(FILTER_CTL));
    if (ctls.length < 2) { bar.dataset.rc = '1'; return; }
    bar.dataset.rc = '1';
    const move = [...bar.children].filter(e => e.matches(FILTER_CTL) || (e.matches('label, .small.muted, span.muted') && !e.querySelector('button')));
    const sheet = document.createElement('div'); sheet.className = 'f-sheet';
    sheet.innerHTML = '<div class="f-sheet-h"><b>Bộ lọc</b><button type="button" class="btn primary f-done">Xong</button></div><div class="f-sheet-b"></div>';
    move[0].before(sheet); const sb = sheet.querySelector('.f-sheet-b'); move.forEach(e => sb.appendChild(e));
    const btn = document.createElement('button'); btn.type = 'button'; btn.className = 'btn f-btn'; sheet.before(btn);
    const count = () => { const n = ctls.filter(c => c.value && c.value !== c.dataset.def).length; btn.innerHTML = `${U.icon ? U.icon('filter') : ''} Lọc${n ? ` (${n})` : ''}`; btn.classList.toggle('on', !!n); };
    ctls.forEach(c => { if (c.dataset.def === undefined) c.dataset.def = c.matches('select') ? (c.querySelector('option[value=""]') ? '' : (c.options[0] || {}).value || '') : (c.defaultValue || ''); });
    count(); sheet.addEventListener('change', count);
    const host = bar.parentElement;
    const open = on => { bar.classList.toggle('f-open', on); if (host) host.dataset.fopen = on ? '1' : ''; };
    btn.onclick = () => open(true); sheet.querySelector('.f-done').onclick = () => open(false);
    bar.addEventListener('click', e => { if (e.target === bar && bar.classList.contains('f-open')) open(false); });
    if (host && host.dataset.fopen === '1') open(true); // bảng vẽ lại sau khi đổi lọc → giữ tấm trượt mở
  }
  function respScan() {
    document.querySelectorAll('#content table:not([data-rc]), .modal-content table:not([data-rc]), .drawer table:not([data-rc])').forEach(t => { if (!t.closest('.dc-article')) respTable(t); /* PORTAL-BV-1: bảng trong bài viết là nội dung khách đọc, không đổi khuôn */ });
    document.querySelectorAll('td.actions:not([data-rc]), td.dt-act:not([data-rc])').forEach(respActs);
    document.querySelectorAll('.heading-actions').forEach(respHead);
    document.querySelectorAll('.toolbar:not([data-rc]), .c360-filter:not([data-rc])').forEach(respFilter);
    document.querySelectorAll('.tabs, .c360-tabs, .ac-tabs, .apr-tabs, .mc-tabs, .rp-tabs').forEach(tb => {
      const a = tb.querySelector('.active, .on, [aria-selected="true"]'); if (!a || tb._rcOn === a || tb.scrollWidth <= tb.clientWidth + 2) return;
      tb._rcOn = a; const l = a.offsetLeft - (tb.clientWidth - a.offsetWidth) / 2; tb.scrollLeft = Math.max(0, l);
    });
  }
  let respTick = 0;
  new MutationObserver(() => { if (respTick) return; respTick = requestAnimationFrame(() => { respTick = 0; respScan(); }); }).observe(document.documentElement, { childList: true, subtree: true });
  UI.respScan = respScan;
  // menu ⋯: mở / đóng (pha bắt để không mở dòng / chi tiết phía sau); vị trí cố định theo nút (không bị khung cuộn của bảng cắt)
  let actsAt = 0;
  const closeActs = except => document.querySelectorAll('.acts-open').forEach(x => { if (x !== except) x.classList.remove('acts-open'); });
  document.addEventListener('click', e => {
    const m = e.target.closest && e.target.closest('.acts-more');
    if (!m) { if (!(e.target.closest && e.target.closest('.acts-menu'))) closeActs(); else setTimeout(() => closeActs(), 0); return; }
    e.stopPropagation(); e.preventDefault();
    const box = m.parentElement, menu = box.querySelector(':scope > .acts-menu'), on = !box.classList.contains('acts-open');
    closeActs(box); box.classList.toggle('acts-open', on); m.setAttribute('aria-expanded', on); actsAt = Date.now();
    if (on && menu) { const r = m.getBoundingClientRect(); menu.style.top = Math.min(r.bottom + 4, innerHeight - menu.offsetHeight - 8) + 'px'; menu.style.left = Math.max(8, Math.min(r.right - menu.offsetWidth, innerWidth - menu.offsetWidth - 8)) + 'px'; }
  }, true);
  // chạm vào ô chứa ô chọn (đầu dòng / đầu thẻ) = chạm ô chọn, không mở dòng
  document.addEventListener('click', e => {
    const c = e.target.closest && e.target.closest('td.dt-sel, th.dt-sel'); if (!c || e.target.matches('input, label')) return;
    const i = c.querySelector('input[type=checkbox], input[type=radio]'); if (!i || i.disabled) return;
    e.stopPropagation(); e.preventDefault(); i.click();
  }, true);
  // cuộn trang / khung bảng → đóng menu nổi (bỏ qua cuộn ngay sau khi mở và cuộn bên trong menu)
  addEventListener('scroll', e => { if (Date.now() - actsAt < 400 || (e.target.closest && e.target.closest('.acts-menu'))) return; closeActs(); }, true);
  addEventListener('resize', () => closeActs());
  /* DMTC-1 (D-168): ô gõ – gợi ý tìm không dấu thay <datalist> (datalist của trình duyệt không khớp "suon" với "Sườn").
   * items: [{ value, text, sub? }] hoặc hàm trả mảng; chọn → input.value = value + phát sự kiện change (mã cũ đọc onchange giữ nguyên).
   * ↑ ↓ Enter chọn, Esc đóng; tối đa 40 gợi ý, ưu tiên khớp đầu tên. */
  UI.suggest = (input, items, opt) => {
    if (!input) return;
    opt = opt || {};
    input.removeAttribute('list'); input.setAttribute('autocomplete', 'off');
    const pop = document.createElement('div'); pop.className = 'sg-pop hide'; pop.setAttribute('role', 'listbox');
    document.body.appendChild(pop);
    let shown = [], k = -1;
    const all = () => (typeof items === 'function' ? items() : items) || [];
    const place = () => { const r = input.getBoundingClientRect(); pop.style.left = r.left + 'px'; pop.style.top = (r.bottom + 4) + 'px'; pop.style.width = Math.max(r.width, 280) + 'px'; };
    const close = () => { pop.classList.add('hide'); k = -1; };
    const render = () => {
      const toks = UTIL.foldToks(input.value);
      if (!toks.length) { close(); return; }
      const q0 = toks.join(' ');
      shown = all().map(it => { const f = UTIL.fold(it.text + ' ' + (it.sub || '')); return toks.every(t => f.includes(t)) ? { it, s: f.startsWith(q0) ? 0 : 1 } : null; })
        .filter(Boolean).sort((a, b) => a.s - b.s).slice(0, 40).map(x => x.it);
      k = shown.length ? 0 : -1;
      pop.innerHTML = shown.length ? shown.map((it, i) => `<div class="sg-it ${i === k ? 'on' : ''}" data-sg="${i}" role="option"><span>${UTIL.esc(it.text)}</span>${it.sub ? `<small class="muted">${UTIL.esc(it.sub)}</small>` : ''}</div>`).join('')
        : `<div class="sg-empty">${UTIL.esc(opt.empty || 'Không có kết quả')}</div>`;
      UTIL.markIn(pop, toks);
      place(); pop.classList.remove('hide');
    };
    const choose = i => { const it = shown[i]; if (!it) return; input.value = it.value; close(); input.dispatchEvent(new Event('change', { bubbles: true })); };
    const hi = () => pop.querySelectorAll('[data-sg]').forEach(n => n.classList.toggle('on', +n.dataset.sg === k));
    input.addEventListener('input', render);
    input.addEventListener('keydown', e => {
      if (pop.classList.contains('hide')) return;
      if (e.key === 'ArrowDown') { e.preventDefault(); k = Math.min(shown.length - 1, k + 1); hi(); }
      else if (e.key === 'ArrowUp') { e.preventDefault(); k = Math.max(0, k - 1); hi(); }
      else if (e.key === 'Enter' && k >= 0) { e.preventDefault(); e.stopPropagation(); choose(k); }
      else if (e.key === 'Escape') { e.stopPropagation(); close(); }
    });
    pop.addEventListener('mousedown', e => { const n = e.target.closest('[data-sg]'); if (n) { e.preventDefault(); choose(+n.dataset.sg); } });
    input.addEventListener('blur', () => setTimeout(close, 150));
    // Ô bị gỡ khỏi trang (vẽ lại / đóng hộp thoại) → gỡ khung gợi ý.
    const onScroll = e => { if (!pop.classList.contains('hide') && !pop.contains(e.target)) place(); };
    addEventListener('scroll', onScroll, true);
    const gc = setInterval(() => { if (!input.isConnected) { pop.remove(); clearInterval(gc); removeEventListener('scroll', onScroll, true); } }, 2000);
  };
  // GOLIVE-1.4 (G-DL-1): ô chọn danh mục bỏ dòng Ngừng hoạt động (Status Inactive / IsActive = 0 – vd dữ liệu [DEMO] đã ngừng), giữ dòng đang được chọn.
  UI.isInactive = r => !!r && (r.Status === 'Inactive' || r.IsActive === false || r.IsActive === 0);
  UI.liveRows = (t, keep) => Store.rows(t).filter(r => !UI.isInactive(r) || (keep && r.Id === keep));
  // UI-SELECT-1 (anh 21/12/2026, thay GOLIVE-1.3 – luật 4.5 mục 10 "ô chọn có tìm"): MỌI ô chọn trong form / hộp thoại / ngăn kéo có > UI.SEARCH_MIN mục
  // (khách hàng, NCC, đơn hàng liên quan, nguyên liệu…) thành ô chọn thả xuống có Ô TÌM NGAY TRONG danh sách (không còn ô tìm riêng phía trên).
  // Thẻ <select> gốc giữ nguyên (ẩn) – màn vẫn đọc / gán .value, nghe 'change' như cũ; nút hiển thị tự cập nhật khi code gán value / dựng lại option / khóa ô.
  // Theo dõi DOM (MutationObserver) nên form dựng sau cũng được gắn – không phải sửa từng màn. Gắn data-no-search để giữ ô chọn thường.
  UI.SEARCH_MIN = 8;
  const foldS = v => String(v || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
  const SS_CLS = ['select', 'input', 'cell-in', 'invalid', 'form-select'];
  let ssPop = null;
  const ssClose = () => { if (ssPop) { ssPop.remove(); ssPop = null; } };
  const ssSync = sel => {
    const b = sel._ssBtn; if (!b) return;
    const o = sel.options[sel.selectedIndex], txt = o ? o.textContent.trim() : '';
    b.querySelector('.ss-txt').textContent = txt || ' ';
    b.classList.toggle('ss-ph', !o || o.value === '');
    SS_CLS.forEach(c => b.classList.toggle(c, sel.classList.contains(c) || c === 'select'));
    b.disabled = sel.disabled;
    b.hidden = sel.hidden || sel.style.display === 'none' || sel.classList.contains('hide');
    b.title = o && o.value !== '' ? txt : '';
    if (sel.style.width) b.style.width = sel.style.width;
  };
  const ssOpen = (sel, seed) => {
    ssClose();
    const btn = sel._ssBtn, esc = U.esc;
    const pop = document.createElement('div'); pop.className = 'ss-pop';
    pop.innerHTML = '<div class="ss-q"><input type="search" class="input" autocomplete="off" placeholder="Gõ để tìm…" aria-label="Tìm trong danh sách"></div><div class="ss-list" role="listbox"></div>';
    document.body.appendChild(pop); ssPop = pop;
    const q = pop.querySelector('input'), list = pop.querySelector('.ss-list');
    let shown = [], k = -1;
    const hi = () => list.querySelectorAll('[data-i]').forEach(n => { const on = +n.dataset.i === k; n.classList.toggle('on', on); if (on) n.scrollIntoView({ block: 'nearest' }); });
    const place = () => {
      const r = btn.getBoundingClientRect(), w = Math.min(Math.max(r.width, 260), innerWidth - 16);
      pop.style.width = w + 'px'; pop.style.left = Math.max(8, Math.min(r.left, innerWidth - w - 8)) + 'px';
      const below = innerHeight - r.bottom, h = pop.offsetHeight;
      if (below < h + 8 && r.top > below) { pop.style.top = Math.max(8, r.top - h - 4) + 'px'; } else pop.style.top = (r.bottom + 4) + 'px';
    };
    const render = () => {
      const toks = UTIL.foldToks(q.value);
      shown = [...sel.options].filter(o => (!o.hidden || o.selected) && (!toks.length || (o.value !== '' && toks.every(t => foldS(o.textContent).includes(t)))));
      k = toks.length ? (shown.findIndex(o => !o.disabled)) : Math.max(0, shown.indexOf(sel.options[sel.selectedIndex]));
      let html = '', grp = null;
      shown.forEach((o, i) => {
        const g = o.parentNode && o.parentNode.tagName === 'OPTGROUP' ? o.parentNode.label : null;
        if (g && g !== grp) html += `<div class="ss-grp">${esc(g)}</div>`; grp = g;
        html += `<div class="ss-it${o.selected ? ' sel' : ''}${o.disabled ? ' dis' : ''}${o.value === '' ? ' ph' : ''}" data-i="${i}" role="option">${esc(o.textContent.trim())}</div>`;
      });
      list.innerHTML = html || '<div class="sg-empty">Không có kết quả</div>';
      if (toks.length) UTIL.markIn(list, toks);
      hi(); place();
    };
    const choose = i => {
      const o = shown[i]; if (!o || o.disabled) return;
      const changed = !o.selected; o.selected = true; ssClose(); ssSync(sel); btn.focus();
      if (changed) { sel.dispatchEvent(new Event('input', { bubbles: true })); sel.dispatchEvent(new Event('change', { bubbles: true })); }
    };
    const move = d => { let j = k; do { j += d; } while (shown[j] && shown[j].disabled); if (shown[j]) { k = j; hi(); } };
    q.addEventListener('input', render);
    q.addEventListener('keydown', e => {
      if (e.key === 'ArrowDown') { e.preventDefault(); move(1); }
      else if (e.key === 'ArrowUp') { e.preventDefault(); move(-1); }
      else if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); if (k >= 0) choose(k); }
      else if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); ssClose(); btn.focus(); }
      else if (e.key === 'Tab') { ssClose(); btn.focus(); }
    });
    list.addEventListener('mousedown', e => { const n = e.target.closest('[data-i]'); e.preventDefault(); if (n) choose(+n.dataset.i); });
    if (seed) q.value = seed;
    render(); q.focus();
  };
  // Đóng khi bấm ra ngoài / đổi cỡ cửa sổ; cuộn trang (ngoài danh sách) thì đóng để danh sách không trôi khỏi ô.
  document.addEventListener('mousedown', e => { if (ssPop && !ssPop.contains(e.target) && !e.target.closest('.ss-btn')) ssClose(); }, true);
  addEventListener('resize', ssClose);
  addEventListener('scroll', e => { if (ssPop && !ssPop.contains(e.target)) ssClose(); }, true);
  const SS_P = HTMLSelectElement.prototype;
  const ssWrap = sel => ['value', 'selectedIndex'].forEach(p => {
    const d = Object.getOwnPropertyDescriptor(SS_P, p);
    Object.defineProperty(sel, p, { configurable: true, get() { return d.get.call(this); }, set(v) { d.set.call(this, v); ssSync(this); } });
  });
  const ssMake = sel => {
    const btn = document.createElement('button');
    btn.type = 'button'; btn.className = 'ss-btn select'; btn.innerHTML = '<span class="ss-txt"></span>';
    btn.setAttribute('aria-haspopup', 'listbox');
    if (sel.getAttribute('aria-label')) btn.setAttribute('aria-label', sel.getAttribute('aria-label'));
    btn._ssSel = sel; sel._ssBtn = btn;
    sel.classList.add('ss-native'); sel.after(btn);
    ssWrap(sel);
    sel.focus = () => btn.focus();
    btn.addEventListener('click', () => { if (ssPop) { ssClose(); return; } ssOpen(sel); });
    btn.addEventListener('keydown', e => {
      if (['Enter', ' ', 'ArrowDown', 'ArrowUp'].includes(e.key)) { e.preventDefault(); ssOpen(sel); }
      else if (e.key.length === 1 && !e.ctrlKey && !e.metaKey && !e.altKey) { e.preventDefault(); ssOpen(sel, e.key); }
    });
    // Nhãn <label for="id"> bấm vào → mở ô chọn như ô thường.
    if (sel.id) document.querySelectorAll(`label[for="${CSS.escape(sel.id)}"]`).forEach(l => l.addEventListener('click', e => { e.preventDefault(); btn.focus(); }));
    sel.addEventListener('change', () => ssSync(sel));
    new MutationObserver(() => ssSync(sel)).observe(sel, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['disabled', 'hidden', 'style', 'class', 'selected'] });
    ssSync(sel);
  };
  UI.enhanceSelects = root => {
    // Nút của ô chọn đã bị gỡ / thay → gỡ theo; ô chọn bị chuyển chỗ → nút đi theo.
    document.querySelectorAll('.ss-btn').forEach(b => { const s = b._ssSel; if (!s || !s.isConnected || s._ssBtn !== b) b.remove(); else if (s.nextSibling !== b) s.after(b); });
    (root || document).querySelectorAll('.modal select, .dc-modal select, .drawer select, .form-grid select, select[data-search]').forEach(sel => {
      if (sel._ssBtn || sel.multiple || sel.hasAttribute('data-no-search') || (sel.options.length <= UI.SEARCH_MIN + 1 && !sel.hasAttribute('data-search'))) return;
      ssMake(sel);
    });
  };
  let ssQueued = false;
  new MutationObserver(() => { if (ssQueued) return; ssQueued = true; requestAnimationFrame(() => { ssQueued = false; UI.enhanceSelects(document); }); })
    .observe(document.documentElement, { childList: true, subtree: true });
  window.UI = UI;
})();
