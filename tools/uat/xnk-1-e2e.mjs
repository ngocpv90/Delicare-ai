// XNK-1.8 (D-218): đóng vai 10 kịch bản nhập kho / xuất kho theo ca trên DB dev – mỗi bước bằng đúng tài khoản vai (uat.*), qua đúng API giao diện gọi.
//   node tools/uat/xnk-1-e2e.mjs [--base http://localhost:5125] [--fe http://localhost:4200] [--day YYYY-MM-DD] [--out <thư mục>] [--merged A,B,C|all] [--only 1,6,8] [--yes]
//     --base   gốc API (mặc định UAT_API hoặc http://localhost:5125)
//     --fe     có thì chụp ảnh màn chính của từng vai (1366 + 390) bằng Chrome headless (tools/uat/browser.mjs)
//     --day    ngày ăn có kế hoạch sản xuất ĐÃ PHÁT HÀNH để thử (mặc định ngày mai). Dữ liệu thử ghi chú "[DEMO] XD …"; nên dùng ngày chưa ai dùng
//              (2027-04-22 trở đi – chuẩn bị đơn + kế hoạch cho ngày đó trước, xem docs/uat-e2e/2026-12-23/XNK-1.md §0).
//     --merged làn đã gộp (A xuất kho, B bếp nhận, C nhập kho). Bước phụ thuộc làn chưa gộp → "CHỜ" (pending), không tính lỗi.
//              Làn B tự dò: KitchenReceiveShift còn trả "Tính năng chưa được nâng cấp" → B chưa gộp.
//     --yes    chạy thật (ghi chứng từ [DEMO] XD lên DB dev). Không có = chỉ kiểm đăng nhập, quyền đọc, dữ liệu ngày thử (không ghi).
// Vai: NV kho uat.ops-wh · Quản lý kho uat.ops-scm-head · NV bếp uat.ops-kit · Bếp trưởng uat.ops-kit-head · Kinh doanh (mua hàng) uat.sal-sales /
//      Trưởng KD uat.sal-head · CEO uat.ceo · QA uat.qa. Nhóm Kế hoạch (OPS-PLAN) đã ngừng (D-202) – kế hoạch do KD phát hành, COO duyệt.
// Mật khẩu: biến UAT_PASSWORD (trống → tools/uat/uat.local.env, KHÔNG commit). Không in mật khẩu. Tự chặn Production (/health).
// Kết quả: <out>/ket-qua.json + <out>/ket-qua.md (bảng dán vào biên bản docs/uat-e2e/2026-12-23/XNK-1.md).
// Không xóa / sửa dữ liệu của người khác: chỉ tạo chứng từ mới (phiếu mua, phiếu nhận, phiếu xuất thêm) gắn "[DEMO] XD" và thao tác trên chính chứng từ đó,
// trừ bước bếp nhận cả ca / ghi sổ ca (thao tác trên phiếu ca của ngày thử – vì vậy dùng ngày riêng).
import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import { execFileSync } from 'node:child_process';
import './local-env.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 && process.argv[i + 1] && !process.argv[i + 1].startsWith('--') ? process.argv[i + 1] : d; };
process.env.UAT_API = arg('--base', process.env.UAT_API || 'http://localhost:5125');
const L = await import('./lib.mjs');
const { guard, token, client, ok, list, today, addDays } = L;
const APPLY = process.argv.includes('--yes');
const DAY = arg('--day', addDays(today(), 1));
const FE = arg('--fe', null);
const OUT = arg('--out', `docs/uat-e2e/2026-12-23/XNK-1/${DAY}`);
const MERGED = new Set(String(arg('--merged', '')).toUpperCase().split(',').filter(Boolean).flatMap(x => (x === 'ALL' ? ['A', 'B', 'C', 'D'] : [x])));
const ONLY = String(arg('--only', '')).split(',').filter(Boolean);
const run = k => !ONLY.length || ONLY.includes(String(k));
const TAG = '[DEMO] XD XNK-1';
const NOT_UPGRADED = 'Tính năng chưa được nâng cấp';

await guard();
const PASS = process.env.UAT_PASSWORD;
if (!PASS) { console.error('Thiếu UAT_PASSWORD (đặt biến hoặc tools/uat/uat.local.env)'); process.exit(2); }

// ------------------------------------------------------------------ vai
const U = { wh: 'uat.ops-wh', scm: 'uat.ops-scm-head', kit: 'uat.ops-kit', kith: 'uat.ops-kit-head', sal: 'uat.sal-sales', salh: 'uat.sal-head', ceo: 'uat.ceo', qa: 'uat.qa' };
const C = {};
for (const [k, u] of Object.entries(U)) {
  const t = await token(u, PASS);
  C[k] = t ? Object.assign(client(t), { user: u }) : null;
}

// ------------------------------------------------------------------ ghi kết quả
const rows = [];
let cur = '';
const RES = { ok: 'ĐẠT', bad: 'LỖI', wait: 'CHỜ', skip: 'BỎ QUA' };
function step(role, what, expect, actual, res, lane = '') {
  rows.push({ sc: cur, no: rows.filter(r => r.sc === cur).length + 1, role: U[role] || role, what, expect, actual: String(actual ?? ''), result: res, lane });
  const icon = { [RES.ok]: '✓', [RES.bad]: '✗', [RES.wait]: '…', [RES.skip]: '–' }[res];
  console.log(`  ${icon} [${U[role] || role}] ${what} → ${res}${lane ? ' (làn ' + lane + ')' : ''}: ${String(actual ?? '').slice(0, 200)}`);
}
const check = (role, what, expect, actual, pass, lane = '') => step(role, what, expect, actual, pass ? RES.ok : RES.bad, lane);
/** Bước phụ thuộc làn chưa gộp → CHỜ. Trả true = làn đã có, chạy tiếp. */
const ready = lane => MERGED.has(lane);
const pending = (role, what, expect, lane, why = '') => step(role, what, expect, why || `chờ gộp làn ${lane} (chạy lại với --merged ${lane})`, RES.wait, lane);
const skip = (role, what, expect, why) => step(role, what, expect, why, RES.skip);
const scenario = (k, title) => { cur = `${k}`; console.log(`\n${k}. ${title}`); return run(k); };
const msg = r => (r && (r.responseMessage || r.message)) || JSON.stringify(r || {}).slice(0, 160);
const n3 = v => Math.round(Number(v || 0) * 1000) / 1000;
const nowVn = () => new Date(Date.now() + 7 * 3600e3).toISOString().slice(0, 19);
const actorOf = (steps, code) => ((steps || []).find(s => s.step === code) || {}).actor || null;
const nameOf = a => (a ? `${a.fullName || '–'}${a.roleName ? ' (' + a.roleName + ')' : ''}${a.date ? ' ' + String(a.date).slice(11, 16) : ''}` : '–');
/** Họ tên của tài khoản (để đối chiếu người làm) – đọc qua User/GetCurrent của chính tài khoản đó. */
const FULL = {};
for (const [k, c] of Object.entries(C)) {
  if (!c) continue;
  const me = await c.get('/User/GetCurrent');
  FULL[k] = me?.data?.person?.fullName || me?.data?.user?.fullName || me?.data?.fullName || me?.data?.user?.userName || null;
}

// ================================================================== 0. Đăng nhập + quyền + dữ liệu ngày thử
cur = '0'; console.log(`\n0. Chuẩn bị · ngày thử ${DAY} · ${APPLY ? 'CHẠY THẬT' : 'CHỈ KIỂM (thêm --yes để ghi)'} · làn đã gộp: ${[...MERGED].join(', ') || 'chưa có'}`);
for (const [k, u] of Object.entries(U)) check(k, `Đăng nhập ${u}`, 'Vào được, có token', C[k] ? 'OK' + (FULL[k] ? ' · ' + FULL[k] : '') : 'không đăng nhập được', !!C[k]);
if (Object.values(C).some(c => !c)) { finish(); process.exit(1); }
const ko = await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY });
check('wh', 'NV kho mở Xuất cho bếp của ngày thử', 'Đọc được (Xem scm-issue)', msg(ko), ok(ko));
const ko2 = await C.scm.get('/WarehouseToday/GetKitchenOut', { date: DAY });
check('scm', 'Quản lý kho mở Xuất cho bếp', 'Đọc được', msg(ko2), ok(ko2));
for (const k of ['kit', 'kith']) {
  const r = await C[k].get('/MaterialIssue/GetKitchenShifts', { date: DAY });
  check(k, `${k === 'kit' ? 'NV bếp' : 'Bếp trưởng'} mở khối Nhận hàng cả ca`, 'Đọc được (Xem prod-kitchen-today)', msg(r), ok(r));
}
const dk = await C.wh.get('/MaterialIssue/GetKitchenDiffs', { fromDate: addDays(DAY, -7), onlyOpen: true });
check('wh', 'NV kho mở khối Bếp nhận lệch', 'Đọc được', msg(dk), ok(dk));
const dkKit = await C.kit.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: '00000000-0000-0000-0000-000000000001', Resolution: 'LOSS', Reason: TAG });
check('kit', 'NV bếp KHÔNG được xử lý lệch (việc của kho)', 'Bị chặn quyền (403) / lỗi nghiệp vụ', msg(dkKit), !ok(dkKit));
for (const [k, p] of [['wh', '/MaterialIssue/GetActorList'], ['wh', '/GoodsReceipt/GetActorList'], ['kit', '/MaterialIssue/GetActorList']]) {
  const r = await C[k].get(p, { fromDate: addDays(today(), -1) });
  k === 'kit' ? step(k, `Danh sách người làm ${p.split('/')[1]} (XNK-1.7)`, 'Theo quyền Xem scm-issue của NV bếp', `${msg(r)}`, RES.ok, 'D') : check(k, `Danh sách người làm ${p.split('/')[1]} (XNK-1.7)`, 'Đọc được (Xem chứng từ)', `${msg(r)} · ${list(r).length} phiếu`, ok(r), 'D');
}
// Làn B: tự dò.
const probe = await C.kit.json('/MaterialIssue/KitchenReceiveShift', { date: '2000-01-01', shiftCode: 'XD', listMaterialIssueId: [], listLine: [] });
if (!String(msg(probe)).includes(NOT_UPGRADED)) MERGED.add('B');
console.log(`  (làn B ${MERGED.has('B') ? 'đã có' : 'chưa có'} – KitchenReceiveShift: ${msg(probe)})`);
const KO = ko.data || {};
const batches = KO.listBatch || [];
const needLines = batches.flatMap(b => (b.listLine || []).map(l => ({ ...l, batch: b })));
check('wh', `Ngày thử ${DAY} có kế hoạch đã phát hành`, 'Có mẻ + dòng nguyên liệu', `${batches.length} mẻ · ${needLines.length} dòng · ca ${(KO.listShift || []).map(s => s.shiftName || s.shiftCode).join(', ') || '–'}`, batches.length > 0);
const HAS_PLAN = batches.length > 0;

// ------------------------------------------------------------------ tiện ích nghiệp vụ (API có sẵn sau MH-1 + XNK-1)
const TODAY = today();
const K = 'XD' + DAY.replace(/-/g, '').slice(2) + Date.now().toString(36).slice(-3).toUpperCase(); // khóa tên dữ liệu [DEMO] XD của lượt chạy
const ingCache = {};
async function ingredient(id) { if (!ingCache[id]) { const r = await C.salh.get('/Ingredient/GetById', { id }); ingCache[id] = r?.data || {}; } return ingCache[id]; }
async function slipRow(ingId, day) { const r = await C.salh.json('/PurchasePlan/GetSlipRows', { listIngredientId: [ingId], listDay: [day], pickSeed: 7 }); return ((r.data && r.data.listLine) || [])[0] || null; }
/** Mua: Trưởng KD lập phiếu → CEO duyệt → Trưởng KD gửi NCC. lines = [{ ing, qty }] cùng NCC. Trả { po, sup, day, lines } hoặc null. */
async function buy(lines, label, day = DAY) {
  const rows0 = [];
  for (const l of lines) { const r0 = await slipRow(l.ing, day); if (!r0 || !r0.supplierId) { skip('salh', `Mua ${label}`, 'Có NCC + giá', 'Nguyên liệu chưa có NCC / giá'); return null; } rows0.push({ ...l, r0 }); }
  const sup = rows0[0].r0.supplierId;
  const s = await C.salh.json('/PurchaseRequest/CreateSlip', { note: TAG, source: 'HAND', reason: TAG + ' – thử nhập kho theo ca', pickSeed: 7, listMerge: [{ supplierId: sup, day, choice: 'SPLIT' }],
    listLine: rows0.map(x => ({ ingredientId: x.ing, requiredDate: day, quantity: x.qty, unitId: x.r0.unitId, supplierId: sup })) });
  check('salh', `Trưởng KD lập phiếu mua ${label}`, 'Phiếu Chờ CEO duyệt', msg(s), ok(s));
  if (!ok(s)) return null;
  const d = await C.ceo.json('/PurchaseRequest/DecideSlip', { id: s.data.slip.id, approve: true, listGroupKey: [], reason: null });
  check('ceo', 'CEO duyệt phiếu mua', 'Có đơn mua', msg(d), ok(d));
  const g = ((await C.salh.get('/PurchaseRequest/GetSlip', { id: s.data.slip.id })).data?.listGroup || [])[0] || {};
  const sent = g.purchaseOrderId ? await C.salh.json('/PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [g.purchaseOrderId], channel: 'ZALO', note: TAG }) : null;
  check('salh', 'Gửi NCC', 'Đơn Đã gửi NCC', msg(sent), ok(sent));
  return ok(sent) ? { po: g.purchaseOrderId, sup, day, lines: rows0 } : null;
}
async function bundle(b) { return (await C.wh.get('/PurchaseOrder/GetReceivingBundle', { supplierId: b.sup, date: b.day })).data || {}; }
/** NV kho nhận hàng theo đơn vừa mua (form Nhận hàng – GoodsReceipt/CreateMany). items = [{ ing, qty (null = đủ), line: {…ghi đè} }]. */
async function receive(b, items, opt = {}) {
  const bd = await bundle(b);
  const lns = {}, listLine = [];
  for (const it of items) {
    const ln = (bd.listLine || []).find(l => l.ingredientId === it.ing && (l.listPart || []).some(p => p.purchaseOrderId === b.po));
    if (!ln) return { r: { responseCode: 0, responseMessage: 'Form nhận không có dòng của đơn vừa mua' }, lns, bd };
    lns[it.ing] = ln;
    const parts = ln.listPart.filter(p => p.purchaseOrderId === b.po);
    const q = it.qty ?? n3(parts.reduce((s, p) => s + Number(p.remaining ?? p.quantity ?? 0), 0) || ln.remaining);
    listLine.push({ ingredientId: it.ing, listPurchaseOrderLineId: parts.map(p => p.purchaseOrderLineId), receivedQuantity: q, expiryDate: null, supplierLotNumber: ln.lotControl ? 'XD-' + K : null,
      temperatureC: ln.tempAcceptMax != null ? ln.tempAcceptMax - 1 : null, result: null, remark: TAG, warehouseId: opt.warehouseId || null, ...(it.line || {}) });
  }
  const r = await C.wh.json('/GoodsReceipt/CreateMany', { warehouseId: opt.warehouseId || bd.defaultWarehouseId || Object.values(lns)[0]?.defaultWarehouseId, receiptDate: opt.receiptDate || nowVn(),
    vehicleTemperatureC: bd.needsVehicleTemperature ? 3 : null, supplierInvoiceNo: null, conclude: false, shortDecision: opt.shortDecision || null, listLine });
  return { r, lns, bd };
}
const receiptOf = r => ((r && r.data && r.data.listReceipt) || [])[0] || null;
const grDetail = async id => (await C.wh.get('/GoodsReceipt/GetDetail', { id })).data || {};
/** QA hậu kiểm Đạt (uat.qa) – phiếu nhận mới in được. */
async function qaPass(grId) {
  const d = await grDetail(grId);
  if (!d.qcInspectionId) return { responseCode: 200, responseMessage: 'Không cần QC' };
  return C.qa.json('/QcInspection/Conclude', { id: d.qcInspectionId, note: TAG, listLine: (d.listLine || []).map(l => ({ goodsReceiptLineId: l.id, result: 'DAT', appearance: 'Đạt', packaging: 'Nguyên' })) });
}
const sync = (c = C.wh) => c.form('/MaterialIssue/SyncShiftIssues', { Date: DAY });
const kitchenOut = async () => (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
/** Tổng theo nguyên liệu trên màn Xuất cho bếp (mọi kho): cần, Nháp, đã xuất, còn thiếu. */
async function itemOf(ingId) {
  const k = await kitchenOut();
  const it = (k.listItem || []).filter(i => i.ingredientId === ingId);
  const sum = f => n3(it.reduce((s, i) => s + Number(i[f] || 0), 0));
  return { k, it, need: n3(Math.max(0, ...it.map(i => Number(i.needQuantity || 0)))), draft: sum('draftQuantity'), issued: sum('issuedQuantity'), short: n3(Math.max(0, ...it.map(i => Number(i.shortQuantity || 0)))) };
}
const issueDetail = async (id, c = C.wh) => (await c.get('/MaterialIssue/GetDetail', { id })).data || {};
/** Quét tem các dòng hàng tươi / sơ chế chưa xác nhận lô (như nút Quét tem – APP.issueScan). */
async function scanAll(id, c = C.wh) {
  const d = await issueDetail(id, c), out = [];
  for (const l of (d.listLine || []).filter(x => x.fresh && !x.lotConfirmed && x.lotNumber)) {
    let r = await c.form('/MaterialIssue/ScanLot', { Id: id, Code: l.lotNumber });
    if (r?.data?.status === 'NEED_REASON') r = await c.form('/MaterialIssue/ScanLot', { Id: id, Code: l.lotNumber, Reason: 'OTHER', ReasonNote: TAG });
    out.push(`${l.lotNumber}: ${msg(r)}`);
  }
  return out;
}
/** Kho Lập phiếu xuất cho yêu cầu bếp xin thêm (hộp Lập phiếu xuất – kho-issue-form.js): gợi ý lô FEFO từng dòng → UpdateDraft + ghi sổ. */
async function issueExtra(id, batchId) {
  const d = await issueDetail(id), mi = d.materialIssue || {};
  const k = await kitchenOut();
  const wh = mi.warehouseId || ((k.listStore || [])[0] || {}).warehouseId;
  const listLine = [];
  for (const l of d.listLine || []) {
    const sg = (await C.wh.get('/MaterialIssue/SuggestLots', { warehouseId: wh, ingredientId: l.ingredientId, quantity: l.quantity, productionBatchId: batchId || undefined })).data || {};
    const picks = sg.listPick || [];
    if (!picks.length) listLine.push({ ingredientId: l.ingredientId, quantity: l.quantity, unitId: l.unitId, materialLotId: null });
    for (const pk of picks) listLine.push({ ingredientId: l.ingredientId, quantity: pk.quantity, unitId: l.unitId, materialLotId: pk.materialLotId });
  }
  return C.wh.json('/MaterialIssue/UpdateDraft', { id, reason: null, post: true, listLine });
}
/** Tải bản in Excel (như nút In) và đọc chữ trong tệp (unzip -p) để đối chiếu dòng người làm. */
const html = async (p, id, user) => {
  const res = await fetch(L.API + p + '?id=' + id + '&format=xlsx', { headers: { Authorization: 'Bearer ' + (await token(user, PASS)) } });
  const type = res.headers.get('content-type') || '', buf = Buffer.from(await res.arrayBuffer());
  if (!/sheet/.test(type)) return { status: res.status, type, text: buf.toString('utf8') };
  const f = path.join(os.tmpdir(), 'xnk1-print-' + id + '.xlsx'); fs.writeFileSync(f, buf);
  let text = ''; try { text = execFileSync('unzip', ['-p', f], { encoding: 'utf8', maxBuffer: 64 << 20 }); } catch (e) { text = String(e.stdout || ''); } finally { fs.rmSync(f, { force: true }); }
  return { status: res.status, type, text: text.replace(/&amp;/g, '&') };
};

// Chọn nguyên liệu: hàng khô (không cần sơ chế) + hàng sơ chế (mã đã sơ chế trong công thức – mua mã thô) trong nhu cầu ngày thử.
let DRY = null, FRESH = null;
if (HAS_PLAN) {
  for (const l of needLines) {
    if (DRY && FRESH) break;
    const g = await ingredient(l.ingredientId);
    if (!DRY && g.id && !g.requiresPrep && g.processState !== 'PREPPED' && !/CHILL|FROZ|FRESH|COLD/i.test(g.storageType || '')) DRY = { id: l.ingredientId, name: l.ingredientName, need: l.needQuantity, ing: g };
    if (!FRESH && g.id && g.processState === 'PREPPED' && g.sourceIngredientId) FRESH = { id: g.sourceIngredientId, prepped: l.ingredientId, name: l.ingredientName, need: l.needQuantity };
  }
}
console.log(`  hàng khô: ${DRY ? DRY.name : '–'} · hàng sơ chế: ${FRESH ? FRESH.name : '–'}`);
if (!APPLY) { console.log('\nChỉ kiểm – thêm --yes để chạy 10 kịch bản (ghi chứng từ [DEMO] XD).'); finish(); process.exit(rows.some(r => r.result === RES.bad) ? 1 : 0); }
const ctx = {};
const AD = Object.assign(client(await token(process.env.DC_USER || 'admin', process.env.DC_PASS || 'admin')), { user: 'admin' });
U.admin = 'admin (chuẩn bị danh mục [DEMO] XD)';

try {
  // ================================================================== ① hàng khô
  if (scenario(1, 'Hàng khô: nhận hàng = vào tồn ngay → phiếu ca tự thêm')) {
    if (!DRY) skip('wh', 'Chọn hàng khô của ngày thử', 'Có', 'Không có hàng khô trong kế hoạch ngày thử');
    else {
      const before = await itemOf(DRY.id);
      check('wh', `Trước khi hàng về: ${DRY.name} cần ${before.need}, phiếu Nháp ${before.draft}, còn thiếu ${before.short}`, 'Còn thiếu > 0 (ra lệnh lúc chưa đủ hàng)', JSON.stringify(before.it.map(i => [i.warehouseName, i.draftQuantity, i.shortQuantity, (i.listWhere || []).map(w => w.text).join('/')])), before.short > 0);
      const q1 = Math.max(1, Math.ceil(before.short * 0.6));
      ctx.dryShort = before.short; ctx.q1 = q1;
      const b = await buy([{ ing: DRY.id, qty: q1 }], `${DRY.name} ${q1}`);
      if (b) {
        const { r, lns } = await receive(b, [{ ing: DRY.id, qty: q1 }]);
        const ln = lns[DRY.id] || {};
        check('wh', 'Form nhận ghi rõ loại hàng trên dòng', '"Không cần sơ chế"', `${ln.prepKind} · ${ln.prepKindName}`, ln.prepKind === 'DRY' && ln.prepKindName === 'Không cần sơ chế', 'C');
        const g = receiptOf(r);
        check('wh', `NV kho nhận ${DRY.name} ${q1}`, 'Lưu phiếu nhận = vào tồn (Đã ghi sổ)', `${msg(r)} · ${g?.goodsReceipt?.receiptNumber || ''} · ${g?.statusName || ''}`, ok(r) && !!g && g.goodsReceipt?.status === 'Posted');
        ctx.sup = b.sup;
        if (g) {
          ctx.dryReceipt = g.goodsReceipt.id; ctx.dryReceiptNo = g.goodsReceipt.receiptNumber;
          const d = await grDetail(g.goodsReceipt.id);
          const a = actorOf(d.listActorStep, 'RECEIVED');
          check('wh', 'Chi tiết phiếu nhận ghi người nhận từ NCC (XNK-1.7)', `${FULL.wh} · Nhân viên kho · giờ`, nameOf(a), !!a && a.fullName === FULL.wh, 'D');
          const st = actorOf(d.listActorStep, 'STOCKED');
          check('wh', 'Hàng khô: bước Nhập kho = chính lúc lưu phiếu nhận', FULL.wh, nameOf(st), st?.fullName === FULL.wh, 'D');
          const sy = await sync();
          const auto0 = r.data?.listShiftIssueNumber || [];
          check('wh', 'Lưu phiếu nhận → phiếu ca tự thêm ngay (không cần mở màn Xuất cho bếp)', 'Có số phiếu ca được thêm', `tự thêm vào: ${auto0.join(', ') || '–'} · mở màn chạy bù thêm ${sy.data?.addedLineCount ?? '?'} dòng`, ok(sy) && auto0.length > 0, 'A');
          const after = await itemOf(DRY.id);
          check('wh', `Phiếu ca tự thêm phần vừa về: Nháp ${before.draft} → ${after.draft}`, `+${q1}, còn thiếu ${n3(before.short - q1)}`, `Nháp ${after.draft} · thiếu ${after.short}`, n3(after.draft - before.draft) === q1 && after.short === n3(before.short - q1), 'A');
          const auto = (after.k.listAutoAdded || []).filter(x => (x.ingredientName || '') === DRY.name);
          const drafts = after.it.flatMap(i => i.listDraftIssue || []);
          const notes = (await Promise.all(drafts.map(x => issueDetail(x.id)))).flatMap(dd => (dd.listLine || []).filter(l => l.ingredientId === DRY.id).map(l => l.note)).filter(Boolean);
          check('wh', 'Dòng vết "Phiếu tự thêm … vừa nhập kho (số phiếu nhận)" trên màn + trên dòng phiếu', ctx.dryReceiptNo, `${auto.map(x => x.text).join('; ')} | ${notes.join('; ')}`, auto.length > 0 && notes.some(n => /tự thêm/i.test(n) && n.includes(ctx.dryReceiptNo)), 'A');
        }
      }
    }
  }

  // ================================================================== ② hàng sơ chế
  if (scenario(2, 'Hàng cần sơ chế: nhận → sơ chế → cân lại → nhập kho mới vào tồn')) {
    if (!FRESH) skip('wh', 'Chọn hàng sơ chế của ngày thử', 'Có', 'Không có nguyên liệu dạng đã sơ chế trong kế hoạch ngày thử (dựng ngày bằng tools/uat/xnk-1-seed.mjs)');
    else {
      const before = await itemOf(FRESH.prepped);
      check('wh', `Trước khi hàng về: ${FRESH.name} cần ${before.need}, Nháp ${before.draft}, thiếu ${before.short}`, 'Còn thiếu > 0', JSON.stringify(before.it.map(i => [i.draftQuantity, i.shortQuantity])), before.short > 0);
      const rawQ = Math.max(2, Math.ceil(before.short * 3));
      const b = await buy([{ ing: FRESH.id, qty: rawQ }], `mã thô của ${FRESH.name} ${rawQ}`);
      if (b) {
        const { r, lns } = await receive(b, [{ ing: FRESH.id, qty: rawQ }]);
        const ln = lns[FRESH.id] || {};
        check('wh', 'Form nhận ghi rõ loại hàng trên dòng', '"Cần sơ chế"', `${ln.prepKind} · ${ln.prepKindName}`, ln.prepKind === 'PREP' && ln.prepKindName === 'Cần sơ chế', 'C');
        const g = receiptOf(r);
        check('wh', `NV kho nhận mã thô ${rawQ}`, 'Phiếu nhận ghi sổ, tự giao tổ sơ chế – chưa vào tồn dùng được', `${msg(r)} · ${g?.goodsReceipt?.receiptNumber || ''}`, ok(r) && !!g);
        if (g) {
          ctx.freshReceipt = g.goodsReceipt.id;
          const mid = await itemOf(FRESH.prepped);
          const sy0 = await sync();
          const mid2 = await itemOf(FRESH.prepped);
          check('wh', 'Chưa sơ chế → phiếu ca KHÔNG thêm mã đã sơ chế', `Nháp giữ ${before.draft}`, `Nháp ${mid2.draft} (thêm ${sy0.data?.addedLineCount ?? '?'} dòng)`, mid.draft === before.draft && mid2.draft === before.draft, 'A');
          let det = await grDetail(g.goodsReceipt.id);
          const lineR = (det.listLine || []).find(l => l.ingredientId === FRESH.id) || {};
          if (!lineR.prepOrderNumber) {
            const ids = (det.listLine || []).filter(l => l.requiresPrep && !l.prepOrderNumber && l.materialLotId).map(l => l.id);
            const sp = ids.length ? await C.wh.json('/GoodsReceipt/SendToPrep', { id: g.goodsReceipt.id, listGoodsReceiptLineId: ids }) : null;
            check('wh', 'Giao sơ chế', 'Phiếu sơ chế', msg(sp), ok(sp));
            det = await grDetail(g.goodsReceipt.id);
          } else check('wh', 'Lưu phiếu nhận tự giao tổ sơ chế (Prep FULL)', 'Có phiếu sơ chế', lineR.prepOrderNumber, true);
          const prepNo = ((det.listLine || []).find(l => l.ingredientId === FRESH.id) || {}).prepOrderNumber;
          const board = (await C.kit.get('/PrepOrder/GetBoard', {})).data || {};
          const all = [...(board.listWaiting || []), ...(board.listWeighed || []), ...(board.listInProgress || [])];
          const po = all.find(o => o.prepOrderNumber === prepNo) || all.find(o => (o.listLine || []).some(x => x.goodsReceiptId === g.goodsReceipt.id));
          if (!po) skip('kit', 'Bếp cân sau sơ chế', 'Có phiếu sơ chế chờ', `Không thấy phiếu sơ chế ${prepNo || ''} trên bảng Sơ chế (${Object.keys(board).join(',')})`);
          else {
            const outQ = n3(Number(po.inputQuantity) * 0.85);
                        const so = await C.kit.json('/PrepOrder/SetOutput', { id: po.id, outputQuantity: outQ, isControl: false, listLine: [] });
            check('kit', `NV bếp cân sau sơ chế ${po.prepOrderNumber}: ${n3(po.inputQuantity)} → ${outQ}`, 'Ghi số cân', `${msg(so)}`, ok(so));
            const selfPost = await C.kit.json('/PrepOrder/PostMany', { listId: [po.id] });
            check('kit', 'Người cân KHÔNG tự bấm Nhập kho (tách nhiệm)', 'Bị chặn', msg(selfPost), !ok(selfPost));
            const pp = await C.wh.json('/PrepOrder/PostMany', { listId: [po.id] });
            check('wh', 'NV kho bấm Nhập kho sau sơ chế', 'Lô mã đã sơ chế vào tồn', msg(pp), ok(pp));
            const d2 = await grDetail(g.goodsReceipt.id);
            check('wh', 'Chi tiết phiếu nhận: người cân sau sơ chế + người nhập kho sau sơ chế (XNK-1.7)', `${FULL.kit} / ${FULL.wh}`,
              `${nameOf(actorOf(d2.listActorStep, 'PREP_WEIGHED'))} / ${nameOf(actorOf(d2.listActorStep, 'PREP_STOCKED'))}`,
              actorOf(d2.listActorStep, 'PREP_WEIGHED')?.fullName === FULL.kit && actorOf(d2.listActorStep, 'PREP_STOCKED')?.fullName === FULL.wh, 'D');
            const sy = await sync();
            const after = await itemOf(FRESH.prepped);
            check('wh', `Sau nhập kho: phiếu ca tự thêm mã đã sơ chế, Nháp ${before.draft} → ${after.draft}`, `+${before.short}, hết thiếu`, `${msg(sy)} · Nháp ${after.draft} · thiếu ${after.short}`, n3(after.draft - before.draft) === before.short && after.short === 0, 'A');
            ctx.prepOrder = po.id; ctx.prepNo = po.prepOrderNumber;
          }
        }
      }
      // Hàng tươi khai thiếu cờ Cần sơ chế → báo ngay trên dòng + mặc định qua sơ chế (danh mục [DEMO] XD tự dựng: nhóm có 1/2 mã thô cần sơ chế).
      const ref = DRY ? DRY.ing : await ingredient(FRESH.id);
      const sup = (await slipRow(DRY ? DRY.id : FRESH.id, DAY))?.supplierId;
      const cat = await AD.form('/IngredientCategory/Insert', { Code: K + 'NT', Name: `[DEMO] XD nhóm thịt ${K}`, Status: 'Active' });
      const catId = list(await AD.get('/IngredientCategory/GetAll', { SearchText: `XD nhóm thịt ${K}`, Page: 1, PageSize: 5 }))[0]?.id;
      const mk = async (nm, prep) => { await AD.form('/Ingredient/Insert', { Code: K + nm, Name: `[DEMO] XD ${nm} ${K}`, BaseUnitId: ref.baseUnitId, StorageType: 'CHILLED', ShelfLifeDays: 5, IsExpiryManaged: true, QcRequired: true, RequiresPrep: prep, IngredientCategoryId: catId, Status: 'Active' });
        return list(await AD.get('/Ingredient/GetAll', { SearchText: `XD ${nm} ${K}`, Page: 1, PageSize: 5 })).find(i => (i.processState || 'RAW') === 'RAW')?.id; };
      const okIng = catId && await mk('THITGA', true), badIng = catId && await mk('THITHEO', false);
      check('admin', 'Dựng danh mục [DEMO] XD: nhóm thịt có gà (Cần sơ chế) + heo (quên tích Cần sơ chế)', 'Tạo được', `${msg(cat)} · gà ${okIng ? 'có' : '–'} · heo ${badIng ? 'có' : '–'}`, !!okIng && !!badIng);
      if (badIng && sup) {
        const cp = list(await C.wh.get('/GoodsReceipt/GetCatalogProblems', {})).find(x => x.ingredientId === badIng);
        check('wh', 'Danh sách hàng khai sai danh mục có thịt heo', 'Vấn đề "quên tích Cần sơ chế" theo nhóm', cp ? `${cp.ingredientName}: ${cp.problemText}` : 'không có', !!cp, 'C');
        await AD.form('/SupplierMaterial/Insert', { SupplierId: sup, IngredientId: badIng, UnitPrice: 120000, MinimumOrderQuantity: 0, LeadTimeDays: 1, EffectiveFrom: addDays(TODAY, -1), IsPreferred: true, Status: 'Active' });
        const b2 = await buy([{ ing: badIng, qty: 5 }], `[DEMO] XD THITHEO ${K} 5`);
        if (b2) {
          const ln = ((await bundle(b2)).listLine || []).find(l => l.ingredientId === badIng) || {};
          check('wh', 'Form nhận: dòng thịt heo báo khai sai + mặc định "Cần sơ chế"', 'Cảnh báo trên dòng, loại Cần sơ chế', `${ln.prepKindName} · ${ln.catalogProblem}`, ln.prepKind === 'PREP' && !!ln.catalogProblem, 'C');
        }
      } else skip('wh', 'Hàng tươi khai sai danh mục', 'Có NCC', 'Không dựng được danh mục / NCC');
    }
  }

  // ================================================================== ③ hàng về sau 20:00
  if (scenario(3, 'Ra lệnh lúc chưa có hàng (sau 20:00) → sáng hàng về → phiếu ca có hàng; mở lại không cộng trùng')) {
    // Kế hoạch ngày thử đã phát hành khi gạo còn thiếu 50 và rau cải sơ chế thiếu 3 (xnk-1-seed.mjs) → ①② là "sáng hàng về".
    const snap = async () => Promise.all([DRY, FRESH].filter(Boolean).map(x => itemOf(x.prepped || x.id)));
    const a = await snap();
    const sy1 = await sync(), sy2 = await sync();
    const b = await snap();
    check('wh', 'Mở lại màn Xuất cho bếp 2 lần (chạy bù 2 lượt)', 'Không thêm dòng, số Nháp không đổi', `lượt 1 thêm ${sy1.data?.addedLineCount}, lượt 2 thêm ${sy2.data?.addedLineCount} · Nháp ${a.map(x => x.draft).join('/')} → ${b.map(x => x.draft).join('/')}`,
      ok(sy1) && ok(sy2) && sy1.data?.addedLineCount === 0 && sy2.data?.addedLineCount === 0 && a.every((x, i) => x.draft === b[i].draft), 'A');
    const noRight = await C.kit.form('/MaterialIssue/SyncShiftIssues', { Date: DAY });
    check('kit', 'NV bếp không chạy bù phiếu kho (không có quyền Sửa Xuất kho)', 'Bị chặn quyền', msg(noRight), !ok(noRight), 'A');
  }

  // ================================================================== ④ hai kho
  if (scenario(4, 'Nguyên liệu ở hai kho → mỗi kho một phiếu cho ca; thiếu một món không mất cả phiếu')) {
    if (!DRY || ctx.dryShort == null) skip('wh', 'Hai kho', 'Có hàng khô thiếu ở ①', 'Kịch bản ① chưa chạy');
    else {
      const whc = await AD.form('/Warehouse/Insert', { Code: K + 'K2', Name: `[DEMO] XD Kho 2 ${K}`, WarehouseType: 'RAW', Status: 'Active' });
      const wh2 = list(await AD.get('/Warehouse/GetAll', { SearchText: `XD Kho 2 ${K}`, Page: 1, PageSize: 5 }))[0]?.id;
      check('admin', 'Dựng kho thứ 2 [DEMO] XD', 'Có kho', msg(whc), !!wh2);
      const left = n3(ctx.dryShort - ctx.q1), q2 = Math.max(1, Math.floor(left / 2));
      const b = wh2 && await buy([{ ing: DRY.id, qty: q2 }], `${DRY.name} ${q2} (về kho 2)`);
      if (b) {
        const { r } = await receive(b, [{ ing: DRY.id, qty: q2 }], { warehouseId: wh2 });
        check('wh', `NV kho nhận ${q2} vào kho 2`, 'Đã ghi sổ', `${msg(r)} · ${receiptOf(r)?.goodsReceipt?.receiptNumber || ''}`, ok(r));
        const sy = await sync();
        const it = await itemOf(DRY.id);
        const byWh = it.it.filter(i => i.draftQuantity > 0).map(i => `${i.warehouseName}: ${i.draftQuantity} (${(i.listDraftIssue || []).map(x => x.issueNumber).join(',')})`);
        const dWh = await Promise.all(it.it.flatMap(i => i.listDraftIssue || []).map(async x => ({ no: x.issueNumber, wh: (await issueDetail(x.id)).materialIssue?.warehouseId })));
        check('wh', 'Hàng về kho 2 → lên phiếu ca Nháp riêng của kho 2 (tự thêm khi lưu phiếu nhận)', 'Có phiếu Nháp ở kho 2', `tự thêm vào ${(r.data?.listShiftIssueNumber || []).join(', ') || '–'} · phiếu Nháp gạo: ${dWh.map(x => x.no + (x.wh === wh2 ? ' (kho 2)' : ' (kho 1)')).join(', ')}`, dWh.some(x => x.wh === wh2) && dWh.some(x => x.wh !== wh2), 'A');
        const stores = (it.k.listStore || []).map(s => `${s.warehouseName}: ${s.draftCount} phiếu`);
        check('wh', 'Màn Xuất cho bếp có 2 khối kho, mỗi khối một nút Ghi sổ', '2 khối', stores.join(' | '), (it.k.listStore || []).length >= 2, 'A');
        const groups = (await C.wh.get('/MaterialIssue/GetShiftGroups', { fromDate: DAY })).data || [];
        const gg = (Array.isArray(groups) ? groups : list({ data: groups })).find(x => String(x.issueDate || x.productionDate || '').slice(0, 10) === DAY) || (Array.isArray(groups) ? groups[0] : null);
        if (gg) {
          const det = await Promise.all(gg.listIssue.map(i => issueDetail(i.id)));
          const dr = det.filter(d => d.materialIssue?.status === 'Draft');
          const key = d => `${d.materialIssue?.productionOrderId}|${d.materialIssue?.warehouseId}`;
          check('wh', `Ca ${gg.shiftName || gg.shiftCode}: mỗi (lệnh, kho) đúng một phiếu Nháp`, 'Không trùng phiếu Nháp cùng lệnh cùng kho', `${dr.length} phiếu Nháp · ${new Set(dr.map(key)).size} cặp lệnh×kho · ${new Set(dr.map(d => d.materialIssue?.warehouseId)).size} kho`, dr.length === new Set(dr.map(key)).size && new Set(dr.map(d => d.materialIssue?.warehouseId)).size >= 2, 'A');
        }
        const it2 = await itemOf(DRY.id);
        const others = (it2.k.listItem || []).filter(i => i.ingredientId !== DRY.id && i.draftQuantity > 0).map(i => i.ingredientName);
        check('wh', `Thiếu một món (${DRY.name} còn thiếu ${it2.short}) không mất cả phiếu`, 'Chỉ món thiếu báo "Còn thiếu" + nguồn; món khác vẫn trên phiếu Nháp', `${DRY.name}: thiếu ${it2.short} · ${it2.it.flatMap(i => (i.listWhere || []).map(w => w.text)).join('/')} · món khác trên phiếu: ${others.join(', ')}`, it2.short > 0 && others.length > 0, 'A');
      }
    }
  }

  // ================================================================== ⑤ tăng / giảm suất
  if (scenario(5, 'Đổi suất sau chốt: tăng → phiếu tự thêm; giảm → kho chọn Lấy số mới / Giữ số cũ')) {
    const k = await kitchenOut();
    const noRight = await C.kit.form('/MaterialIssue/ResolveShiftDecrease', { ProductionPlanId: k.productionPlanId, ShiftCode: k.shiftCode, Keep: false });
    check('kit', 'NV bếp không bấm được Lấy số mới / Giữ số cũ (việc của kho)', 'Bị chặn quyền', msg(noRight), !ok(noRight), 'A');
    const none = await C.wh.form('/MaterialIssue/ResolveShiftDecrease', { ProductionPlanId: k.productionPlanId, ShiftCode: k.shiftCode, Keep: false });
    check('wh', 'Ca chưa giảm suất: Lấy số mới báo không có gì để giảm, không đổi phiếu', '400 "Ca này không có phiếu xuất Nháp nhiều hơn…"', msg(none), !ok(none) && /không có phiếu xuất Nháp/i.test(msg(none)), 'A');
    check('wh', 'Màn Xuất cho bếp chưa có dải giảm suất', 'listDecrease rỗng', JSON.stringify(k.listDecrease || []), (k.listDecrease || []).length === 0, 'A');
    // Đổi suất sau chốt chỉ mở 20:00 – 23:59 ngày D-1 (OrderService.RequestChange – BUSINESS_FLOW_MAP 2.4); ngày thử ở xa → chưa tới giờ chốt.
    const orders = list(await C.sal.get('/Order/GetAll', { FromMealDate: DAY, ToMealDate: DAY, Page: 1, PageSize: 20 }));
    const o = orders[0];
    if (!o) skip('sal', 'KD gửi yêu cầu sửa sau chốt', 'Có đơn ngày thử', 'NV KD không thấy đơn của ngày thử (đơn [DEMO] do admin lập)');
    else {
      const od = (await C.sal.get('/Order/GetDetail', { id: o.id })).data || {};
      const ln = (od.lines || od.listLine || [])[0];
      const rc = ln ? await C.sal.json('/Order/RequestChange', { id: o.id, reasonCode: 'KHACH_BAO_MUON', reason: TAG + ' tăng 10 suất', listLine: [{ id: ln.id, quantity: Number(ln.quantity) + 10 }], listNewLine: [] }) : null;
      if (rc && ok(rc)) {
        const pend = list(await C.salh.get('/ApprovalRequest/GetMyPending', {})).find(x => x.businessType === 'ORDER_CHANGE_AFTER_CUTOFF' && x.businessId === o.id);
        const dec = pend ? await C.salh.form('/ApprovalRequest/Decide', { Id: pend.id, Approve: true, Note: TAG }) : null;
        check('salh', 'Trưởng KD duyệt tăng suất sau chốt', 'Đơn đổi số', msg(dec), ok(dec));
        const sy = await sync(); check('wh', 'Tăng suất → phiếu ca tự thêm', 'Thêm dòng', msg(sy), ok(sy) && sy.data?.addedLineCount > 0, 'A');
      } else skip('sal', `KD gửi yêu cầu sửa sau chốt đơn ${o.orderNumber || o.orderNo}`, 'Chờ Trưởng KD duyệt', `${rc ? msg(rc) : 'không có dòng'} – luồng sửa sau chốt chỉ mở 20:00–23:59 ngày trước ngày ăn; ngày thử ${DAY} chưa tới giờ chốt. Tăng / giảm suất + Lấy số mới / Giữ số cũ kiểm bằng test xUnit Xnk1AShiftIssueTests.Portion_decrease_after_lock_offers_take_new_or_keep_old + Kitchen_out_shows_decrease_banner_until_resolved (gọi Order/RequestChange + ApprovalRequest/Decide thật)`);
    }
  }

  // ================================================================== ⑥ bếp nhận cả ca
  if (scenario(6, 'Bếp nhận một lần cả ca, có lệch, hai cách xử lý')) {
    const kt0 = await C.kit.get('/ProductionBatch/GetKitchenToday', { productionDate: DAY });
    check('kit', 'Chưa bấm nhận vẫn mở được Bếp hôm nay (vẫn nấu được, có nhắc)', 'Màn đọc được', msg(kt0), ok(kt0));
    const k = await kitchenOut();
    const drafts = [...new Set((k.listItem || []).flatMap(i => (i.listDraftIssue || []).map(x => x.id)))];
    const scans = [];
    for (const id of drafts) scans.push(...await scanAll(id));
    check('wh', `NV kho quét tem hàng tươi / sơ chế trên ${drafts.length} phiếu Nháp`, 'Xác nhận lô', scans.join(' | ') || 'không có dòng cần quét', scans.every(s => !/lỗi|không/i.test(s)));
    const noKit = await C.kit.form('/MaterialIssue/PostShift', { Tag: (k.listPost || [])[0]?.tag || '' });
    check('kit', 'NV bếp không ghi sổ xuất kho được', 'Bị chặn quyền', msg(noKit), !ok(noKit));
    const posts = (k.listStore || []).filter(s => s.draftCount > 0);
    for (const s of posts) {
      const r = await C.wh.form('/MaterialIssue/PostShiftByWarehouse', { Tag: s.tag, WarehouseId: s.warehouseId });
      check('wh', `NV kho ghi sổ xuất ca theo kho ${s.warehouseName}`, 'Phiếu Đã xuất', msg(r), ok(r), 'A');
    }
    if (!posts.length) skip('wh', 'Ghi sổ xuất cả ca', 'Có phiếu Nháp', 'Không còn phiếu Nháp của ngày thử');
    const ks = await C.kit.get('/MaterialIssue/GetKitchenShifts', { date: DAY });
    const sh = list(ks).find(s => s.canReceive);
    if (!sh) skip('kit', 'Nhận hàng cả ca', 'Có ca chờ nhận', `${list(ks).length} ca, không ca nào chờ nhận`);
    else {
      const lines = sh.listPending.flatMap(i => i.listLine.map(l => ({ ...l, issue: i })));
      const big = lines.find(l => l.issuedQuantity >= 10 && !l.isFrozen), small = lines.find(l => l !== big && l.issuedQuantity >= 1 && !l.isFrozen && l.ingredientName !== big?.ingredientName) || lines.find(l => l !== big && l.issuedQuantity >= 1 && !l.isFrozen);
      const edits = [big && { materialIssueLineId: big.materialIssueLineId, receivedQuantity: n3(big.issuedQuantity * 0.9) }, small && { materialIssueLineId: small.materialIssueLineId, receivedQuantity: n3(small.issuedQuantity * 0.9) }].filter(Boolean);
      const noWh = await C.wh.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: [], listLine: [] });
      check('wh', 'NV kho không bấm Nhận hàng thay bếp', 'Bị chặn quyền', msg(noWh), !ok(noWh), 'B');
      const rc = await C.kit.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: [], listLine: edits });
      check('kit', `NV bếp một nút "Nhận hàng cả ca" ${sh.shiftName} (${sh.listPending.length} phiếu, số điền sẵn, sửa ${edits.length} dòng −10 %: ${[big, small].filter(Boolean).map(l => l.ingredientName).join(', ')})`, 'Một lần bấm; dòng lệch > 2 % báo kho', `${msg(rc)} · ${(rc.data?.listDiff || []).length} dòng lệch`, ok(rc) && (rc.data?.issueCount ?? rc.data?.receivedIssueCount) === sh.listPending.length, 'B');
      const again = await C.kith.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: [], listLine: [] });
      check('kith', 'Bếp trưởng bấm sau → báo "Ca này đã được … nhận lúc …"', 'Không nhận trùng, nêu tên + giờ', msg(again), !ok(again) && /đã được/.test(msg(again)) && msg(again).includes(FULL.kit), 'B');
      const iss = sh.listPending.find(i => i.listLine.some(l => l.materialIssueLineId === big?.materialIssueLineId)) || sh.listPending[0];
      const det = await issueDetail(iss.materialIssueId);
      const kr = actorOf(det.listActorStep, 'KITCHEN_RECEIVED');
      check('wh', `Chi tiết phiếu xuất ${iss.issueNumber}: người bếp nhận + giờ + số bếp nhận từng dòng (XNK-1.7)`, `${FULL.kit} · Nhân viên bếp`, `${nameOf(kr)} · ${(det.listLine || []).map(l => `${l.ingredientName}: ${l.quantity}→${l.kitchenReceivedQuantity}`).join(', ')}`, kr?.fullName === FULL.kit && (det.listLine || []).every(l => l.kitchenReceivedQuantity != null), 'D');
      const diffs = list(await C.wh.get('/MaterialIssue/GetKitchenDiffs', { fromDate: TODAY, onlyOpen: true })).filter(x => edits.some(e => e.materialIssueLineId === x.materialIssueLineId));
      check('wh', 'Khối Bếp nhận lệch có đúng các dòng −10 % phải xử lý', `${edits.length} dòng mustResolve`, diffs.map(x => `${x.ingredientName} ${x.differencePercent}% ${x.mustResolve}`).join(', '), diffs.length === edits.length && diffs.every(x => x.mustResolve), 'B');
      if (diffs[0]) {
        const a = await C.wh.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: diffs[0].materialIssueLineId, Resolution: 'WRONG_ISSUE', Reason: TAG + ' cân lại' });
        check('wh', `NV kho xử lý "Kho xuất sai" ${diffs[0].ingredientName} (sửa số xuất theo số bếp nhận, tồn đổi theo)`, 'Đã sửa số xuất', msg(a), ok(a), 'B');
        const twice = await C.scm.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: diffs[0].materialIssueLineId, Resolution: 'LOSS', Reason: TAG });
        check('scm', 'Xử lý lại dòng đã xử lý', 'Bị chặn "đã được xử lý"', msg(twice), !ok(twice), 'B');
      }
      if (diffs[1]) {
        const no = await C.scm.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: diffs[1].materialIssueLineId, Resolution: 'LOSS', Reason: '' });
        check('scm', 'Hao hụt không lý do bị chặn', 'Báo nhập lý do', msg(no), !ok(no), 'B');
        const y = await C.scm.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: diffs[1].materialIssueLineId, Resolution: 'LOSS', Reason: TAG + ' rơi vãi' });
        check('scm', `Quản lý kho xử lý "Hao hụt" ${diffs[1].ingredientName} có lý do`, 'Đã ghi hao hụt', msg(y), ok(y), 'B');
      }
      const open = list(await C.wh.get('/MaterialIssue/GetKitchenDiffs', { fromDate: TODAY, onlyOpen: true })).filter(x => edits.some(e => e.materialIssueLineId === x.materialIssueLineId));
      const done = list(await C.wh.get('/MaterialIssue/GetKitchenDiffs', { fromDate: TODAY, onlyOpen: false })).filter(x => edits.some(e => e.materialIssueLineId === x.materialIssueLineId));
      check('wh', 'Sau xử lý: khối lệch hết dòng mở; lịch sử ghi cách xử lý + người xử lý', '0 dòng mở', `${open.length} mở · ${done.map(x => `${x.ingredientName}: ${x.resolutionName || '–'} – ${nameOf(x.resolvedBy)}`).join('; ')}`, open.length === 0, 'B');
      ctx.receivedIssue = iss.materialIssueId; ctx.receivedIssueNo = iss.issueNumber;
    }
    const kt = await C.kit.get('/ProductionBatch/GetKitchenToday', { productionDate: DAY });
    check('kit', 'Bếp hôm nay sau khi nhận vẫn đọc được', 'Màn đọc được', msg(kt), ok(kt));
  }

  // ================================================================== ⑦ xuất thêm + từ chối
  if (scenario(7, 'Bếp xin xuất thêm → kho lập phiếu / từ chối có lý do; phiếu tách giữ loại, số mẻ, lý do, người xin')) {
    const bt = batches.find(b => (b.listLine || []).some(l => FRESH && l.ingredientId === FRESH.prepped)) || batches.find(b => (b.listLine || []).length);
    if (!bt) skip('kit', 'Xin xuất thêm', 'Có mẻ ngày thử', 'Không có mẻ');
    else {
      // Có tồn trống để xuất thêm: mua thêm hàng khô (không chạy bù → phần mới chưa vào phiếu ca).
      const sh0 = DRY ? (await itemOf(DRY.id)).short : 0, qx = n3(sh0 + 5);
      const wh1 = FRESH ? ((await itemOf(FRESH.prepped)).it[0] || {}).warehouseId : null;
      const extraDry = DRY && await buy([{ ing: DRY.id, qty: qx }], `${DRY.name} ${qx} (bù phần thiếu ${sh0} + 5 dự phòng xuất thêm)`);
      if (extraDry) { const { r } = await receive(extraDry, [{ ing: DRY.id, qty: qx }], { warehouseId: wh1 || undefined }); check('wh', `NV kho nhận ${qx}: ${sh0} tự vào phiếu ca, 5 còn trống`, 'Đã ghi sổ', `${msg(r)} · tự thêm vào ${(r.data?.listShiftIssueNumber || []).join(', ') || '–'}`, ok(r)); }
      const mix = [DRY && { ingredientId: DRY.id, quantity: 0.5, warehouseId: wh1 }, FRESH && { ingredientId: FRESH.prepped, quantity: 0.5, warehouseId: wh1 }].filter(Boolean);
      const r1 = await C.kit.json('/ProductionBatch/RequestExtra', { id: bt.productionBatchId, reason: TAG + ' thiếu khi nấu', listLine: mix });
      const r2 = await C.kit.json('/ProductionBatch/RequestExtra', { id: bt.productionBatchId, reason: TAG + ' xin lần 2', listLine: [mix[0]] });
      check('kit', `NV bếp xin xuất thêm 2 lần cho mẻ ${bt.batchNumber}`, 'Phiếu Bổ sung Nháp chờ kho', `${msg(r1)} | ${msg(r2)}`, ok(r1) && ok(r2));
      const out = await kitchenOut();
      const reqs = (out.listExtraRequest || []).filter(x => x.batchId === bt.productionBatchId && x.status === 'Draft');
      check('wh', 'Kho thấy khối "Bếp xin xuất thêm"', '≥ 2 yêu cầu của mẻ', reqs.map(x => `${x.issueNumber} (${x.reason || x.note || ''})`).join(', '), reqs.length >= 2);
      // Máy chủ tách yêu cầu theo kho có hàng: mỗi kho một phiếu Bổ sung Nháp, cùng loại / mẻ / lý do / người xin.
      const firsts = reqs.filter(x => /thiếu khi nấu/.test(JSON.stringify(x))), second = reqs.find(x => /lần 2/.test(JSON.stringify(x)));
      check('wh', 'Yêu cầu nhiều món → tách phiếu theo kho', '≥ 1 phiếu, mỗi kho một phiếu', firsts.map(x => x.issueNumber).join(', '), firsts.length >= 1, 'A');
      for (const t of firsts) {
        const ds = await issueDetail(t.id);
        const mi = ds.materialIssue || {}, cr = actorOf(ds.listActorStep, 'CREATED');
        check('wh', `Phiếu ${t.issueNumber} giữ loại / số mẻ / lý do / người xin`, `EXTRA · ${bt.batchNumber} · "thiếu khi nấu" · ${FULL.kit}`, `${mi.issueKind} · ${mi.note} · ${nameOf(cr)}`,
          mi.issueKind === 'EXTRA' && String(mi.note || '').includes(bt.batchNumber) && /thiếu khi nấu/.test(mi.note || '') && cr?.fullName === FULL.kit, 'A');
        const fresh = (ds.listLine || []).some(l => FRESH && l.ingredientId === FRESH.prepped);
        if (fresh) {
          const p0 = await issueExtra(t.id, t.batchId);
          check('wh', `Lập phiếu xuất thêm ${t.issueNumber} (hàng sơ chế: chọn lô) khi chưa quét tem`, 'Bị chặn – phải quét tem', msg(p0), !ok(p0) || (await issueDetail(t.id)).materialIssue?.status !== 'Issued');
          const sc = await scanAll(t.id);
          const p2 = await C.wh.form('/MaterialIssue/Post', { Id: t.id });
          check('wh', `Quét tem + ghi sổ ${t.issueNumber}`, 'Đã xuất', `${sc.join(' | ')} · ${msg(p2)}`, ok(p2) && (await issueDetail(t.id)).materialIssue?.status === 'Issued');
        } else {
          const p = await issueExtra(t.id, t.batchId);
          const st = (await issueDetail(t.id)).materialIssue?.status;
          check('wh', `Lập phiếu xuất thêm ${t.issueNumber} (hàng khô: gợi ý lô → ghi sổ)`, 'Đã xuất', `${msg(p)} · ${st}`, ok(p) && st === 'Issued');
          if (st === 'Issued' && !ctx.extraPosted) { ctx.extraPosted = t.id; ctx.extraPostedNo = t.issueNumber; }
        }
      }
      if (second) {
        const no = await C.wh.form('/MaterialIssue/Cancel', { Id: second.id, Reason: '' });
        check('wh', '"Không xuất" mà không lý do → bị chặn', 'Bắt buộc lý do', msg(no), !ok(no));
        const y = await C.wh.form('/MaterialIssue/Cancel', { Id: second.id, Reason: TAG + ' bếp còn hàng' });
        const ds = await issueDetail(second.id, C.kit);
        check('wh', `"Không xuất" ${second.issueNumber} có lý do`, 'Phiếu Hủy, bếp xem được lý do', `${msg(y)} · bếp xem: ${ds.statusName} · ${ds.materialIssue?.note || ''}`, ok(y) && ds.materialIssue?.status === 'Cancelled' && /bếp còn hàng/.test(ds.materialIssue?.note || ''));
      }
    }
  }

  // ================================================================== ⑧ hủy trước / sau khi nhận
  if (scenario(8, 'Hủy phiếu đã xuất: bếp chưa nhận → hủy được; đã nhận → chặn')) {
    if (ctx.receivedIssue) { const r = await C.wh.form('/MaterialIssue/Cancel', { Id: ctx.receivedIssue, Reason: TAG }); check('wh', `Hủy phiếu bếp đã nhận ${ctx.receivedIssueNo}`, 'Bị chặn – dùng Giao dư', msg(r), !ok(r) && /đã nhận|Giao dư/i.test(msg(r)), 'B'); }
    else skip('wh', 'Hủy phiếu bếp đã nhận', 'Có phiếu ⑥', 'Kịch bản ⑥ chưa có phiếu đã nhận');
    const id = ctx.extraPosted;
    if (!id) skip('wh', 'Hủy phiếu bếp chưa nhận', 'Có phiếu đã xuất chưa nhận (phiếu xuất thêm ⑦)', 'Không có');
    else {
      const d0 = await issueDetail(id);
      const r = await C.wh.form('/MaterialIssue/Cancel', { Id: id, Reason: TAG + ' xuất nhầm' });
      check('wh', `Hủy phiếu đã xuất bếp chưa nhận ${ctx.extraPostedNo}`, 'Về tồn (bút toán đảo)', msg(r), ok(r), 'B');
      const d2 = await issueDetail(id);
      check('wh', 'Chi tiết phiếu hủy ghi người hủy + bút toán đảo (XNK-1.7)', FULL.wh, `${nameOf(actorOf(d2.listActorStep, 'CANCELLED'))} · ${d2.statusName} · bút toán ${(d0.listTransaction || []).length} → ${(d2.listTransaction || []).length}`, actorOf(d2.listActorStep, 'CANCELLED')?.fullName === FULL.wh && (d2.listTransaction || []).length > (d0.listTransaction || []).length, 'D');
    }
  }

  // ================================================================== ⑨ quá hạn, chưa khai quy đổi, giao thiếu
  if (scenario(9, 'Nhận hàng: quá hạn chặn cứng · sắp hết hạn cảnh báo · chưa khai quy đổi · giao thiếu từng món')) {
    if (!DRY || !ctx.sup) skip('wh', 'Nhận hàng quá hạn', 'Có hàng khô + NCC ở ①', 'Kịch bản ① chưa chạy');
    else {
      // Danh mục chặn khai đơn vị mua / giá NCC chưa quy đổi → tình huống thật: đơn mua lập theo thùng khi còn quy đổi, sau đó quy đổi bị gỡ (khai sai) → kho nhận hàng.
      const u = await AD.form('/UnitMeasure/Insert', { Code: K + 'TH', Name: `[DEMO] XD thùng ${K}`, Symbol: 'thùng', Status: 'Active' });
      const box = list(await AD.get('/UnitMeasure/GetAll', { SearchText: `XD thùng ${K}`, Page: 1, PageSize: 5 }))[0]?.id;
      const kg = DRY.ing.baseUnitId;
      await AD.form('/UomConversion/Insert', { FromUnitId: box, ToUnitId: kg, ConversionFactor: 18, EffectiveFrom: addDays(TODAY, -1), IsActive: true, Status: 'Active', Note: TAG });
      const conv = list(await AD.get('/UomConversion/GetAll', { FromUnitId: box, Page: 1, PageSize: 5 })).find(x => x.fromUnitId === box) || null;
      await AD.form('/Ingredient/Insert', { Code: K + 'DH', Name: `[DEMO] XD dầu ăn ${K}`, BaseUnitId: kg, StorageType: 'DRY', ShelfLifeDays: 365, IsExpiryManaged: true, QcRequired: true, IngredientCategoryId: DRY.ing.ingredientCategoryId || DRY.ing.categoryId, Status: 'Active' });
      const oil = list(await AD.get('/Ingredient/GetAll', { SearchText: `XD dầu ăn ${K}`, Page: 1, PageSize: 5 }))[0]?.id;
      const sm = oil && box ? await AD.form('/SupplierMaterial/Insert', { SupplierId: ctx.sup, IngredientId: oil, PurchaseUomId: box, UnitPrice: 600000, MinimumOrderQuantity: 0, LeadTimeDays: 0, EffectiveFrom: addDays(TODAY, -1), IsPreferred: true, Status: 'Active' }) : null;
      check('admin', 'Dựng [DEMO] XD dầu ăn: kho theo kg, NCC bán theo thùng (1 thùng = 18 kg)', 'Có nguyên liệu + quy đổi + giá theo thùng', `${msg(u)} · quy đổi ${conv ? 'có' : '–'} · ${msg(sm)}`, !!oil && !!box && !!conv && ok(sm));
      const b = oil && conv && await buy([{ ing: DRY.id, qty: 10 }, { ing: oil, qty: 54 }], `${DRY.name} 10 + dầu ăn 54 kg (= 3 thùng)`);
      if (b) {
        const del = await AD.json('/UomConversion/Delete?id=' + conv.id, {}, 'DELETE');
        check('admin', 'Gỡ quy đổi thùng → kg sau khi đã đặt hàng (khai sai)', 'Đã gỡ', msg(del), ok(del));
        const bd = await bundle(b);
        const lo = (bd.listLine || []).find(l => l.ingredientId === oil) || {};
        check('wh', 'Form nhận: dầu ăn mua theo thùng, kho theo kg chưa khai quy đổi → bắt nhập số theo đơn vị kho', 'needsStockQuantity, đơn vị kho kg', `${lo.unitName} → kho ${lo.stockUnitName} · hệ số ${lo.stockFactor ?? 'chưa khai'} · bắt nhập ${lo.needsStockQuantity}`, lo.needsStockQuantity === true && lo.unitId !== lo.stockUnitId, 'C');
        const at = { receiptDate: b.day + 'T07:00:00' }; // giao đúng ngày hẹn (đơn đã đến hẹn → nhận thiếu là giao thiếu)
        const exp = await receive(b, [{ ing: DRY.id, qty: 4, line: { expiryDate: addDays(TODAY, -1) } }], at);
        check('wh', 'Nhận hàng quá hạn', 'Bị chặn cứng, trả NCC', msg(exp.r), !ok(exp.r) && /hạn|trả/i.test(msg(exp.r)), 'C');
        const noStock = await receive(b, [{ ing: oil, qty: 2 }], at);
        check('wh', 'Nhận dầu ăn 2 thùng không nhập số kg', 'Bị chặn – nhập số theo đơn vị kho', msg(noStock.r), !ok(noStock.r) && /đơn vị kho|kg/i.test(msg(noStock.r)), 'C');
        const near = addDays(b.day, 20);
        const both = await receive(b, [{ ing: DRY.id, qty: 4, line: { expiryDate: near, shortDecision: 'CLOSE' } }, { ing: oil, qty: 2, line: { stockQuantity: 36, shortDecision: 'TOP_UP' } }], at);
        const g = receiptOf(both.r);
        check('wh', `Nhận ${DRY.name} 4/10 (hạn còn 20 ngày) → Đóng phần thiếu; dầu ăn 2/3 thùng = 36 kg → Chờ giao bù`, 'Phiếu nhận; cảnh báo sắp hết hạn; chọn từng món', `${msg(both.r)} · ${g?.goodsReceipt?.receiptNumber || ''} · ${(both.r.data?.listWarning || []).join(' / ')}`, ok(both.r) && !!g, 'C');
        check('wh', 'Hạn dùng còn < 30 ngày chỉ cảnh báo (không chặn)', 'Có cảnh báo sắp hết hạn', (both.r.data?.listWarning || []).join(' / ') || msg(both.r), ok(both.r) && /hạn/i.test(JSON.stringify(both.r.data?.listWarning || [])), 'C');
        if (g) {
          ctx.shortReceipt = g.goodsReceipt.id; ctx.shortReceiptNo = g.goodsReceipt.receiptNumber;
          const bd2 = await bundle(b);
          const rice = (bd2.listLine || []).find(l => l.ingredientId === DRY.id && (l.listPart || []).some(p => p.purchaseOrderId === b.po));
          const oil2 = (bd2.listLine || []).find(l => l.ingredientId === oil && (l.listPart || []).some(p => p.purchaseOrderId === b.po));
          const remOf = l => n3((l.listPart || []).filter(p => p.purchaseOrderId === b.po).reduce((s, p) => s + Number(p.remaining ?? 0), 0));
          check('wh', 'Sau nhận: gạo hết "còn phải nhận" (đã đóng phần thiếu), dầu ăn còn 1 thùng chờ giao bù', 'gạo không còn · dầu còn 1', `gạo: ${rice ? remOf(rice) + ' còn' : 'đã đóng'} · dầu: ${oil2 ? remOf(oil2) + ' ' + oil2.unitName : 'không còn'}`, (!rice || remOf(rice) === 0) && !!oil2 && remOf(oil2) === 1, 'C');
          const po = (await C.salh.get('/PurchaseOrder/GetDetail', { id: b.po })).data || {};
          const pst = `${po.statusName || ''} ${po.purchaseOrder?.status || ''}`;
          check('salh', 'Đơn mua còn mở (dầu ăn chờ giao bù), dòng gạo ghi đóng phần thiếu', 'Nhận một phần', `${pst} · ${(po.listLine || []).map(l => `${l.ingredientName}: ${l.note || ''}`).join(' | ')}`, /một phần|Partial/i.test(pst), 'C');
          const lot = ((await grDetail(g.goodsReceipt.id)).listLine || []).find(l => l.ingredientId === oil) || {};
          const bal = list(await C.wh.get('/InventoryBalance/GetSummary', { SearchText: `XD dầu ăn ${K}` }))[0] || {};
          check('wh', 'Tồn dầu ăn ghi theo đơn vị kho', '36 kg', `${lot.lotNumber || ''} · tồn ${bal.onHandQuantity} ${bal.unitName || ''}`, n3(bal.onHandQuantity) === 36, 'C');
        }
      }
    }
  }

  // ================================================================== ⑩ sửa số nhận
  if (scenario(10, 'Sửa số nhận: quản lý kho, bắt buộc lý do, giữ lịch sử, hạn sửa')) {
    const gid = ctx.shortReceipt;
    const d = gid ? await grDetail(gid) : null;
    const ln = d && (d.listLine || []).find(l => DRY && l.ingredientId === DRY.id);
    if (!ln) skip('scm', 'Sửa số nhận', 'Có phiếu nhận ⑨', 'Kịch bản ⑨ chưa có phiếu');
    else {
      const old = Number(ln.receivedQuantity);
      const noKit = await C.kit.form('/GoodsReceipt/AdjustReceived', { GoodsReceiptLineId: ln.id, NewQuantity: old + 1, Reason: TAG });
      check('kit', 'NV bếp không sửa được số nhận', 'Bị chặn quyền', msg(noKit), !ok(noKit), 'C');
      const noReason = await C.scm.form('/GoodsReceipt/AdjustReceived', { GoodsReceiptLineId: ln.id, NewQuantity: old + 1, Reason: '' });
      check('scm', 'Sửa số nhận không lý do', 'Bị chặn – lý do bắt buộc', msg(noReason), !ok(noReason), 'C');
      const a = await C.scm.form('/GoodsReceipt/AdjustReceived', { GoodsReceiptLineId: ln.id, NewQuantity: old + 1, Reason: TAG + ' cân lại thiếu 1 kg' });
      check('scm', `Quản lý kho sửa số nhận ${ctx.shortReceiptNo}: ${old} → ${old + 1}`, 'Bút toán điều chỉnh, giữ số cũ → mới', `${msg(a)} · ${a.data ? `${a.data.oldQuantity} → ${a.data.newQuantity} (Δ ${a.data.delta}) · ${a.data.purchaseOrderStatusName || ''} · ${nameOf(a.data.adjustedBy)}` : ''}`, ok(a) && n3(a.data?.newQuantity) === n3(old + 1), 'C');
      const d2 = await grDetail(gid);
      const e = actorOf(d2.listActorStep, 'QTY_EDITED');
      const l2 = (d2.listLine || []).find(l => l.id === ln.id) || {};
      check('wh', 'Chi tiết phiếu nhận ghi người sửa số nhận + số cũ → mới (XNK-1.7)', `${FULL.scm} · Quản lý kho`, `${nameOf(e)} · ${l2.quantityEditNote || ''}`, e?.fullName === FULL.scm && /→|->/.test(l2.quantityEditNote || '') , 'D');
      const la = list(await C.wh.get('/GoodsReceipt/GetLineActors', { id: gid })).find(x => x.goodsReceiptLineId === ln.id) || {};
      check('wh', 'Lịch sử sửa số nhận giữ lý do', 'Có dòng lịch sử + lý do', (la.listAdjust || []).map(x => `${x.oldQuantity}→${x.newQuantity} ${x.reason} (${nameOf(x.by)})`).join('; '), (la.listAdjust || []).some(x => /cân lại/.test(x.reason || '')), 'C');
      ctx.adjusted = gid;
    }
    // Hạn sửa: hàng đã xuất cho bếp (phiếu ①) / hàng sơ chế đã cân (phiếu ②) → không sửa được.
    for (const [id, what] of [[ctx.dryReceipt, 'Hàng khô đã xuất cho bếp (phiếu ①)'], [ctx.freshReceipt, 'Hàng sơ chế đã cân sau sơ chế (phiếu ②)']]) {
      if (!id) { skip('scm', `Sửa số nhận: ${what}`, 'Bị chặn', 'Không có phiếu'); continue; }
      const l = ((await grDetail(id)).listLine || [])[0];
      const r = await C.scm.form('/GoodsReceipt/AdjustReceived', { GoodsReceiptLineId: l.id, NewQuantity: Number(l.receivedQuantity) - 1, Reason: TAG + ' thử sửa' });
      check('scm', `Sửa số nhận: ${what}`, 'Bị chặn, chỉ dẫn dùng kiểm kê / không sửa sau khi cân', msg(r), !ok(r), 'C');
    }
  }

  // ================================================================== Bản in + danh sách (XNK-1.7)
  cur = 'in'; console.log('\nBản in / danh sách (XNK-1.7)');
  for (const id of [ctx.dryReceipt, ctx.freshReceipt, ctx.adjusted].filter(Boolean)) { const q = await qaPass(id); check('qa', 'QA hậu kiểm Đạt phiếu nhận (mới in được)', 'Đã kết luận', msg(q), ok(q)); }
  for (const [id, p, name, who] of [[ctx.adjusted, '/GoodsReceipt/Print', 'phiếu nhận ⑨ (đã sửa số)', [FULL.wh, FULL.scm]], [ctx.freshReceipt, '/GoodsReceipt/Print', 'phiếu nhận ② (sơ chế)', [FULL.wh, FULL.kit]], [ctx.receivedIssue, '/MaterialIssue/Print', 'phiếu xuất ⑥ (bếp nhận)', [FULL.wh, FULL.kit]]]) {
    if (!id) { skip('wh', `In ${name}`, 'Bản in', 'Không có chứng từ'); continue; }
    const h = await html(p, id, U.wh);
    const miss = who.filter(n => n && !h.text.includes(n));
    check('wh', `In ${name}: có dòng người làm`, who.join(' · '), `HTTP ${h.status} ${h.type.split(';')[0]} · ${miss.length ? 'thiếu ' + miss.join(', ') : 'đủ tên'}${/json/.test(h.type) ? ' · ' + h.text.slice(0, 200) : ''}`, h.status === 200 && /sheet/.test(h.type) && !miss.length, 'D');
  }
  const al = list(await C.wh.get('/GoodsReceipt/GetActorList', { fromDate: TODAY }));
  if (ctx.dryReceipt) { const a = actorOf((al.find(x => x.id === ctx.dryReceipt) || {}).listStep, 'RECEIVED'); check('wh', 'Danh sách Chứng từ kho › Nhập kho có cột Người làm (phiếu ①)', FULL.wh, nameOf(a), a?.fullName === FULL.wh, 'D'); }
  const il = list(await C.wh.get('/MaterialIssue/GetActorList', { fromDate: TODAY }));
  if (ctx.receivedIssue) { const a = actorOf((il.find(x => x.id === ctx.receivedIssue) || {}).listStep, 'KITCHEN_RECEIVED'); check('wh', 'Danh sách Chứng từ kho › Xuất kho có người bếp nhận (phiếu ⑥)', FULL.kit, nameOf(a), a?.fullName === FULL.kit, 'D'); }
} catch (e) {
  check('?', 'Chạy hết kịch bản', 'Không lỗi chương trình', e.stack || e.message, false);
}

// ------------------------------------------------------------------ ảnh màn theo vai (--fe)
if (FE) {
  const { launch, sleep } = await import('./browser.mjs');
  const b = await launch({ fe: FE });
  try {
    for (const [k, screens] of [['wh', ['scm-today?tab=out', 'scm-docs?tab=issue', 'scm-docs?tab=gr']], ['scm', ['scm-today?tab=out', 'scm-docs?tab=issue']], ['kit', ['prod-kitchen-today']], ['kith', ['prod-kitchen-today']]]) {
      await b.login(U[k], PASS);
      for (const s of screens) for (const [w, h] of [[1366, 900], [390, 844]]) {
        await b.size(w, h); await b.go(s); await sleep(1200);
        await b.shot(path.join(OUT, `${U[k]}-${s.replace(/[?=&]/g, '-')}-${w}.png`));
        const e = b.drain(), tech = await b.techText();
        check(k, `Màn ${s} ${w}`, 'Không lỗi JS / 500, không chữ kỹ thuật', [...e.js, ...e.http, ...tech].join(' | ') || 'sạch', !e.js.length && !e.http.length && !tech.length);
      }
    }
    if (ctx.dryReceipt) { await b.login(U.wh, PASS); await b.go('scm-gr-detail?id=' + ctx.dryReceipt); await sleep(1200); await b.shot(path.join(OUT, 'phieu-nhan-nguoi-lam-1366.png')); }
  } finally { b.close(); }
}

finish();
process.exit(rows.some(r => r.result === RES.bad) ? 1 : 0);

function finish() {
  fs.mkdirSync(OUT, { recursive: true });
  const count = k => rows.filter(r => r.result === k).length;
  fs.writeFileSync(path.join(OUT, 'ket-qua.json'), JSON.stringify({ day: DAY, base: process.env.UAT_API, merged: [...MERGED], apply: APPLY, at: nowVn(), rows }, null, 2));
  const md = ['| KB | # | Vai | Việc | Kỳ vọng | Thực tế | Kết quả | Làn |', '|---|---|---|---|---|---|---|---|',
    ...rows.map(r => `| ${r.sc} | ${r.no} | \`${r.role}\` | ${r.what.replace(/\|/g, '/')} | ${r.expect.replace(/\|/g, '/')} | ${r.actual.replace(/\|/g, '/').replace(/\n/g, ' ').slice(0, 220)} | ${r.result} | ${r.lane} |`)];
  fs.writeFileSync(path.join(OUT, 'ket-qua.md'), md.join('\n') + '\n');
  console.log(`\nKẾT QUẢ ${DAY}: ${count(RES.ok)} đạt · ${count(RES.bad)} lỗi · ${count(RES.wait)} chờ làn khác · ${count(RES.skip)} bỏ qua → ${OUT}`);
}
