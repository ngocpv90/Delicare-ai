/* DELICARE – Store dữ liệu dùng chung cho mọi màn hình.
 * Chế độ "api" (mặc định khi chạy trong Angular): bảng nào có controller thì đọc / ghi qua API cũ
 *   api/<Controller>/GetAllData | GetAll | Insert | Update | Delete  (khung D-30).
 * Bảng chưa có API đọc → giữ dữ liệu DEMO của mockup (docs/mockup/js/data/demo-data.js).
 * Chế độ "demo": toàn bộ dữ liệu DEMO trong bộ nhớ (như mockup gốc). */
(function () {
  const S = window.DC_SCHEMA, CAT = window.DC_CATALOG, RAW = window.DC_DEMO;
  const HOST = window.DC_HOST || null;
  const AUDIT = new Set(['CreatedDate', 'CreatedBy', 'ModifiedDate', 'ModifiedBy', 'DeletedDate', 'DeletedBy', 'DeleteddBy', 'IsDeleted']);
  const COLMETA = {};               // table -> {col: meta}
  const LOWER = {};                 // table -> {lowercase col: col}  (API trả camelCase)
  Object.entries(S.tables).forEach(([t, v]) => {
    COLMETA[t] = {}; LOWER[t] = {};
    v.cols.forEach(([name, type, nullable, def, usage, note, desc, basis], i) => {
      COLMETA[t][name] = { name, type, nullable: !!nullable, def, usage, note, desc, basis, ord: i + 1, table: t };
      LOWER[t][name.toLowerCase()] = name;
    });
  });
  const REL = {}, REL_IN = {};
  S.rels.forEach(r => { REL[r.src + '.' + r.col] = r; (REL_IN[r.dst] = REL_IN[r.dst] || []).push(r); });
  const DEP = {}; S.dep.forEach(d => { DEP[d.table + '.' + d.col] = d.use; });
  const UNRES = {}; S.unres.forEach(u => { UNRES[u.src + '.' + u.col] = u; });
  // UI-5.1 (D-63 r): Customer.UserAssignId → User.Id (theo code cũ: CustomerService đọc db.User; schema sinh tự động chưa xác định bảng đích).
  [{ src: 'Customer', col: 'UserAssignId', dst: 'User', dcol: 'Id', basis: 'UI-5.1: code cũ CustomerService (User.Id) – máy chủ kiểm tồn tại', level: 'PO XÁC NHẬN' }].concat(
    // Lỗi UAT 2026-11-21 (rà soát danh mục): cột tham chiếu schema chưa xác định bảng đích (S.unres) – bảng đích theo đề xuất của từ điển dữ liệu
    // (S.unres.proposal) + code máy chủ (DriverId → Employee, LotId → MaterialLot…). Không xác định → form hiện ô gõ mã; có bảng đích → ô chọn.
    [['ApprovalStep', 'ApproverUserId', 'User'], ['Vehicle', 'DefaultDriverEmployeeId', 'Employee'], ['CleaningBatche', 'ResponsibleEmployeeId', 'Employee'], ['CleaningChecklistResult', 'ChecklistId', 'FoodSafetyChecklist'], ['CleaningChecklistResult', 'ChecklistItemId', 'FoodSafetyChecklistItem'], ['CleaningChecklistResult', 'WorkstationId', 'KitchenWorkstation'], ['ComplaintHistory', 'ActorId', 'User'], ['ComplaintHistory', 'ComplaintId', 'CustomerComplaint'], ['DeliveryOrder', 'DeliveryLocationId', 'CustomerDeliveryLocation'], ['DeliveryStop', 'DeliveryLocationId', 'CustomerDeliveryLocation'], ['Forecast', 'DeliveryLocationId', 'CustomerDeliveryLocation'], ['MenuAssignment', 'DeliveryLocationId', 'CustomerDeliveryLocation'], ['Order', 'DeliveryLocationId', 'CustomerDeliveryLocation'], ['PackagingLedger', 'DeliveryLocationId', 'CustomerDeliveryLocation'], ['DeliveryRoute', 'DriverId', 'Employee'], ['DishCategorie', 'ParentId', 'DishCategorie'], ['IngredientCategorie', 'ParentId', 'IngredientCategorie'], ['OrganizationUnit', 'ParentId', 'OrganizationUnit'], ['ObjectMenu', 'ParentId', 'ObjectMenu'], ['Dishe', 'CategoryId', 'DishCategorie'], ['Ingredient', 'CategoryId', 'IngredientCategorie'], ['FoodSafetyChecklistItem', 'ChecklistId', 'FoodSafetyChecklist'], ['FoodSafetyChecklistResult', 'ChecklistId', 'FoodSafetyChecklist'], ['FoodSafetyChecklistResult', 'ChecklistItemId', 'FoodSafetyChecklistItem'], ['FoodSafetyChecklistResult', 'WorkstationId', 'KitchenWorkstation'], ['GoodsReceiptLine', 'LotId', 'MaterialLot'], ['InventoryBalance', 'LotId', 'MaterialLot'], ['InventoryTransaction', 'LotId', 'MaterialLot'], ['MaterialIssueLine', 'LotId', 'MaterialLot'], ['StockCountLine', 'LotId', 'MaterialLot'], ['Ingredient', 'PurchaseUomId', 'UnitMeasure'], ['Ingredient', 'IssueUomId', 'UnitMeasure'], ['SupplierMaterial', 'PurchaseUomId', 'UnitMeasure'], ['IntegrationChannel', 'OwnerUserId', 'User'], ['MenuChangeRequest', 'OriginalDishId', 'Dishe'], ['MenuChangeRequest', 'RequestedDishId', 'Dishe'], ['OrganizationUnit', 'ManagerId', 'Employee'], ['ProductionOrder', 'ResponsibleEmployeeId', 'Employee'], ['StockCount', 'ResponsibleEmployeeId', 'Employee'], ['PurchaseRequest', 'RequestedByEmployeeId', 'Employee'], ['PurchaseRequest', 'RequesterId', 'Employee'], ['QCInspection', 'InspectorEmployeeId', 'Employee'], ['QCInspection', 'InspectorId', 'Employee'], ['ReturnInspection', 'InspectorEmployeeId', 'Employee'], ['ShiftSwapRequest', 'RequesterEmployeeId', 'Employee'], ['ShiftSwapRequest', 'TargetEmployeeId', 'Employee'], ['ShiftSwapRequest', 'CurrentShiftAssignmentId', 'ShiftAssignment'], ['ShiftSwapRequest', 'ProposedShiftAssignmentId', 'ShiftAssignment'], ['StorageLocation', 'ZoneId', 'StorageZone'], ['SupplierIssue', 'OwnerId', 'User']].map(([src, col, dst]) => ({ src, col, dst, dcol: 'Id', basis: 'UAT 2026-11-21: S.unres.proposal + code máy chủ', level: 'PO XÁC NHẬN' }))
  ).forEach(r => {
    if (REL[r.src + '.' + r.col] || !S.tables[r.src] || !S.tables[r.dst]) return;
    REL[r.src + '.' + r.col] = r; (REL_IN[r.dst] = REL_IN[r.dst] || []).push(r); delete UNRES[r.src + '.' + r.col];
    S.unres = S.unres.filter(u => !(u.src === r.src && u.col === r.col));
  });

  // ---------- Ánh xạ bảng → controller API cũ ----------
  // Tên bảng legacy → tên class / controller (tools/AppDelicare.CodeGen/Metadata.cs ClassNames).
  const CLASS = { Dishe: 'Dish', DishCategorie: 'DishCategory', IngredientCategorie: 'IngredientCategory', InventoryPolicie: 'InventoryPolicy', PricePolicie: 'PricePolicy', ProductionBatche: 'ProductionBatch', CleaningBatche: 'CleaningBatch', ProofOfDeliverie: 'ProofOfDelivery', QCInspection: 'QcInspection', QCInspectionLine: 'QcInspectionLine' };
  // Bảng không có API đọc danh sách → dữ liệu DEMO.
  const NO_READ = new Set(['ActualCosts_Legacy_20261113', 'UnitsOfMeasure_Legacy_20261113']);
  // Bảng đọc qua action danh sách riêng (không có GetAllData).
  const LIST_PATH = { DocumentFile: 'DocumentFile/GetList?Page=1&PageSize=200' };
  // Bảng nhật ký lớn / không có GetAllData → GetAll phân trang (1 trang 1000 dòng).
  const PAGED = new Set(['AuditChange', 'LocationTracking', 'CoreDataMergeConflict', 'OutboundMessage', 'IntegrationLog', 'AnalyticsRefreshLog', 'InboundMessage']); // UAT-M3: tin gửi đi là nhật ký tăng ~1.500 dòng / ngày – GetAllData trả cả bảng (6,8 MB khi mới 4.687 dòng; nhật ký tích hợp 6,6 MB / 9.543 dòng)
  const PAGE_SIZE = 1000;
  const ctrlOf = t => CLASS[t] || t;
  const MODE_KEY = 'dc-data-mode';
  let mode = 'demo';
  if (HOST) { try { mode = localStorage.getItem(MODE_KEY) === 'demo' ? 'demo' : 'api'; } catch (e) { mode = 'api'; } }
  const isApi = t => mode === 'api' && !!S.tables[t] && !NO_READ.has(t);

  const data = {}, idx = {};
  const src = {};                   // table -> 'demo' | 'idle' | 'pending' | 'api' | 'error'
  const errMsg = {};
  const missing = {}, probed = {};   // table -> true
  // Bảng không có GetById (đọc qua action riêng) → không dò, coi như có.
  const NO_PROBE = new Set(['UserRole', 'DocumentFile', 'AuditChange', 'LocationTracking']);
  const inflight = {};              // table -> Promise
  const listeners = [];
  const touched = new Set();        // bảng được màn hình hiện tại đọc
  function demoRows(t) {
    const pack = RAW[t]; const out = [];
    if (!pack) return out;
    pack.r.forEach(arr => {
      const row = {};
      pack.c.forEach((c, i) => { if (arr[i] !== null && arr[i] !== undefined) row[c] = arr[i]; });
      if (COLMETA[t].CreatedDate && !row.CreatedDate) row.CreatedDate = '2026-11-01T08:00';
      if (COLMETA[t].IsDeleted && row.IsDeleted === undefined) row.IsDeleted = 0;
      out.push(row);
    });
    return out;
  }
  function setRows(t, rows) { data[t] = rows; idx[t] = {}; rows.forEach(r => { if (r.Id !== undefined) idx[t][r.Id] = r; }); }
  // Bộ đệm dữ liệu bảng (delicare-shell → table-cache.ts, IndexedDB theo tài khoản): bảng có dữ liệu lần trước thì vẽ NGAY,
  // lần đọc đầu tiên trong phiên tải bản mới ở nền (stale) rồi vẽ lại nếu khác. Bảng nhật ký phân trang không đệm.
  const CACHE = (HOST && HOST.cache) || null;
  const stale = {};                 // table -> true: đang hiện dữ liệu đệm, chưa tải lại từ API trong phiên này
  const cachePut = (t, rows) => { if (CACHE && !PAGED.has(t)) CACHE.put(t, rows); };
  function load(fresh) {
    Object.keys(S.tables).forEach(t => {
      delete stale[t];
      const cached = !fresh && CACHE && CACHE.rows[t];
      if (isApi(t) && cached) { setRows(t, cached); src[t] = 'api'; stale[t] = true; delete errMsg[t]; }
      else if (isApi(t)) { setRows(t, []); src[t] = 'idle'; delete errMsg[t]; }
      else { setRows(t, demoRows(t)); src[t] = 'demo'; }
    });
  }
  load();
  // Tải lại bảng đang hiện dữ liệu đệm, KHÔNG tính là "đang tải" (màn không hiện chờ). Dữ liệu khác bản đệm → báo vẽ lại.
  function revalidate(t) {
    delete stale[t];
    const before = data[t];
    fetchTable(t).then(rows => {
      if (stale[t] || src[t] === 'pending') return;   // đã reload / reset trong lúc chờ
      cachePut(t, rows);
      if (JSON.stringify(rows) === JSON.stringify(before)) return;
      setRows(t, rows); src[t] = 'api'; notify(t);
    }).catch(e => {
      if (e && e.status === 404) { missing[t] = true; setRows(t, []); src[t] = 'error'; errMsg[t] = HOST.errorText(e); notify(t); }
      else console.warn('[DELICARE] Không làm mới được', t, e);   // giữ dữ liệu đệm
    });
  }

  // ---------- Chuẩn hóa dữ liệu API ----------
  const isBit = (t, c) => COLMETA[t][c] && COLMETA[t][c].type === 'bit';
  function fromApi(t, obj) {
    const row = {};
    Object.entries(obj || {}).forEach(([k, v]) => {
      if (v === null || v === undefined || (typeof v === 'object' && !Array.isArray(v))) return;
      const col = LOWER[t][k.toLowerCase()] || (k.charAt(0).toUpperCase() + k.slice(1));
      if (Array.isArray(v)) return;
      if (typeof v === 'boolean') v = v ? 1 : 0;
      else if (typeof v === 'string' && /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?$/.test(v)) v = v.replace(/\.\d+$/, '');
      row[col] = v;
    });
    if (COLMETA[t].IsDeleted && row.IsDeleted === undefined) row.IsDeleted = 0;
    return row;
  }
  const listOf = res => (res && (res.listData || res.ListData || (res.data && (res.data.listData || res.data.ListData)))) || (Array.isArray(res) ? res : []);
  const failOf = res => res && res.responseCode !== undefined && res.responseCode !== 200 ? (res.responseMessage || 'Lỗi API') : null;
  const EMPTY_GUID = '00000000-0000-0000-0000-000000000000';

  async function fetchTable(t) {
    const c = ctrlOf(t);
    if (t === 'UserRole') {
      // Không có GetAllData: ghép ma trận quyền của từng nhóm (UserRole/GetMatrix).
      await Store.ensure('UserGroup');
      const out = [];
      for (const g of data.UserGroup) {
        const res = await HOST.get(`UserRole/GetMatrix?userGroupId=${g.Id}`);
        const fail = failOf(res); if (fail) throw new Error(fail);
        const walk = list => (list || []).forEach(n => {
          if (n.id && n.id !== EMPTY_GUID) out.push(fromApi(t, Object.assign({}, n, { userGroupId: g.Id })));
          walk(n.children);
        });
        walk(res && res.data && (res.data.listMenu || res.data.ListMenu));
      }
      return out;
    }
    const res = await HOST.get(LIST_PATH[t] || (PAGED.has(t) ? `${c}/GetAll?Page=1&PageSize=${PAGE_SIZE}` : `${c}/GetAllData`));
    const fail = failOf(res); if (fail) throw new Error(fail);
    return listOf(res).map(r => fromApi(t, r));
  }
  function notify(t) { listeners.forEach(fn => { try { fn(t); } catch (e) { console.error(e); } }); }

  // Ghi tuần tự (đầu phiếu trước, dòng sau) – giữ đúng thứ tự thao tác trên màn hình.
  let writeQueue = Promise.resolve();
  const refetchTimers = {};
  function refetchSoon(t) {
    clearTimeout(refetchTimers[t]);
    refetchTimers[t] = setTimeout(() => { if (src[t] === 'api' || src[t] === 'error') { src[t] = 'idle'; Store.ensure(t); } }, 400);
  }
  function toForm(t, row) {
    const fd = new FormData();
    Object.entries(row).forEach(([k, v]) => {
      if (v === null || v === undefined || v === '' || AUDIT.has(k)) return;
      if (isBit(t, k) || typeof v === 'boolean') v = (v === true || v === 1 || v === '1' || v === 'true') ? 'true' : 'false';
      else if (typeof v === 'object') v = JSON.stringify(v);
      fd.append(k, String(v));
    });
    return fd;
  }
  function toast(msg, kind) { if (window.UI && UI.toast) UI.toast(msg, kind); }
  // Object thường → FormData cho action [FromForm] (bỏ null / rỗng).
  function objForm(obj) {
    const fd = new FormData();
    Object.entries(obj || {}).forEach(([k, v]) => {
      if (v === null || v === undefined || v === '') return;
      if (Array.isArray(v)) { v.forEach(x => { if (x !== null && x !== undefined && x !== '') fd.append(k, String(x)); }); return; } // KHO-2.2: List<T> [FromForm] = lặp tên trường
      fd.append(k, typeof v === 'boolean' ? (v ? 'true' : 'false') : String(v));
    });
    return fd;
  }
  const qs = obj => Object.entries(obj || {}).filter(([, v]) => v !== null && v !== undefined && v !== '').map(([k, v]) => encodeURIComponent(k) + '=' + encodeURIComponent(v)).join('&');
  function write(t, action, live) {
    const c = ctrlOf(t);
    const row = Object.assign({}, live);
    writeQueue = writeQueue.then(async () => {
      try {
        let res;
        if (t === 'UserRole') {
          const r = {}; Object.entries(row).forEach(([k, v]) => { r[k] = isBit(t, k) ? !!v : v; });
          const fd = new FormData(); fd.append('ListPermission', JSON.stringify([r]));
          res = await HOST.send('PUT', 'UserRole/Update', fd);
        } else if (action === 'Delete') res = await HOST.send('DELETE', `${c}/Delete?id=${encodeURIComponent(row.Id)}`);
        else res = await HOST.send(action === 'Insert' ? 'POST' : 'PUT', `${c}/${action}`, toForm(t, row));
        const fail = failOf(res);
        if (fail) toast(`<b>API ${c}/${action}</b> từ chối: ${UTIL.esc(fail)}`, 'err');
      } catch (e) {
        toast(`<b>Lỗi API ${c}/${action}</b> ${UTIL.esc(HOST.errorText(e))}`, 'err');
      }
      refetchSoon(t);
    });
    return writeQueue;
  }

  // ---------- MA-1 (D-63): quy tắc mã + loại khách hàng ----------
  // Danh mục loại khách hàng (D-63 f) – chỉ 2 giá trị; giá trị cũ (HOSPITAL…) hiện nguyên văn tới khi chạy script MA-1.4.
  CAT.status = CAT.status || {};
  CAT.status['Customer.CustomerType'] = { codes: ['BUSINESS', 'INDIVIDUAL'], vi: ['Doanh nghiệp', 'Cá nhân'], src: 'D-63', conf: 'D-63 f' };
  // UI-5.3 (D-63 r): danh mục trường khách hàng – lưu MÃ, hiện tiếng Việt. Bản sao của CustomerCatalogs.cs (máy chủ) – sửa cả hai chỗ;
  // chế độ API: form lấy danh mục từ Customer/GetFormOptions (máy chủ là nguồn chuẩn). plain = ô chọn chỉ hiện chữ tiếng Việt (không kèm mã).
  Object.assign(CAT.status, {
    'Customer.Industry': { codes: ['HOSPITAL', 'FACTORY', 'CONSTRUCTION', 'SCHOOL', 'OFFICE', 'OTHER'], vi: ['Bệnh viện', 'Nhà máy', 'Công trường', 'Trường học', 'Văn phòng', 'Khác'], src: 'D-63 r', plain: true },
    'Customer.CompanySize': { codes: ['LT200', '200_500', '500_1000', 'GT1000'], vi: ['Dưới 200 suất / ngày', '200 – 500 suất / ngày', '500 – 1.000 suất / ngày', 'Trên 1.000 suất / ngày'], src: 'D-63 r', plain: true },
    'Customer.Gender': { codes: ['MALE', 'FEMALE', 'OTHER'], vi: ['Nam', 'Nữ', 'Khác'], src: 'D-63 r', plain: true },
    'Customer.Source': { codes: ['REFERRAL', 'TENDER', 'SELF', 'OTHER'], vi: ['Giới thiệu', 'Đấu thầu', 'Tự tìm', 'Khác'], src: 'D-63 r', plain: true },
  });
  // Quy tắc cột mã: api/Common/GetCodeRules → { 'Table.Column': { group: G1|G2|G3, prefix, pattern } }.
  // Chế độ DEMO / chưa tải xong → dùng bảng tối thiểu của D-63 để form vẫn khóa đúng ô Mã danh mục G1.
  const CODE_RULES_FALLBACK = {
    'Customer.Code': 'KHB / KHC', 'Supplier.Code': 'NC', 'Ingredient.Code': 'NL', 'Dishe.Code': 'MA', 'Warehouse.Code': 'KO', 'Vehicle.Code': 'XE',
    'Employee.Code': 'NV', 'Employee.EmployeeCode': 'NV', 'CustomerDeliveryLocation.Code': 'DP', 'PricePolicie.Code': 'BG', 'Menu.Code': 'NU',
  };
  const codeRules = {};
  Object.entries(CODE_RULES_FALLBACK).forEach(([k, p]) => { codeRules[k] = { group: 'G1', prefix: p }; });
  let codeRulesLoaded = null;
  // Lỗi UAT 2026-11-21 (rà soát danh mục): cột mã danh mục tham chiếu lấy từ ReferenceLists (MetaData/GetReferenceLists – máy chủ trả kèm
  // listColumn "Thực thể.Cột" = ReferenceCatalogs, cùng nguồn với kiểm ở máy chủ). Gắn CAT.status '<Bảng>.<Cột>' (plain) → form chung vẽ ô chọn,
  // giá trị cũ ngoài danh mục hiện "(giá trị cũ)". Form riêng dùng Store.refList(tên danh mục).
  const REF_LISTS = {}, REF_COLS = new Set();
  let refListsLoaded = null;
  function loadRefLists() {
    if (refListsLoaded || mode !== 'api' || !HOST) return refListsLoaded || Promise.resolve();
    const tableOf = {}; Object.entries(CLASS).forEach(([t, c]) => { tableOf[c] = t; });
    refListsLoaded = HOST.get('MetaData/GetReferenceLists').then(res => {
      if (typeof res === 'string' || failOf(res)) { refListsLoaded = null; return; }
      listOf(res).forEach(l => {
        const items = l.listItem || [];
        if (!l.name || !items.length) return;
        REF_LISTS[l.name] = items.map(i => ({ code: i.code, name: i.label || i.code }));
        (l.listColumn || []).forEach(key => {
          const [ent, col] = key.split('.'), t = tableOf[ent] || ent, k = t + '.' + col;
          CAT.status[k] = Object.assign({}, CAT.status[k] || {}, { codes: items.map(i => i.code), vi: items.map(i => i.label || i.code), src: 'ReferenceLists:' + l.name, plain: true });
          REF_COLS.add(k);
        });
      });
    }).catch(e => { refListsLoaded = null; console.warn('[DELICARE] Không tải được danh mục tham chiếu', e); });
    return refListsLoaded;
  }
  function loadCodeRules() {
    if (codeRulesLoaded || mode !== 'api' || !HOST) return codeRulesLoaded || Promise.resolve();
    codeRulesLoaded = HOST.get('Common/GetCodeRules').then(res => {
      if (typeof res === 'string' || failOf(res)) { codeRulesLoaded = null; return; }   // chưa đăng nhập / lỗi → lần sau thử lại
      listOf(res).forEach(r => { codeRules[r.table + '.' + r.column] = { group: r.group, prefix: r.prefix, pattern: r.pattern, catalog: r.catalog }; });
    }).catch(e => { codeRulesLoaded = null; console.warn('[DELICARE] Không tải được quy tắc mã', e); });
    return codeRulesLoaded;
  }
  // G2: chữ hoa không dấu, chỉ A–Z 0–9 - _ (giống CodeRules.NormalizeUserCode ở máy chủ).
  const userCode = v => String(v || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toUpperCase().replace(/[^A-Z0-9_-]/g, '');

  // UI-6: trang chi tiết <screen>-detail dùng quyền màn gốc – thêm qua Store.permAlias (modules/detail-page.js).
  const qInflight = {}; // PERF-1: GET đang chạy theo url (Store.query)
  const DASH_TABS = ['kpi-daily', 'cost-meal', 'dash-pl']; // UI-6.52 / RPT-1: mục quyền các tab của Bảng điều hành
  const BRIEF_TABS = ['ai-tasks' /* AI-28.9b: Giao xử lý câu hỏi trợ lý – mục quyền, không mở màn */, 'ai-ban-tin-sang', 'ai-ban-tin-chieu', 'ai-ban-tin-kho', 'ai-ban-tin-bep', 'ai-ban-tin-kd'];
  const AGENT_TABS = ['ai-flow', 'ai-agent-log', 'ai-schedule', 'ai-cost', 'ai-bao-cao-ngay']; // AI-21 → AI-28.9b (D-215 g): mục quyền các tab của Vận hành trợ lý (tab Giao việc bỏ; Trợ lý ai-bot-tro-ly là màn riêng)
  // MENU-TAB (anh 2026-11-28): mục quyền là TAB của 1 màn (không phải menu) – màn quản trị (phân quyền, xem trước menu, cây menu) hiện lồng dưới màn cha.
  // Khớp máy chủ MenuTabs.ParentOf (đếm số màn, tìm kiếm toàn cục).
  const TAB_OF = {};
  DASH_TABS.concat(['kpi-monthly']).forEach(t => TAB_OF[t] = 'dash-exec');
  AGENT_TABS.forEach(t => TAB_OF[t] = 'ai-agents');
  // AI-25.4 (D-143): mục quyền nhận bản tin – hiện dưới Trung tâm Agent ở màn phân quyền; KHÔNG nằm trong AGENT_TABS (không mở quyền vào Trung tâm Agent).
  BRIEF_TABS.forEach(t => TAB_OF[t] = 'ai-agents');
  const KHO_DOC_TABS = ['scm-gr', 'scm-issue', 'scm-transfer', 'scm-stockcount', 'scm-supplier-return', 'scm-disposal']; // KHO-4.3 (D-185 d): tab của Chứng từ kho (khớp MenuTabs)
  KHO_DOC_TABS.forEach(t => TAB_OF[t] = 'scm-docs');
  ['scm-kstore', 'scm-prep', 'scm-wh-status'].forEach(t => TAB_OF[t] = 'scm-today'); // KHO-5.5 (D-188 b): mục quyền tab / nút của Việc kho hôm nay (khớp MenuTabs)
  ['qc-checklist-result', 'qc-temperature', 'qc-cleaning', 'qc-cleaning-result'].forEach(t => TAB_OF[t] = 'qc-record'); // QA-1.5 (D-190): mục quyền tab của Ghi ATTP hôm nay (khớp MenuTabs)
  TAB_OF['qc-inspection'] = 'qc-book'; // QA-1.5: Kiểm tra hàng nhập = tab của Sổ ATTP
  TAB_OF['log-packaging-ledger'] = 'log-execution'; // GH-2 (D-198 b): quyền Khay hộp = tab của Sổ giao hàng (khớp MenuTabs)
  // MENU-6 (D-201 c, d): tab của Chốt sổ tháng / Nhật ký hệ thống / Kênh tin nhắn (khớp MenuTabs).
  const MENU6_TABS = { 'acc-period': ['acc-amis-recon', 'acc-amis-code' /* MENU-7 (D-212 h) */], 'adm-audit': ['adm-access-log', 'int-log', 'kpi-refresh'], 'int-outbound': ['int-inbound', 'int-channel', 'int-bot', 'int-identity'] };
  Object.entries(MENU6_TABS).forEach(([h, l]) => l.forEach(t => TAB_OF[t] = h));
  TAB_OF['scm-po'] = 'scm-purchase'; // MH-1.6 (D-217 c): bỏ mục Đơn mua hàng – quyền Xem đơn mua = Mua hàng chế độ chỉ xem đơn (khớp MenuTabs)
  TAB_OF['sal-portal-article'] = 'sal-portal-content'; // PORTAL-BV-1 (D-234): quyền Bài viết = tab Bài viết của Nội dung trang khách (khớp MenuTabs)
  TAB_OF['scm-supplier-material'] = 'scm-supplier'; // PM-2 (D-183 e): quyền Bảng giá NCC = tab của trang Nhà cung cấp (khớp MenuTabs)
  const idOfLink = l => String(l || '').replace(/^#\//, '').split('?')[0];
  const PERM_ALIAS = { 'crm-customer-360': 'crm-customer', 'scm-supplier-360': 'scm-supplier', 'adm-employee-360': 'adm-employee',
    // MENU-4.3 (D-75 e): bảng con không còn mục menu → quyền của màn cha (khớp máy chủ ScreenMap.ParentByClass).
    'crm-contract-meal': 'crm-contract', 'crm-order-line': 'crm-order', 'menu-recipe-line': 'menu-recipe', 'menu-menu-line': 'menu-menu',
    'scm-pr-line': 'scm-pr', 'scm-po-line': 'scm-po', 'scm-gr-line': 'scm-gr', 'scm-issue-line': 'scm-issue', 'scm-stockcount-line': 'scm-stockcount',
    'prod-plan-line': 'prod-plan', 'qc-inspection-line': 'qc-inspection', 'qc-checklist-item': 'qc-checklist', 'log-stop': 'log-route', 'log-event': 'log-execution',
    'log-complaint-history': 'log-complaint', 'wf-step': 'wf-inbox', 'wf-decision': 'wf-inbox', 'wf-item': 'wf-inbox', 'adm-person': 'adm-user',
    // UI-6.16 (D-97): mục Điểm giao hàng ẩn – điểm giao thêm / sửa ở trang Khách hàng (khớp máy chủ ScreenMap.ParentByClass).
    'crm-location': 'crm-customer',
    // UI-6.24 (D-105): Lệnh sản xuất xem trong Bảng sản xuất ngày (trang kế hoạch), Sản lượng trong Mẻ nấu, Trạm bếp là tab của Dây chuyền (khớp ScreenMap.ParentByClass).
    'prod-order': 'prod-plan', 'prod-output': 'prod-batch', 'prod-workstation': 'prod-line',
    // UI-6.27 (D-108): Giá thành chuẩn / thực tế gộp vào Giá vốn & lãi gộp (cost-meal).
    'cost-standard': 'cost-meal', 'cost-actual': 'cost-meal',
    // UI-6.28 (D-109): Chỉ số theo tháng gộp vào Chỉ số kinh doanh.
    'kpi-monthly': 'kpi-daily',
    // UI-6.29 (D-110): Kho 12 → 5 mục – Khu / Vị trí trong Kho & vị trí; Lô, Sổ kho, Định mức tồn, Chênh lệch tiêu hao trong Tồn kho; Giữ chỗ trong Xuất kho.
    'scm-zone': 'scm-warehouse', 'scm-location': 'scm-warehouse', 'scm-lot': 'scm-inv-balance', 'scm-inv-txn': 'scm-inv-balance', 'scm-inv-policy': 'scm-inv-balance',
    'scm-consumption-var': 'scm-inv-balance', 'scm-reservation': 'scm-issue',
    // UI-6.32 (D-113): Kiểm tra vệ sinh, Kiểm tra khay hộp thu hồi gộp vào Vệ sinh khay hộp.
    'qc-cleaning-result': 'qc-cleaning', 'log-return-inspection': 'qc-cleaning',
    // UI-6.34 (D-115): Kết quả đóng gói → Chia suất & đóng gói; Đơn giao hàng, Xếp hàng lên xe → Điều phối giao hàng.
    'log-packing-result': 'log-packing-order', 'log-delivery-order': 'log-route', 'log-loading': 'log-route',
    // UI-6.35 (D-116)
    'log-gps': 'log-execution', 'log-pod': 'log-execution', 'log-container-return': 'log-packaging-ledger',
    // UI-6.39 (D-120)
    'hr-swap': 'hr-leave',
    // UI-6.21 (D-102): nhóm nguyên liệu / nhóm món quản lý trong màn Nguyên liệu / Món ăn.
    'scm-ingredient-cat': 'scm-ingredient', 'menu-dish-cat': 'menu-dish',
    'scm-uom-conversion': 'scm-uom' }; // UI-6.22 (D-103)
  const NAME_FIELDS = ['DisplayName', 'Name', 'FullName', 'MetricName', 'ChannelName', 'BotName', 'ItemName', 'NameVN', 'FullNameVN', 'MealName', 'FileName', 'UserName'];
  const NO_FIELDS = ['OrderNumber', 'ContractNumber', 'RequestNumber', 'PurchaseOrderNumber', 'ReceiptNumber', 'LotNumber', 'IssueNumber', 'CountNumber', 'PlanNumber', 'ProductionOrderNumber', 'BatchNumber', 'PackingOrderNumber', 'DeliveryNumber', 'RouteNo', 'InspectionNumber', 'CleaningBatchNumber', 'TransactionNumber', 'RequirementNo', 'RequestNo', 'ComplaintNo', 'LicensePlate', 'VersionCode', 'MetricCode', 'BotCode', 'ChannelCode', 'Code', 'ItemCode', 'IdempotencyKey', 'JobCode'];
  const today = () => { const d = new Date(); return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0'); };
  const Store = {
    schema: S, cat: CAT, data, idx, colmeta: COLMETA, rel: REL, relIn: REL_IN, dep: DEP, unres: UNRES, AUDIT,
    user: { id: null, group: 'Quản trị hệ thống' },
    ctx: { branch: null, date: mode === 'api' ? today() : '2026-11-14' },
    // ---- Nguồn dữ liệu ----
    get mode() { return mode; },
    setMode(m) { try { localStorage.setItem(MODE_KEY, m); } catch (e) { /* bỏ qua */ } location.reload(); },
    hasHost: !!HOST,
    srcOf(t) { return src[t] || 'demo'; },
    errorOf(t) { return errMsg[t] || ''; },
    controllerOf: ctrlOf,
    pendingCount() { return Object.values(src).filter(s => s === 'pending').length; },
    touched,
    onLoaded(fn) { listeners.push(fn); },
    // ---- Backend đang nối có API của bảng này không ----
    // missing: route không tồn tại (404) → coi như chưa có chức năng, giao diện ẩn menu. broken: gọi được nhưng lỗi (500…).
    isMissing(t) { return !!missing[t]; },
    isBroken(t) { return !!missing[t] || src[t] === 'error'; },
    // Dò nhanh lúc mở app: gọi <Controller>/GetById với Id rỗng (không tải dữ liệu). 404 = backend chưa có controller này.
    probe(tables) {
      if (mode !== 'api' || !HOST) return Promise.resolve();
      const list = [...new Set(tables)].filter(t => S.tables[t] && isApi(t) && !NO_PROBE.has(t) && !probed[t]);
      list.forEach(t => { probed[t] = true; });
      // Tối đa 3 lượt dò cùng lúc: trình duyệt chỉ mở ~6 kết nối / máy chủ – dò ~100 bảng một lượt làm dữ liệu
      // của màn đang xem (và màn người dùng bấm sang) phải xếp hàng chờ.
      const one = t => HOST.get(`${ctrlOf(t)}/GetById?id=${EMPTY_GUID}`).then(() => { }, e => {
        if (e && e.status === 404) { missing[t] = true; delete stale[t]; setRows(t, []); src[t] = 'error'; errMsg[t] = HOST.errorText(e); }
      });
      let i = 0;
      const worker = () => (i < list.length ? one(list[i++]).then(worker) : Promise.resolve());
      return Promise.all([worker(), worker(), worker()]);
    },
    ensure(t) {
      if (!S.tables[t]) return Promise.resolve();
      touched.add(t);
      if (missing[t]) { src[t] = 'error'; return Promise.resolve(); }   // backend chưa có API → không gọi lại
      if (stale[t]) { revalidate(t); return Promise.resolve(); }      // có dữ liệu đệm → dùng ngay, làm mới ở nền
      if (src[t] === 'idle') {
        src[t] = 'pending';
        inflight[t] = fetchTable(t).then(rows => { setRows(t, rows); src[t] = 'api'; delete errMsg[t]; cachePut(t, rows); })
          .catch(e => { setRows(t, []); src[t] = 'error'; errMsg[t] = HOST.errorText(e); if (e && e.status === 404) missing[t] = true; console.warn('[DELICARE] Không tải được', t, e); })
          .finally(() => { delete inflight[t]; notify(t); });
      }
      return inflight[t] || Promise.resolve();
    },
    // Tải lại các bảng từ API (sau action nghiệp vụ làm đổi nhiều bảng).
    reload(tables) {
      const list = (tables || []).filter(t => S.tables[t] && isApi(t));
      // FIX-E2E-1.5 (D-163 e, #53 / #62): chỉ tải lại bảng màn hiện tại ĐÃ ĐỌC (touched / đang có dữ liệu API). Bảng màn chưa đọc
      // (vd ApprovalRequest trong danh sách tables của action) chỉ đánh dấu cần tải mới khi có màn đọc tới – không gọi GetAllData ngầm
      // (trước đây 403 nền với vai trò không có quyền bảng đó). Bảng đang hiện bản đệm → lần đọc sau tải bản mới.
      const live = list.filter(t => touched.has(t) || src[t] === 'pending');
      list.forEach(t => {
        if (live.includes(t)) { delete stale[t]; if (src[t] !== 'pending') src[t] = 'idle'; }
        else if (src[t] === 'api') stale[t] = true;
        else if (src[t] === 'error') src[t] = 'idle';
      });
      return Promise.all(live.map(t => Store.ensure(t)));
    },
    // ---- Action nghiệp vụ (api/<Controller>/<Action>) ----
    // opt: { method = 'POST', form | json, tables: bảng tải lại khi thành công, demo: thao tác thay thế ở chế độ DEMO, quiet }
    // Luôn resolve { ok, data, message } – lỗi đã hiện toast (trừ khi quiet). Backend tự kiểm tra quy tắc và ghi các bảng liên quan.
    act(path, opt = {}) {
      if (mode !== 'api' || !HOST) { if (opt.demo) opt.demo(); return Promise.resolve({ ok: true, demo: true }); }
      const body = opt.json !== undefined ? opt.json : (opt.form ? objForm(opt.form) : undefined);
      // FIX-E2E-1.5 (#11): không hiện tên API kỹ thuật cho người dùng – ghi console để tra lỗi.
      const bad = msg => { console.warn('[DELICARE]', path, msg); if (!opt.quiet) toast(UTIL.esc(msg), 'err'); return { ok: false, message: msg }; };
      return HOST.send(opt.method || 'POST', path, body).then(res => {
        if (typeof res === 'string') return bad(res);           // JwtInterceptor nuốt 401 / 403
        // ACC-XLSX-1: giữ dữ liệu kèm lỗi nghiệp vụ (lỗi từng dòng khi tạo hàng loạt / nhập Excel) – trước đây mất, chỉ còn câu báo.
        const fail = failOf(res); if (fail) return Object.assign(bad(fail), { res, data: res && res.data !== undefined ? res.data : undefined });
        if (opt.tables) document.dispatchEvent(new CustomEvent('dc:saved', { detail: { path } })); // KHT-FIX-3: phần tổng quanh màn (thanh bước Kế hoạch tuần) tự lấy số mới
        return Store.reload(opt.tables).then(() => ({ ok: true, res, data: res && res.data !== undefined ? res.data : res }));
      }).catch(e => bad(HOST.errorText(e)));
    },
    // Đọc qua action riêng (GetDetail, GetBoard, GetHistory…). Resolve { ok, data, list, message }, không toast.
    // PERF-1: chạy cb khi không còn Store.query nào đang chờ (liên tiếp ~0,6 s) – cho lời gọi phụ, nặng (Việc của tôi) đứng sau số liệu chính của màn; tối đa 12 s.
    whenIdle(cb, maxMs) {
      const t0 = Date.now(); let calm = 0;
      const tick = () => { calm = Object.keys(qInflight).length ? 0 : calm + 1; if (calm >= 2 || Date.now() - t0 > (maxMs || 12000)) cb(); else setTimeout(tick, 300); };
      setTimeout(tick, 300);
    },
    query(path, params) {
      if (mode !== 'api' || !HOST) return Promise.resolve({ ok: false, demo: true });
      const q = qs(params), url = path + (q ? '?' + q : '');
      // PERF-1: cùng lúc nhiều khối của một màn gọi CÙNG một GET (cùng tham số) → chỉ gửi một lần; người gọi sau nhận bản sao
      // (structuredClone – không dùng chung đối tượng, một khối sửa dữ liệu không ảnh hưởng khối khác). Xong là bỏ khỏi danh sách: lần gọi sau vẫn lấy mới.
      const own = qInflight[url];
      if (own) return own.then(r => (typeof structuredClone === 'function' ? structuredClone(r) : JSON.parse(JSON.stringify(r))));
      const p = HOST.get(url).then(res => {
        if (typeof res === 'string') return { ok: false, message: res };
        const fail = failOf(res); if (fail) return { ok: false, message: fail };
        return { ok: true, res, data: res && res.data, list: listOf(res) };
      }).catch(e => ({ ok: false, message: HOST.errorText(e) }));
      // Thứ tự callback trên p: (1) bỏ khỏi danh sách, (2) người gọi đầu nhận qua một nhịp .then → bản sao của người gọi sau (gắn thẳng trên p)
      // luôn chụp dữ liệu TRƯỚC khi người gọi đầu kịp sửa.
      qInflight[url] = p; p.then(() => { if (qInflight[url] === p) delete qInflight[url]; });
      return p.then(r => r);
    },
    // Tải tệp: in phiếu (<Controller>/Print?id=…), xuất danh sách (Common/ExportList…), in hàng loạt (Common/PrintBatch + json).
    download(path, params, json, opts) { // opts.print: PDF mở thẳng hộp thoại in (tem lô), không lưu tệp
      if (mode !== 'api' || !HOST) { toast('Chế độ DEMO không có tệp in / xuất – chuyển sang dữ liệu API.', 'warn'); return Promise.resolve({ ok: false, demo: true }); }
      const q = qs(params);
      return HOST.download(path + (q ? '?' + q : ''), json, opts).then(r => { if (!r.ok) toast(UTIL.esc(r.message || 'Không tải được tệp'), 'err'); return r; })
        .catch(e => { const m = HOST.errorText(e); toast(UTIL.esc(m), 'err'); return { ok: false, message: m }; });
    },
    /** KB-VIEW-1: tệp → Blob kèm token (ảnh trong tài liệu kho); DEMO / lỗi / từ chối → null (không báo lỗi). */
    blob(path, params) { if (mode !== 'api' || !HOST || !HOST.blob) return Promise.resolve(null); const q = qs(params); return HOST.blob(path + (q ? '?' + q : '')); },
    get isLive() { return mode === 'api' && !!HOST; },
    // ---- MA-1 (D-63): quy tắc mã ----
    loadCodeRules,
    loadRefLists,
    loadMealTypes: loadRefLists,
    /** Danh mục tham chiếu (ReferenceLists) theo tên – [{ code, name }]; rỗng khi chưa tải / chế độ DEMO. */
    refList(name) { return REF_LISTS[name] || []; },
    /** Cột '<Bảng>.<Cột>' lấy giá trị từ ReferenceLists (form chung vẽ lại ô khi danh mục tải xong). */
    isRefCol(t, col) { return REF_COLS.has(t + '.' + col); },
    mealTypes() { return REF_LISTS.MealType || []; },
    codeRule(t, col) { return codeRules[t + '.' + col] || null; },
    userCode,
    // ---- MA-1.8: ghi CHỜ API (form chung) – chỉ báo thành công khi máy chủ xác nhận ----
    // Resolve { ok, message, row }: ok = API trả 200 (message = thông báo máy chủ, có mã mới); lỗi → giữ form, hiện message tại chỗ.
    // Cột mã nhóm G1 không gửi (máy chủ sinh). Chế độ DEMO: ghi bộ nhớ như cũ.
    save(t, action, row) {
      if (!isApi(t) || !HOST) {
        const saved = action === 'Update' ? Store.update(t, row.Id, row) : Store.add(t, row);
        return Promise.resolve({ ok: true, row: saved, demo: true });
      }
      const body = Object.assign({}, row);
      if (action === 'Insert') delete body.Id;
      Object.keys(body).forEach(k => { const r = codeRules[t + '.' + k]; if (r && r.group === 'G1') delete body[k]; });
      const c = ctrlOf(t);
      const run = () => HOST.send(action === 'Insert' ? 'POST' : 'PUT', `${c}/${action}`, toForm(t, body)).then(res => {
        if (typeof res === 'string') return { ok: false, message: res };   // JwtInterceptor nuốt 401 / 403
        const fail = failOf(res); if (fail) return { ok: false, message: fail };
        return Store.reload([t]).then(() => ({ ok: true, message: res && res.responseMessage, row: action === 'Update' ? idx[t][row.Id] : null }));
      }).catch(e => ({ ok: false, message: HOST.errorText(e) }));
      const p = writeQueue.then(run);
      writeQueue = p.then(() => { }, () => { });
      return p;
    },
    idle() { const p = Object.values(inflight); return p.length ? Promise.all(p).then(() => Store.idle()) : Promise.resolve(); },
    // ---- Đọc ----
    rows(t, withDeleted) { Store.ensure(t); return (data[t] || []).filter(r => withDeleted || !r.IsDeleted); },
    // PERF-1 đợt 3: đổi 1 bản ghi API (camelCase) sang dòng bảng như Store.rows – cho màn tự tải danh sách lọc theo kỳ thay vì cả bảng.
    fromApi(t, obj) { return S.tables[t] ? fromApi(t, obj) : obj; },
    get(t, id) { Store.ensure(t); return idx[t] && idx[t][id]; },
    where(t, fn) { return Store.rows(t).filter(fn); },
    by(t, col, val) { return Store.rows(t).filter(r => r[col] === val); },
    one(t, col, val) { return Store.rows(t).find(r => r[col] === val); },
    target(t, col) { const r = REL[t + '.' + col]; return r ? r.dst : null; },
    isDeprecated(t, col) { return !!DEP[t + '.' + col]; },
    noOf(t, row) { if (!row) return ''; for (const f of NO_FIELDS) if (row[f] && COLMETA[t][f]) return row[f]; return ''; },
    nameOf(t, row) { if (!row) return ''; for (const f of NAME_FIELDS) if (row[f] && COLMETA[t][f]) return row[f]; return ''; },
    label(t, rowOrId) {
      const row = typeof rowOrId === 'string' || typeof rowOrId === 'number' ? Store.get(t, rowOrId) : rowOrId;
      if (!row) return rowOrId ? (src[t] === 'api' ? '(đã xóa)' : src[t] === 'pending' || src[t] === 'idle' ? '…' : '–') : '';
      const nm = Store.nameOf(t, row), no = Store.noOf(t, row);
      if (t === 'Employee') return (row.FullName || '') + (row.Code ? ' · ' + row.Code : '');
      if (t === 'Person') return row.FullName || String(row.Id).slice(0, 8);
      if (t === 'User') { const p = row.PersonId && Store.get('Person', row.PersonId); return (p && p.FullName ? p.FullName : row.UserName) + ' (' + row.UserName + ')'; }
      if (t === 'Recipe') { const d = Store.get('Dishe', row.DishId); return (d ? d.Name : '') + ' · V' + row.VersionNo; }
      if (t === 'MaterialLot') { const i = Store.get('Ingredient', row.IngredientId); return row.LotNumber + (i ? ' · ' + i.Name : ''); }
      if (t === 'ShiftAssignment') { const e = Store.get('Employee', row.EmployeeId), s = Store.get('Shift', row.ShiftId); return (e ? e.FullName : '') + ' · ' + (s ? s.Code : '') + ' · ' + UTIL.date(row.WorkDate); }
      if (nm && no && nm !== no) return nm.length > 46 ? no : nm;
      return nm || no || ('#' + String(row.Id).slice(0, 8));
    },
    statusCol(t) { const m = COLMETA[t] || {}; for (const c of ['Status', 'RequestStatus', 'ComplaintStatus', 'IssueStatus', 'StopStatus', 'AssignmentStatus', 'DecisionStatus', 'ProcessingStatus', 'MessageStatus', 'ChannelStatus', 'BotStatus', 'IdentityStatus', 'RunStatus', 'LogStatus', 'QcStatus', 'Result', 'InspectionResult', 'ResultCode']) if (m[c]) return c; return null; },
    statusDef(t, col) { return CAT.status[t + '.' + col] || null; },
    log: [],
    // Nhật ký thao tác hiển thị ngay trên giao diện. Ở chế độ API, backend tự ghi AuditChange thật.
    audit(t, id, action, changes) {
      const now = new Date();
      const row = { Id: 'audit-' + Date.now() + '-' + Math.random().toString(16).slice(2, 6), IdChange: id, Action: action, EntityName: t, Changes: JSON.stringify({ summary: changes, by: Store.user.group, demo: mode !== 'api' }), CreatedDate: UTIL.iso(now), CreatedBy: Store.user.id, IsDeleted: 0 };
      data.AuditChange.unshift(row); idx.AuditChange[row.Id] = row;
    },
    // ---- Ghi: cập nhật ngay trên giao diện, gửi API nếu bảng có API, rồi tải lại bảng từ server ----
    add(t, row) {
      row.Id = row.Id || UTIL.uuid();
      if (COLMETA[t].CreatedDate) row.CreatedDate = UTIL.iso(new Date());
      if (COLMETA[t].CreatedBy) row.CreatedBy = Store.user.id;
      if (COLMETA[t].IsDeleted) row.IsDeleted = 0;
      Object.entries(COLMETA[t]).forEach(([c, m]) => { if (row[c] === undefined && m.def) { const v = UTIL.defVal(m.def); if (v !== null) row[c] = v; } });
      data[t].unshift(row); idx[t][row.Id] = row;
      Store.audit(t, row.Id, 'INSERT', 'Tạo mới ' + (Store.label(t, row) || ''));
      if (isApi(t)) write(t, 'Insert', row);
      return row;
    },
    update(t, id, patch, note) {
      const row = idx[t][id]; if (!row) return null;
      const ch = [];
      Object.entries(patch).forEach(([k, v]) => { if (row[k] !== v) { ch.push(k + ': ' + (row[k] ?? '∅') + ' → ' + (v ?? '∅')); row[k] = v; } });
      if (COLMETA[t].ModifiedDate) row.ModifiedDate = UTIL.iso(new Date());
      if (COLMETA[t].ModifiedBy) row.ModifiedBy = Store.user.id;
      if (ch.length) {
        Store.audit(t, id, 'UPDATE', (note ? note + ' · ' : '') + ch.join('; '));
        if (isApi(t)) write(t, 'Update', row);
      }
      return row;
    },
    remove(t, id) {
      const row = idx[t][id]; if (!row) return;
      if (COLMETA[t].IsDeleted) {
        row.IsDeleted = 1; if (COLMETA[t].DeletedDate) row.DeletedDate = UTIL.iso(new Date());
        if (COLMETA[t].DeletedBy) row.DeletedBy = Store.user.id; else if (COLMETA[t].DeleteddBy) row.DeleteddBy = Store.user.id;
        Store.audit(t, id, 'SOFT_DELETE', 'IsDeleted = 1');
      } else { data[t] = data[t].filter(r => r !== row); delete idx[t][id]; Store.audit(t, id, 'DELETE', 'Xóa (bảng không có IsDeleted)'); }
      if (isApi(t)) write(t, 'Delete', row);
    },
    reset() { load(true); Store.audit('System', 'reset', 'RESET', mode === 'api' ? 'Tải lại dữ liệu từ API' : 'Khôi phục dữ liệu demo'); notify(null); },
    // Phân quyền theo UserRole × ObjectMenu (MetaLink = '#/screen-id')
    permAlias(alias, screen) { PERM_ALIAS[alias] = screen; },
    /** MENU-TAB: màn cha nếu id / MetaLink là tab của màn khác (dash-exec, ai-agents), ngược lại null. */
    tabOf(idOrLink) { return TAB_OF[idOfLink(idOrLink)] || null; },
    /** MENU-7 (D-212 d): màn chủ của một tab / màn gộp (để thanh bên mở đúng nhóm khi đang xem tab con). */
    hostOf(idOrLink) { const id = idOfLink(idOrLink); return TAB_OF[id] || PERM_ALIAS[id] || null; },
    /** MENU-TAB: xếp lại danh sách mục menu – tab đứng ngay sau màn cha (đánh dấu _tab = id màn cha); tab không có màn cha trong danh sách giữ chỗ cũ. */
    nestTabs(list, linkOf) {
      const id = x => idOfLink(linkOf(x)), tabs = list.filter(x => TAB_OF[id(x)]), out = [];
      list.filter(x => !TAB_OF[id(x)]).forEach(x => { out.push(x); tabs.filter(t => TAB_OF[id(t)] === id(x)).forEach(t => out.push(Object.assign(t, { _tab: id(x) }))); });
      tabs.filter(t => !out.includes(t)).forEach(t => out.push(Object.assign(t, { _tab: TAB_OF[id(t)] })));
      return out;
    },
    perm(screen) {
      // Màn con không có mục menu riêng → dùng quyền của màn cha (UI-2: crm-customer-360 = quyền crm-customer).
      // PKG-FEE: bí danh nhiều tầng – trang chi tiết của màn con ẩn (scm-lot-detail → scm-lot → scm-inv-balance; prod-order-detail → prod-order → prod-plan).
      for (let i = 0; i < 5 && PERM_ALIAS[screen]; i++) screen = PERM_ALIAS[screen];
      if (HOST && mode === 'api') {
        const hp = HOST.perm(screen);
        // MENU-5 (D-79): Hộp phê duyệt chung (#/wf-inbox) chỉ CEO / CEO-PMO / COO / FIN-IT được Xem; người có quyền Duyệt một mục "Phê duyệt › …"
        // vẫn vào màn (chỉ thấy yêu cầu chờ mình duyệt – modules/hr.js approverInbox).
        if (screen === 'wf-inbox' && !hp.access && (HOST.menu || []).some(g => g.items.some(i => /^wf-inbox\?type=/.test(i.link) && i.link !== 'wf-inbox?type=wf-inbox' && HOST.perm(i.link).edit === true))) return { access: true, approverOnly: true };
        // APR-1.1: người đã gửi yêu cầu (không có quyền duyệt) vẫn vào màn Phê duyệt – tab "Tôi đã gửi" (modules/hr.js đặt DC_APR_SENT sau GetMySent).
        if (screen === 'wf-inbox' && !hp.access && window.DC_APR_SENT) return { access: true, approverOnly: true };
        // AI-21 (D-138 b): Trung tâm Agent – không có quyền Tổng quan (ai-agents) nhưng có quyền Xem 1 tab (Giao việc, Luồng, Nhật ký, Lịch, Chi phí) → vào màn, chỉ thấy tab đó + Chat.
        // UI-6.52 (D-139): Bảng điều hành – không có quyền tab Tổng quan nhưng có quyền Chỉ số / Giá vốn / Kết quả kinh doanh → vào màn, chỉ thấy tab đó.
        if (screen === 'dash-exec' && !hp.access && DASH_TABS.some(s => HOST.perm(s).access)) return { access: true, tabsOnly: true };
        if (screen === 'ai-agents' && !hp.access && AGENT_TABS.some(s => HOST.perm(s).access)) return { access: true, tabsOnly: true };
        // SX-1.4 (D-191): Mẻ nấu / Hao hụt ẩn menu (listMenu không có dòng) nhưng giữ quyền ở máy chủ → Xem = Sổ sản xuất hoặc Bếp hôm nay; Thêm / Sửa = Bếp hôm nay.
        if ((screen === 'prod-batch' || screen === 'prod-waste') && !hp.access) {
          const bk = HOST.perm('prod-book'), kt = HOST.perm('prod-kitchen-today');
          return { access: !!(bk.access || kt.access), add: kt.add === true, edit: kt.edit === true, del: false, exp: bk.exp === true, print: bk.print === true, imp: false };
        }
        // MENU-6 (D-201 c, d, f): có quyền tab nhưng không có quyền mục chủ (vd Liên kết chat của Nhân sự) → vào màn chủ bằng link, chỉ thấy tab đó (menu không hiện mục chủ).
        if (MENU6_TABS[screen] && !hp.access && MENU6_TABS[screen].some(s => HOST.perm(s).access)) return { access: true, tabsOnly: true };
        // MENU-6 (D-201 h): tab Chia suất của Sổ sản xuất theo quyền Chia suất & đóng gói / Sổ giao hàng (PackingOrder/GetList) – vai không có Sổ sản xuất chỉ thấy tab đó.
        if (screen === 'prod-book' && !hp.access && (HOST.perm('log-packing-order').access || HOST.perm('log-execution').access)) return { access: true, tabsOnly: true };
        if (screen === 'scm-docs' && !hp.access && KHO_DOC_TABS.some(s => HOST.perm(s).access)) return { access: true, tabsOnly: true };
        // MH-1.6 (D-217 c): không có quyền Mua hàng nhưng có Xem đơn mua (scm-po) → vào Mua hàng chế độ chỉ xem đơn mua (không lập / gửi / duyệt).
        if (screen === 'scm-purchase' && !hp.access && HOST.perm('scm-po').access) return { access: true, poOnly: true, add: false, edit: false, del: false, exp: HOST.perm('scm-po').exp === true, print: HOST.perm('scm-po').print === true, imp: false }; // KHO-4.3: thiếu dòng quyền mục mới vẫn vào được khi có Xem 1 loại
        // PORTAL-BV-1 (D-234 b): không có quyền Nội dung trang khách nhưng có Xem bài viết → vào màn, chỉ thấy tab Bài viết (5 phần kia giữ nguyên người được sửa).
        if (screen === 'sal-portal-content' && !hp.access && HOST.perm('sal-portal-article').access) return Object.assign({}, HOST.perm('sal-portal-article'), { articleOnly: true });
        return hp;
      }
      const g = Store.one('UserGroup', 'Name', Store.user.group);
      const om = Store.rows('ObjectMenu').find(o => o.MetaLink === '#/' + screen);
      if (!g) return { access: true, add: true, edit: true, del: true, exp: true };
      if (!om) return { access: true, add: Store.user.group === 'Quản trị hệ thống', edit: Store.user.group === 'Quản trị hệ thống', del: false, exp: true };
      const ur = Store.rows('UserRole').find(u => u.UserGroupId === g.Id && u.ObjectMenuId === om.Id);
      if (!ur) return { access: false };
      return { access: !!ur.AllowAccess, add: !!ur.AllowAdd, edit: !!ur.AllowEdit, del: !!ur.AllowDelete, exp: !!ur.AllowExport, print: !!ur.AllowPrint, imp: !!ur.AllowImport, ur };
    },
    // UG-1 C-16: quyền Duyệt màn (giống máy chủ PermissionAction.Approve): mục menu wf-inbox?type=<màn> có Xem + Sửa; quản trị luôn có.
    canApprove(screen) {
      if (!(HOST && mode === 'api')) return true;
      if (HOST.user && HOST.user.isAdmin) return true;
      const p = HOST.perm('wf-inbox?type=' + screen);
      return p.access === true && p.edit === true;
    },
    branchOk(row, col) { return !Store.ctx.branch || !row[col] || row[col] === Store.ctx.branch; }
  };
  // FIX-E2E-1.5 (#66): mật khẩu tạm → máy chủ chặn mọi API khác tới khi đổi mật khẩu; không tải danh mục nền (tránh 403 hàng loạt).
  const mustChangePassword = !!(HOST && HOST.user && HOST.user.mustChangePassword);
  if (!mustChangePassword) { loadRefLists(); loadCodeRules(); }   // MA-1: DC_HOST gán sau khi đăng nhập (delicare-shell) → tải quy tắc mã ngay
  // UG-1 C-10: chế độ thật – danh mục trạng thái lấy từ máy chủ (MetaData/GetStatuses = theo các lớp *Status.cs), đè lên data/catalog.js
  // (giữ màu / luồng sẵn có của mục cũ). Tải xong vẽ lại màn đang mở để nhãn trạng thái khớp máy chủ.
  if (mode === 'api' && HOST && !mustChangePassword) {
    HOST.get('MetaData/GetStatuses').then(res => {
      if (typeof res === 'string' || failOf(res)) return;
      listOf(res).forEach(x => {
        const items = x.listItem || [];
        if (!x.key || !items.length) return;
        CAT.status[x.key] = Object.assign({}, CAT.status[x.key] || {}, { codes: items.map(i => i.code), vi: items.map(i => i.label || i.code), src: x.source || 'API' });
      });
      if (window.APP && APP.refresh && document.getElementById('content')) APP.refresh();
    }).catch(e => console.warn('[DELICARE] Không tải được danh mục trạng thái', e));
  }
  window.Store = Store;
})();
