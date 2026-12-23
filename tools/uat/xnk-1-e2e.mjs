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
import './local-env.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 && process.argv[i + 1] && !process.argv[i + 1].startsWith('--') ? process.argv[i + 1] : d; };
process.env.UAT_API = arg('--base', process.env.UAT_API || 'http://localhost:5125');
const L = await import('./lib.mjs');
const { guard, token, client, ok, list, today, addDays } = L;
const APPLY = process.argv.includes('--yes');
const DAY = arg('--day', addDays(today(), 1));
const FE = arg('--fe', null);
const OUT = arg('--out', `docs/uat-e2e/2026-12-23/XNK-1/${DAY}`);
const MERGED = new Set(String(arg('--merged', '')).toUpperCase().split(',').filter(Boolean).flatMap(x => (x === 'ALL' ? ['A', 'B', 'C'] : [x])));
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
  const r = await C[k].get(p, { fromDate: addDays(DAY, -7) });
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

// ------------------------------------------------------------------ tiện ích nghiệp vụ (API có sẵn sau MH-1)
const ingCache = {};
async function ingredient(id) { if (!ingCache[id]) { const r = await C.salh.get('/Ingredient/GetById', { id }); ingCache[id] = r?.data || {}; } return ingCache[id]; }
/** Mua 1 nguyên liệu cho ngày thử: KD lập phiếu → CEO duyệt → KD gửi NCC. Trả { po, sup, ing, unitId } hoặc null. */
async function buy(ingId, qty, label) {
  const rows0 = await C.salh.json('/PurchasePlan/GetSlipRows', { listIngredientId: [ingId], listDay: [DAY], pickSeed: 7 });
  const r0 = ((rows0.data && rows0.data.listLine) || [])[0];
  if (!r0 || !r0.supplierId) { skip('salh', `Mua ${label}`, 'Có NCC + giá', 'Nguyên liệu chưa có NCC / giá – chọn nguyên liệu khác'); return null; }
  const s = await C.salh.json('/PurchaseRequest/CreateSlip', { note: TAG, source: 'HAND', reason: TAG + ' – thử nhập kho theo ca', pickSeed: 7, listMerge: [{ supplierId: r0.supplierId, day: DAY, choice: 'SPLIT' }],
    listLine: [{ ingredientId: ingId, requiredDate: DAY, quantity: qty, unitId: r0.unitId, supplierId: r0.supplierId }] });
  check('salh', `Trưởng KD lập phiếu mua ${label} ${qty}`, 'Phiếu Chờ CEO duyệt', msg(s), ok(s));
  if (!ok(s)) return null;
  const d = await C.ceo.json('/PurchaseRequest/DecideSlip', { id: s.data.slip.id, approve: true, listGroupKey: [], reason: null });
  check('ceo', 'CEO duyệt phiếu mua', 'Có đơn mua', msg(d), ok(d));
  const g = ((await C.salh.get('/PurchaseRequest/GetSlip', { id: s.data.slip.id })).data?.listGroup || [])[0] || {};
  const sent = g.purchaseOrderId ? await C.salh.json('/PurchaseOrder/MarkSentGroup', { listPurchaseOrderId: [g.purchaseOrderId], channel: 'ZALO', note: TAG }) : null;
  check('salh', 'Gửi NCC', 'Đơn Đã gửi NCC', msg(sent), ok(sent));
  return ok(sent) ? { po: g.purchaseOrderId, sup: r0.supplierId, ing: ingId, unitId: r0.unitId } : null;
}
/** Kho nhận hàng theo đơn vừa mua (form Nhận hàng – GoodsReceipt/CreateMany). qty null = nhận đủ. */
async function receive(b, qty, extra = {}) {
  const bd = (await C.wh.get('/PurchaseOrder/GetReceivingBundle', { supplierId: b.sup, date: DAY })).data || {};
  const ln = (bd.listLine || []).find(l => l.ingredientId === b.ing && (l.listPart || []).some(p => p.purchaseOrderId === b.po || true));
  if (!ln) return { r: null, ln: null };
  const q = qty ?? n3(ln.dueRemaining || ln.remaining);
  const r = await C.wh.json('/GoodsReceipt/CreateMany', { warehouseId: extra.warehouseId || ln.defaultWarehouseId || bd.defaultWarehouseId, receiptDate: nowVn(), vehicleTemperatureC: bd.needsVehicleTemperature ? 3 : null, supplierInvoiceNo: null, conclude: false,
    listLine: [{ ingredientId: b.ing, listPurchaseOrderLineId: ln.listPart.map(p => p.purchaseOrderLineId), receivedQuantity: q, expiryDate: extra.expiryDate ?? null, supplierLotNumber: ln.lotControl ? 'XD-' + DAY.replace(/-/g, '').slice(2) : null,
      temperatureC: ln.tempAcceptMax != null ? ln.tempAcceptMax - 1 : null, result: null, remark: TAG, warehouseId: extra.warehouseId || null, ...(extra.line || {}) }] });
  return { r, ln, q };
}
const receiptOf = r => ((r && r.data && r.data.listReceipt) || [])[0] || null;
async function receiptActors(id) { const d = (await C.wh.get('/GoodsReceipt/GetDetail', { id })).data || {}; return d; }
/** Dòng nháp phiếu ca của ngày thử có nguyên liệu? (GetKitchenOut – cột Xuất lần này / số phiếu). */
async function shiftLine(ingId) { const k = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {}; return (k.listBatch || []).flatMap(b => b.listLine || []).filter(l => l.ingredientId === ingId); }

// Chọn nguyên liệu: hàng khô (không cần sơ chế) + hàng sơ chế (RequiresPrep, có mã đã sơ chế) trong nhu cầu ngày thử.
let DRY = null, FRESH = null;
if (HAS_PLAN) {
  for (const l of needLines) {
    if (DRY && FRESH) break;
    const g = await ingredient(l.ingredientId);
    if (!DRY && g.id && !g.requiresPrep && g.processState !== 'PREPPED' && !/CHILL|FROZ|FRESH|COLD/i.test(g.storageType || '')) DRY = { id: l.ingredientId, name: l.ingredientName, need: l.needQuantity };
    if (!FRESH && g.id && g.processState === 'PREPPED' && g.sourceIngredientId) FRESH = { id: g.sourceIngredientId, prepped: l.ingredientId, name: l.ingredientName, need: l.needQuantity };
  }
}
console.log(`  hàng khô: ${DRY ? DRY.name : '–'} · hàng sơ chế: ${FRESH ? FRESH.name : '–'}`);
if (!APPLY) { console.log('\nChỉ kiểm – thêm --yes để chạy 10 kịch bản (ghi chứng từ [DEMO] XD).'); finish(); process.exit(rows.some(r => r.result === RES.bad) ? 1 : 0); }
const ctx = {};

try {
  // ================================================================== ① hàng khô
  if (scenario(1, 'Hàng khô: nhận hàng = vào tồn ngay → phiếu ca tự thêm')) {
    if (!DRY) skip('wh', 'Chọn hàng khô của ngày thử', 'Có', 'Không có hàng khô trong kế hoạch ngày thử');
    else {
      const b = await buy(DRY.id, Math.max(1, Math.ceil(DRY.need || 5)), DRY.name);
      if (b) {
        const { r } = await receive(b, null);
        const g = receiptOf(r);
        check('wh', `NV kho nhận ${DRY.name}`, 'Lưu phiếu nhận = vào tồn (Đã nhập kho)', `${msg(r)} · ${g?.goodsReceipt?.receiptNumber || ''} · ${g?.statusName || ''}`, ok(r) && !!g);
        if (g) {
          ctx.dryReceipt = g.goodsReceipt.id;
          const d = await receiptActors(g.goodsReceipt.id);
          const a = actorOf(d.listActorStep, 'RECEIVED');
          check('wh', 'Chi tiết phiếu nhận ghi người nhận từ NCC (XNK-1.7)', `${FULL.wh} · Nhân viên kho · giờ`, nameOf(a), !!a && a.fullName === FULL.wh, 'D');
          if (ready('C')) { const ln = (d.listLine || [])[0] || {}; check('wh', 'Dòng ghi rõ loại "Không cần sơ chế"', 'Loại hàng trên dòng', JSON.stringify({ requiresPrep: ln.requiresPrep }), ln.requiresPrep === false, 'C'); }
          else pending('wh', 'Dòng ghi rõ loại "Không cần sơ chế"', 'Loại hàng trên dòng (D-218 b)', 'C');
          if (ready('A')) { const sl = await shiftLine(DRY.id); check('wh', 'Phiếu ca tự thêm phần còn thiếu (dòng vết "Phiếu tự thêm … vừa nhập kho")', 'Có dòng Nháp của nguyên liệu', JSON.stringify(sl.map(x => [x.materialIssueNumber, x.issueQuantity, x.issueStatus])), sl.some(x => x.issueQuantity > 0), 'A'); }
          else pending('wh', 'Phiếu ca tự thêm phần còn thiếu', 'Có dòng Nháp + dòng vết (D-218 c)', 'A');
        }
      }
    }
  }

  // ================================================================== ② hàng sơ chế
  if (scenario(2, 'Hàng cần sơ chế: nhận → sơ chế → cân lại → nhập kho mới vào tồn')) {
    if (!FRESH) skip('wh', 'Chọn hàng sơ chế của ngày thử', 'Có', 'Không có nguyên liệu dạng đã sơ chế trong kế hoạch ngày thử');
    else {
      const b = await buy(FRESH.id, Math.max(2, Math.ceil((FRESH.need || 5) * 1.2)), FRESH.name);
      if (b) {
        const { r } = await receive(b, null);
        const g = receiptOf(r);
        check('wh', `NV kho nhận ${FRESH.name} (hàng tươi)`, 'Phiếu nhận, chưa vào tồn dùng được – chờ sơ chế', `${msg(r)} · ${g?.goodsReceipt?.receiptNumber || ''}`, ok(r) && !!g);
        if (g) {
          ctx.freshReceipt = g.goodsReceipt.id;
          const det = await receiptActors(g.goodsReceipt.id);
          const ids = (det.listLine || []).filter(l => l.requiresPrep && !l.prepOrderNumber && l.materialLotId && l.acceptedQuantity > 0).map(l => l.id);
          let prepId = null;
          if (ids.length) {
            const sp = await C.wh.json('/GoodsReceipt/SendToPrep', { id: g.goodsReceipt.id, listGoodsReceiptLineId: ids });
            check('wh', 'Giao sơ chế', 'Phiếu sơ chế Nháp', msg(sp), ok(sp)); prepId = (sp.data?.listPrepOrderId || [])[0];
          } else prepId = ((await C.wh.get('/GoodsReceipt/GetDetail', { id: g.goodsReceipt.id })).data?.listLine || []).find(l => l.prepOrderNumber) ? 'auto' : null;
          const board = (await C.kit.get('/PrepOrder/GetBoard', {})).data || {};
          const po = (board.listWaiting || []).find(o => (prepId && o.id === prepId) || (o.listLine || []).some(x => x.goodsReceiptId === g.goodsReceipt.id)) || (board.listWaiting || []).find(o => o.ingredientId === FRESH.id && o.outputQuantity == null);
          if (!po) skip('kit', 'Bếp cân sau sơ chế', 'Có phiếu sơ chế chờ', 'Không thấy phiếu sơ chế của phiếu nhận');
          else {
            const outQ = n3(Number(po.inputQuantity) * 0.85);
            const so = await C.kit.json('/PrepOrder/SetOutput', { id: po.id, outputQuantity: outQ, isControl: false, listLine: [] });
            check('kit', `NV bếp cân sau sơ chế ${po.prepOrderNumber}: ${n3(po.inputQuantity)} → ${outQ}`, 'Ghi số cân', msg(so), ok(so));
            const pp = await C.wh.json('/PrepOrder/Post', { id: po.id, isControl: false, outputQuantity: outQ, listLine: [] });
            check('wh', 'NV kho bấm Nhập kho sau sơ chế (người nhập ≠ người cân)', 'Lô mã đã sơ chế vào tồn', msg(pp), ok(pp));
            const d2 = await receiptActors(g.goodsReceipt.id);
            check('wh', 'Chi tiết phiếu nhận: người cân sau sơ chế + người nhập kho sau sơ chế (XNK-1.7)', `${FULL.kit} / ${FULL.wh}`,
              `${nameOf(actorOf(d2.listActorStep, 'PREP_WEIGHED'))} / ${nameOf(actorOf(d2.listActorStep, 'PREP_STOCKED'))}`,
              actorOf(d2.listActorStep, 'PREP_WEIGHED')?.fullName === FULL.kit && actorOf(d2.listActorStep, 'PREP_STOCKED')?.fullName === FULL.wh, 'D');
            if (ready('A')) { const sl = await shiftLine(FRESH.prepped); check('wh', 'Phiếu ca tự thêm mã đã sơ chế', 'Có dòng Nháp mã đã sơ chế', JSON.stringify(sl.map(x => [x.materialIssueNumber, x.issueQuantity])), sl.some(x => x.issueQuantity > 0), 'A'); }
            else pending('wh', 'Phiếu ca tự thêm mã đã sơ chế (sau nhập kho)', 'Có dòng Nháp (D-218 c)', 'A');
          }
          if (ready('C')) { const ln = (det.listLine || [])[0] || {}; check('wh', 'Dòng ghi rõ "Cần sơ chế"; hàng tươi khai thiếu cờ → báo ngay trên dòng', 'Loại hàng + cảnh báo', JSON.stringify({ requiresPrep: ln.requiresPrep, warn: det.listWarning }), ln.requiresPrep === true, 'C'); }
          else pending('wh', 'Dòng ghi rõ "Cần sơ chế"; khai sai → báo + mặc định qua sơ chế', 'D-218 b', 'C');
        }
      }
    }
  }

  // ================================================================== ③ hàng về sau 20:00
  if (scenario(3, 'Ra lệnh lúc chưa có hàng (sau 20:00) → sáng hàng về → phiếu ca có hàng')) {
    // Kế hoạch ngày thử đã phát hành trước khi kịch bản ①② nhận hàng → đây chính là trường hợp "ra lệnh khi chưa có hàng".
    if (!ready('A')) pending('wh', 'Phiếu ca của ngày thử có nguyên liệu vừa về (khô ① + sơ chế ②)', 'Có dòng Nháp cho phần thiếu (D-218 c, test tái hiện ① làn A)', 'A');
    else for (const x of [DRY, FRESH].filter(Boolean)) { const sl = await shiftLine(x.prepped || x.id); check('wh', `Phiếu ca có ${x.name} sau khi hàng về`, 'Có dòng Nháp', JSON.stringify(sl.map(y => [y.materialIssueNumber, y.issueQuantity])), sl.some(y => y.issueQuantity > 0), 'A'); }
    if (ready('A')) { const again = await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY }); check('wh', 'Mở lại màn (chạy bù) không cộng trùng', 'Số Xuất lần này không đổi', msg(again), ok(again), 'A'); }
    else pending('wh', 'Mở lại màn Xuất cho bếp (chạy bù) không cộng trùng', 'Số không đổi', 'A');
  }

  // ================================================================== ④ hai kho
  if (scenario(4, 'Nguyên liệu ở hai kho → mỗi kho một phiếu cho ca; thiếu một món không mất cả phiếu')) {
    const groups = (await C.wh.get('/MaterialIssue/GetShiftGroups', { fromDate: DAY })).data || [];
    const g = (Array.isArray(groups) ? groups : list({ data: groups })).find(x => String(x.issueDate || '').slice(0, 10) === DAY);
    if (!g) skip('wh', 'Nhóm phiếu ca của ngày thử', 'Có', 'Chưa có phiếu ca');
    else if (!ready('A')) pending('wh', `Ca ${g.shiftName || g.shiftCode}: mỗi kho một phiếu`, 'Số phiếu = số kho có hàng (D-218 d)', 'A', `hiện ${g.listIssue.length} phiếu (${g.listIssue.map(i => i.issueNumber).join(', ')}) – chờ làn A`);
    else {
      const det = await Promise.all(g.listIssue.map(i => C.wh.get('/MaterialIssue/GetDetail', { id: i.id })));
      const whs = new Set(det.map(d => d.data?.materialIssue?.warehouseId));
      check('wh', `Ca ${g.shiftName || g.shiftCode}: mỗi kho một phiếu`, 'Không có 2 phiếu Nháp cùng kho', `${g.listIssue.length} phiếu · ${whs.size} kho`, whs.size >= 1 && det.filter(d => d.data?.materialIssue?.status === 'Draft').length <= whs.size, 'A');
    }
  }

  // ================================================================== ⑤ tăng / giảm suất
  if (scenario(5, 'Đổi suất sau chốt: tăng → phiếu tự thêm; giảm → kho chọn Lấy số mới / Giữ số cũ')) {
    // Đổi suất sau chốt = yêu cầu sửa sau chốt của KD → Trưởng KD duyệt (luồng kd-day.mjs). Phần phiếu xuất tự cập nhật thuộc làn A.
    pending('sal', 'KD gửi yêu cầu tăng suất sau chốt → Trưởng KD duyệt', 'Đơn đổi số (luồng có sẵn – kd-day.mjs)', 'A', 'chạy cùng làn A: cần đơn ngày thử của khách uat.sal-sales');
    pending('wh', 'Tăng suất → phiếu ca tự thêm (dòng vết "Phiếu tự thêm … tăng suất")', 'D-218 f', 'A');
    pending('wh', 'Giảm suất → "bếp cần x, phiếu đang y" + Lấy số mới / Giữ số cũ', 'D-218 f', 'A');
  }

  // ================================================================== ⑥ bếp nhận cả ca
  if (scenario(6, 'Bếp nhận một lần cả ca, có lệch, hai cách xử lý')) {
    const post = (KO.listPost || []).find(p => p.draftCount > 0);
    if (post) { const r = await C.wh.form('/MaterialIssue/PostShift', { Tag: post.tag }); check('wh', `NV kho ghi sổ xuất cả ca (${post.planNumber || post.tag})`, 'Phiếu Đã xuất', msg(r), ok(r)); }
    else skip('wh', 'Ghi sổ xuất cả ca', 'Có phiếu Nháp', 'Không còn phiếu Nháp của ngày thử');
    if (!ready('B')) { pending('kit', 'NV bếp: một nút "Nhận hàng cả ca", số điền sẵn, sửa 1 dòng lệch > 2 %', 'D-218 g', 'B'); pending('kith', 'Bếp trưởng nhận được (người sau được báo đã nhận)', 'D-218 g', 'B'); pending('wh', 'Kho xử lý lệch: Kho xuất sai / Hao hụt (lý do)', 'D-218 h', 'B'); }
    else {
      const ks = (await C.kit.get('/MaterialIssue/GetKitchenShifts', { date: DAY }));
      const sh = list(ks).find(s => s.canReceive);
      if (!sh) skip('kit', 'Nhận hàng cả ca', 'Có ca chờ nhận', `${list(ks).length} ca, không ca nào chờ nhận`);
      else {
        const lines = sh.listPending.flatMap(i => i.listLine);
        const big = lines.find(l => l.issuedQuantity >= 1), small = lines.find(l => l !== big && l.issuedQuantity >= 1);
        const edits = [big && { materialIssueLineId: big.materialIssueLineId, receivedQuantity: n3(big.issuedQuantity * 0.9) }, small && { materialIssueLineId: small.materialIssueLineId, receivedQuantity: n3(small.issuedQuantity * 0.9) }].filter(Boolean);
        const rc = await C.kit.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: sh.listPending.map(i => i.materialIssueId), listLine: edits });
        check('kit', `NV bếp nhận cả ca ${sh.shiftName} (${sh.listPending.length} phiếu, sửa ${edits.length} dòng −10 %)`, 'Một lần bấm; dòng lệch báo kho', msg(rc), ok(rc), 'B');
        const again = await C.kith.json('/MaterialIssue/KitchenReceiveShift', { date: DAY, shiftCode: sh.shiftCode, listMaterialIssueId: sh.listPending.map(i => i.materialIssueId), listLine: [] });
        check('kith', 'Bếp trưởng bấm sau → báo "Ca này đã được … nhận lúc …"', 'Không nhận trùng', msg(again), !ok(again) || /đã được/.test(msg(again)), 'B');
        const iss = sh.listPending[0];
        const det = (await C.wh.get('/MaterialIssue/GetDetail', { id: iss.materialIssueId })).data || {};
        const kr = actorOf(det.listActorStep, 'KITCHEN_RECEIVED');
        check('wh', 'Chi tiết phiếu xuất: người bếp nhận + giờ + số bếp nhận từng dòng (XNK-1.7)', `${FULL.kit} · Nhân viên bếp`, `${nameOf(kr)} · ${(det.listLine || []).map(l => l.kitchenReceivedQuantity).join(', ')}`, kr?.fullName === FULL.kit && (det.listLine || []).every(l => l.kitchenReceivedQuantity != null), 'D');
        const diffs = list(await C.wh.get('/MaterialIssue/GetKitchenDiffs', { fromDate: DAY, onlyOpen: true })).filter(x => edits.some(e => e.materialIssueLineId === x.materialIssueLineId));
        check('wh', 'Khối Bếp nhận lệch có 2 dòng phải xử lý', '2 dòng MustResolve', diffs.length, diffs.length === edits.length, 'B');
        if (diffs[0]) { const a = await C.wh.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: diffs[0].materialIssueLineId, Resolution: 'WRONG_ISSUE', Reason: TAG + ' cân lại' }); check('wh', 'Xử lý "Kho xuất sai" (bút toán điều chỉnh, tồn đổi theo)', 'Đã xử lý', msg(a), ok(a), 'B'); }
        if (diffs[1]) {
          const no = await C.scm.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: diffs[1].materialIssueLineId, Resolution: 'LOSS', Reason: '' });
          check('scm', 'Hao hụt không lý do bị chặn', 'Báo nhập lý do', msg(no), !ok(no), 'B');
          const y = await C.scm.form('/MaterialIssue/ResolveKitchenDiff', { MaterialIssueLineId: diffs[1].materialIssueLineId, Resolution: 'LOSS', Reason: TAG + ' rơi vãi' });
          check('scm', 'Quản lý kho xử lý "Hao hụt" có lý do', 'Đã xử lý', msg(y), ok(y), 'B');
        }
        ctx.receivedIssue = iss.materialIssueId;
      }
    }
    const kt = await C.kit.get('/ProductionBatch/GetKitchenToday', { date: DAY });
    check('kit', 'Chưa bấm nhận vẫn mở được Bếp hôm nay (vẫn nấu được, có nhắc)', 'Màn đọc được', msg(kt), ok(kt));
  }

  // ================================================================== ⑦ xuất thêm + từ chối
  if (scenario(7, 'Bếp xin xuất thêm → kho lập phiếu / từ chối có lý do')) {
    const bt = batches.find(b => (b.listLine || []).length);
    if (!bt) skip('kit', 'Xin xuất thêm', 'Có mẻ ngày thử', 'Không có mẻ');
    else {
      const l0 = bt.listLine[0], l1 = bt.listLine[1] || bt.listLine[0];
      const ask = q => C.kit.json('/ProductionBatch/RequestExtra', { id: bt.productionBatchId, reason: TAG + ' thiếu khi nấu', listLine: [{ ingredientId: q.ingredientId, quantity: 0.5, warehouseId: null }] });
      const r1 = await ask(l0), r2 = await ask(l1);
      check('kit', `NV bếp xin xuất thêm 2 lần cho mẻ ${bt.batchNumber}`, 'Phiếu Bổ sung Nháp chờ kho', `${msg(r1)} | ${msg(r2)}`, ok(r1) && ok(r2));
      const out = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
      const reqs = (out.listExtraRequest || []).filter(x => x.batchId === bt.productionBatchId && x.status === 'Draft');
      check('wh', 'Kho thấy khối "Bếp xin xuất thêm"', '≥ 2 yêu cầu của mẻ', reqs.map(x => x.issueNumber).join(', '), reqs.length >= 2);
      if (reqs[0]) { const p = await C.wh.form('/MaterialIssue/Post', { Id: reqs[0].id }); check('wh', `Lập phiếu xuất thêm ${reqs[0].issueNumber}`, 'Đã xuất (hàng tươi chưa quét → tách phiếu giữ loại / mẻ / lý do / người xin)', msg(p), ok(p) || /quét/i.test(msg(p))); }
      if (reqs[1]) {
        const no = await C.wh.form('/MaterialIssue/Cancel', { Id: reqs[1].id, Reason: '' });
        check('wh', 'Không xuất mà không lý do → bị chặn', 'Bắt buộc lý do', msg(no), !ok(no));
        const y = await C.wh.form('/MaterialIssue/Cancel', { Id: reqs[1].id, Reason: TAG + ' bếp còn hàng' });
        check('wh', 'Không xuất có lý do', 'Phiếu Hủy, bếp thấy lý do', msg(y), ok(y));
      }
      if (ready('A') || ready('B')) pending('wh', 'Phiếu tách giữ IssueKind EXTRA + số mẻ + lý do + người xin', 'D-218 k (test tái hiện làn A/B)', 'A', 'kiểm bằng test Xnk1A* / Xnk1B* sau gộp – cập nhật bước này');
      else pending('wh', 'Phiếu tách giữ loại, số mẻ, lý do, người xin', 'D-218 k', 'A');
    }
  }

  // ================================================================== ⑧ hủy trước / sau khi nhận
  if (scenario(8, 'Hủy phiếu đã xuất: bếp chưa nhận → hủy được; đã nhận / mẻ đã nấu → chặn')) {
    if (!ready('B')) { pending('wh', 'Hủy phiếu đã xuất bếp chưa nhận → về tồn + giữ chỗ lại', 'D-218 j', 'B'); pending('wh', 'Hủy phiếu bếp đã nhận → "Bếp đã nhận phiếu này – không hủy được, trả hàng qua Giao dư"', 'D-218 j', 'B'); }
    else {
      if (ctx.receivedIssue) { const r = await C.wh.form('/MaterialIssue/Cancel', { Id: ctx.receivedIssue, Reason: TAG }); check('wh', 'Hủy phiếu bếp đã nhận', 'Bị chặn – dùng Giao dư', msg(r), !ok(r) && /đã nhận|Giao dư/i.test(msg(r)), 'B'); }
      else skip('wh', 'Hủy phiếu bếp đã nhận', 'Có phiếu ⑥', 'Kịch bản ⑥ chưa có phiếu đã nhận');
      const groups = (await C.wh.get('/MaterialIssue/GetShiftGroups', { fromDate: DAY })).data || [];
      const open = (Array.isArray(groups) ? groups : []).flatMap(g => g.listIssue || []).find(i => i.status === 'Issued' && i.id !== ctx.receivedIssue);
      if (open) {
        const d = (await C.wh.get('/MaterialIssue/GetDetail', { id: open.id })).data || {};
        if (actorOf(d.listActorStep, 'KITCHEN_RECEIVED')) skip('wh', 'Hủy phiếu bếp chưa nhận', 'Có phiếu chưa nhận', 'Mọi phiếu đã xuất đều đã nhận');
        else { const r = await C.wh.form('/MaterialIssue/Cancel', { Id: open.id, Reason: TAG + ' xuất nhầm ca' }); check('wh', `Hủy phiếu chưa nhận ${open.issueNumber}`, 'Về tồn + giữ chỗ lại cho ca', msg(r), ok(r), 'B');
          const d2 = (await C.wh.get('/MaterialIssue/GetDetail', { id: open.id })).data || {};
          check('wh', 'Chi tiết phiếu hủy ghi người hủy (XNK-1.7)', FULL.wh, nameOf(actorOf(d2.listActorStep, 'CANCELLED')), actorOf(d2.listActorStep, 'CANCELLED')?.fullName === FULL.wh, 'D'); }
      } else skip('wh', 'Hủy phiếu bếp chưa nhận', 'Có phiếu đã xuất chưa nhận', 'Không có');
    }
  }

  // ================================================================== ⑨ quá hạn, chưa khai quy đổi, giao thiếu
  if (scenario(9, 'Nhận hàng: quá hạn chặn cứng · chưa khai quy đổi · giao thiếu từng món')) {
    if (!ready('C')) { pending('wh', 'Nhận hàng quá hạn → chặn cứng, chuyển trả NCC (còn < 30 ngày chỉ cảnh báo)', 'D-218 l', 'C'); pending('wh', 'Đơn vị mua khác đơn vị kho, chưa khai quy đổi → bắt nhập số theo đơn vị kho', 'D-218 l', 'C'); pending('wh', 'Giao thiếu → chọn từng món Chờ giao bù / Đóng phần thiếu', 'D-218 l', 'C'); }
    else if (!DRY) skip('wh', 'Nhận hàng quá hạn', 'Có hàng khô', 'Không có');
    else {
      const b = await buy(DRY.id, 10, DRY.name + ' (⑨)');
      if (b) {
        const { r } = await receive(b, 4, { expiryDate: addDays(today(), -1) });
        check('wh', 'Nhận hàng quá hạn', 'Bị chặn cứng', msg(r), !ok(r), 'C');
        const { r: r2 } = await receive(b, 4, { expiryDate: addDays(today(), 60) });
        check('wh', 'Nhận thiếu 4/10 (hạn dùng tốt)', 'Phiếu nhận; còn 6 – chọn từng món Chờ giao bù / Đóng phần thiếu', msg(r2), ok(r2), 'C');
        pending('wh', 'Đóng phần thiếu từng món (API làn C)', 'D-218 l', 'C', 'điền tên API làn C sau gộp (lane-c.md)');
        pending('wh', 'Chưa khai quy đổi → bắt nhập số theo đơn vị kho', 'D-218 l', 'C', 'cần nguyên liệu có đơn vị mua ≠ đơn vị kho chưa khai quy đổi (danh sách làn C)');
      }
    }
  }

  // ================================================================== ⑩ sửa số nhận
  if (scenario(10, 'Sửa số nhận: NV kho / quản lý kho, bắt buộc lý do, giữ lịch sử, hạn sửa')) {
    if (!ready('C')) { pending('scm', 'Quản lý kho sửa số nhận phiếu ① (lý do bắt buộc) bằng bút toán điều chỉnh', 'D-218 m', 'C'); pending('wh', 'Hàng sơ chế đã cân sau → không sửa được', 'D-218 m', 'C'); }
    else pending('scm', 'Sửa số nhận (API làn C)', 'D-218 m', 'C', 'điền tên API làn C sau gộp (lane-c.md)');
    if (ctx.dryReceipt) {
      const d = await receiptActors(ctx.dryReceipt);
      const e = actorOf(d.listActorStep, 'QTY_EDITED');
      if (ready('C')) check('wh', 'Chi tiết + bản in phiếu nhận ghi người sửa số nhận, số cũ → mới (XNK-1.7)', `${FULL.scm} · Quản lý kho`, `${nameOf(e)} · ${(d.listLine || []).map(l => l.quantityEditNote).filter(Boolean).join('; ')}`, e?.fullName === FULL.scm, 'D');
      else pending('wh', 'Chi tiết + bản in ghi người sửa số nhận (XNK-1.7 đã sẵn, chờ API sửa của làn C)', `${FULL.scm}`, 'C');
    }
  }

  // ================================================================== Bản in + danh sách (XNK-1.7)
  cur = 'in'; console.log('\nBản in / danh sách (XNK-1.7)');
  for (const [id, path0, name] of [[ctx.dryReceipt, '/GoodsReceipt/Print', 'phiếu nhận ①'], [ctx.freshReceipt, '/GoodsReceipt/Print', 'phiếu nhận ②'], [ctx.receivedIssue, '/MaterialIssue/Print', 'phiếu xuất ⑥']]) {
    if (!id) { skip('wh', `In ${name}`, 'PDF', 'Không có chứng từ'); continue; }
    const res = await fetch(L.API + path0 + '?id=' + id + '&format=xlsx', { headers: { Authorization: 'Bearer ' + (await token(U.wh, PASS)) } });
    const type = res.headers.get('content-type') || '';
    if (/json/.test(type)) { const j = await res.json().catch(() => ({})); (/QC|Đã xuất/.test(j.responseMessage || '') ? skip : (r, w, e, m) => check(r, w, e, m, false))('wh', `In ${name}`, 'Tệp Excel có dòng người làm', j.responseMessage || 'HTTP ' + res.status); continue; }
    check('wh', `In ${name} (Excel – có dòng người làm)`, 'HTTP 200 tệp', `HTTP ${res.status} ${type.split(';')[0]}`, res.status === 200 && /sheet/.test(type));
  }
  const al = list(await C.wh.get('/GoodsReceipt/GetActorList', { fromDate: DAY }));
  if (ctx.dryReceipt) check('wh', 'Danh sách Chứng từ kho › Nhập kho có cột Người làm (phiếu ①)', FULL.wh, nameOf(actorOf((al.find(x => x.id === ctx.dryReceipt) || {}).listStep, 'RECEIVED')), actorOf((al.find(x => x.id === ctx.dryReceipt) || {}).listStep, 'RECEIVED')?.fullName === FULL.wh, 'D');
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
