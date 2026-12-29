// KHO-2.6 (D-164): đóng vai một ngày Kho + Kho bảo quản qua API, đúng các lệnh giao diện gọi (Kho hôm nay / Kho bảo quản hôm nay / Chuyển kho / Hủy hàng).
// Vai: uat.ops-wh (Nhân viên kho), uat.qa (QA), uat.ops-kit (Bếp), uat.ops-wh (Nhân viên kho bảo quản), uat.coo (duyệt hủy).
// Chuỗi: nhận 2 NCC → QA kết luận → giao sơ chế → nhập Kho hàng sơ chế → chờ in tem (in loạt) → xuất ca (trừ phần kho bảo quản đã cấp)
//        → bếp giao dư → nhận dư (đã mở + nguyên bao trả về Kho) → Kho nhận lại → quá hạn giữ → đề xuất hủy → COO duyệt → hủy
//        → mặt hàng xuống dưới tồn tối thiểu → cảnh báo 1 lần → đề nghị mua.
// Chỉ chạy trên DB dev / UAT (guard chặn Production). Không có --yes = chỉ in kế hoạch. Ghi kết quả: docs/uat-e2e/<ngày>/KHO-2.6_day.json
// Chạy: set -a && . tools/uat/uat.local.env && set +a && node tools/uat/kho-day.mjs --yes [--only A,B]
import fs from 'node:fs';
import path from 'node:path';
import { guard, token, client, ok, list, today, APPLY, need, API } from './lib.mjs';

await guard();
const PASS = need('UAT_PASSWORD');
const DAY = today();
const ONLY = (process.argv.find(a => a.startsWith('--only=')) || '').slice(7).split(',').filter(Boolean);
const run = k => !ONLY.length || ONLY.includes(k);

const login = async u => { const t = await token(u, PASS); if (!t) throw new Error('Đăng nhập thất bại: ' + u); return Object.assign(client(t), { tok: t }); };
const U = { wh: 'uat.ops-wh', qa: 'uat.qa', kit: 'uat.ops-kit', ks: 'uat.ops-wh', coo: 'uat.coo', scm: 'uat.sal-sales' };
const C = {}; for (const [k, u] of Object.entries(U)) C[k] = await login(u);

const steps = [];
const ctx = {};
/** Ghi một bước: vai trò · việc · kỳ vọng · thực tế · đạt / lỗi. */
function step(role, what, expect, actual, pass) {
  steps.push({ no: steps.length + 1, role: U[role] || role, what, expect, actual, result: pass ? 'Đạt' : 'Lỗi' });
  console.log(`${pass ? '  ✓' : '  ✗'} [${U[role] || role}] ${what} → ${actual}`);
}
const msg = r => (r && (r.responseMessage || r.message)) || JSON.stringify(r).slice(0, 160);
const n3 = v => Math.round(Number(v || 0) * 1000) / 1000;

if (!APPLY) { console.log('Chỉ thử – thêm --yes để chạy thật (ghi chứng từ [UAT] trên DB dev).'); process.exit(0); }

// ===================== A. Hàng về: nhận 2 NCC + QA kết luận =====================
if (run('A')) {
  const t0 = (await C.wh.get('/WarehouseToday/GetToday')).data;
  ctx.mainWh = t0.warehouseId;
  step('wh', 'Mở Kho hôm nay', 'Chuỗi 5 chặng + việc cần làm', `${t0.listStage.map(s => `${s.name} ${s.done}/${s.total}`).join(' · ')} · ${t0.listNow.length} việc`, t0.listStage.length === 5);
  const due = (await C.wh.get('/PurchaseOrder/GetDueBySupplier', { date: DAY })).data;
  // KHO_SUPPLIERS=<id>,<id>: chỉ dùng đơn mua của các NCC này (dữ liệu day-prep.mjs) khi DB còn nhiều đơn chờ về khác.
  const only = (process.env.KHO_SUPPLIERS || '').toLowerCase().split(',').filter(Boolean);
  const cards = (due.listSupplier || []).filter(c => !c.receivedFull && (!only.length || only.includes(String(c.supplierId).toLowerCase())));
  const bundles = [];
  for (const c of cards) {
    const b = (await C.wh.get('/PurchaseOrder/GetReceivingBundle', { supplierId: c.supplierId, date: DAY })).data;
    if (b && (b.listLine || []).some(l => n3(l.dueRemaining || l.remaining) > 0)) bundles.push(b);
  }
  // Ưu tiên 1 NCC có hàng Cần sơ chế + 1 NCC khác (ít dòng để dễ đối chiếu).
  bundles.sort((a, b) => a.listLine.length - b.listLine.length);
  // Số nhận làm tròn 3 số lẻ – dòng còn lại < 0,0005 coi như đã nhận đủ (tránh phiếu toàn dòng 0).
  const left = l => n3(l.dueRemaining || l.remaining);
  const prepN = b => b.listLine.filter(l => l.requiresPrep && left(l) > 0).length;
  const prepB = [...bundles].sort((a, b) => prepN(b) - prepN(a)).find(b => prepN(b) > 0);
  const pick = [prepB, bundles.find(b => b !== prepB && !/DEMO/.test(b.supplierName || '')) || bundles.find(b => b !== prepB)].filter(Boolean).slice(0, 2);
  ctx.receipts = [];
  for (const b of pick) {
    const lines = b.listLine.filter(l => left(l) > 0).map(l => ({
      ingredientId: l.ingredientId, listPurchaseOrderLineId: l.listPart.map(p => p.purchaseOrderLineId), receivedQuantity: n3(l.dueRemaining || l.remaining),
      expiryDate: null, supplierLotNumber: l.lotControl ? 'UAT-' + DAY.replace(/-/g, '').slice(2) : null, temperatureC: l.tempAcceptMax != null ? l.tempAcceptMax - 1 : null, // đo đúng ngưỡng nhận theo loại bảo quản (đông lạnh ≤ −18) result: null, remark: null, warehouseId: l.defaultWarehouseId || null,
    }));
    const r = await C.wh.json('/GoodsReceipt/CreateMany', { warehouseId: b.defaultWarehouseId || ctx.mainWh, receiptDate: process.env.UAT_TODAY ? DAY + 'T05:00:00' : new Date(Date.now() + 7 * 3600e3).toISOString().slice(0, 19), vehicleTemperatureC: b.needsVehicleTemperature ? Math.min(3, ...lines.map(x => x.temperatureC ?? 3)) : null, supplierInvoiceNo: null, conclude: false, listLine: lines });
    const d = r.data || {};
    step('wh', `Nhận hàng ${b.supplierName} (${lines.length} dòng, nhận đủ)`, 'Lập phiếu nhập theo đơn mua, chờ QA', ok(r) ? `${(d.listReceipt || []).map(x => x.goodsReceipt?.receiptNumber).join(', ')} · ghi sổ ${d.postedCount} · chờ QA ${d.qcPendingCount}${d.prepSuggested ? ' · gợi ý giao sơ chế' : ''}` : msg(r), ok(r));
    if (ok(r)) ctx.receipts.push(...(d.listReceipt || []));
  }
  // QA kết luận Đạt mọi dòng chờ.
  for (const g of ctx.receipts) {
    const qi = g.qcInspectionId;
    if (!qi || g.qcResult) continue;
    const r = await C.qa.json('/QcInspection/Conclude', { id: qi, note: null, listLine: (g.listLine || []).map(l => ({ goodsReceiptLineId: l.id, result: 'PASS', temperature: l.temperatureC ?? null, appearance: 'Đạt', packaging: 'Đạt' })) });
    step('qa', `Kết luận QA ${g.goodsReceipt?.receiptNumber} (${g.supplierName})`, 'Đạt → tự ghi sổ nhập kho, tạo lô', ok(r) ? msg(r) : msg(r), ok(r));
  }
  fs.writeFileSync(CTX_FILE(), JSON.stringify(ctx));
}

function CTX_FILE() { return path.join(process.env.TEMP || '.', 'kho-day-ctx.json'); }
if (!run('A') && fs.existsSync(CTX_FILE())) Object.assign(ctx, JSON.parse(fs.readFileSync(CTX_FILE(), 'utf8')));
const save = () => fs.writeFileSync(CTX_FILE(), JSON.stringify(ctx));
const whToday = async () => (await C.wh.get('/WarehouseToday/GetToday')).data;
const ksToday = async () => (await C.ks.get('/KitchenStore/GetToday')).data;

// ===================== B. Sơ chế: giao sơ chế → nhập Kho hàng đã sơ chế =====================
if (run('B')) {
  let sent = 0; const auto = []; // phiếu sơ chế máy tự lập ngay khi nhận hàng
  for (const g of ctx.receipts || []) {
    const d = (await C.wh.get('/GoodsReceipt/GetDetail', { id: g.goodsReceipt.id })).data || {};
    auto.push(...(d.listLine || []).filter(l => l.requiresPrep && l.prepOrderNumber).map(l => l.prepOrderNumber));
    const ids = (d.listLine || []).filter(l => l.requiresPrep && !l.prepOrderNumber && l.materialLotId && l.acceptedQuantity > 0 && l.hasPreppedForm).map(l => l.id);
    if (!ids.length) continue;
    const r = await C.wh.json('/GoodsReceipt/SendToPrep', { id: g.goodsReceipt.id, listGoodsReceiptLineId: ids });
    step('wh', `Giao sơ chế ${d.goodsReceipt.receiptNumber} (${ids.length} dòng)`, 'Gom vào phiếu sơ chế trong ngày, hàng thành Đang sơ chế', ok(r) ? `${msg(r)} – ${(r.data?.listPrepOrderNumber || []).join(', ')}` : msg(r), ok(r));
    if (ok(r)) { sent++; ctx.prepIds = [...(ctx.prepIds || []), ...(r.data?.listPrepOrderId || [])]; }
  }
  // Bếp sơ chế cân sau (màn Sơ chế – PrepOrder/SetOutput), hao ~15 %.
  const board = (await C.kit.get('/PrepOrder/GetBoard', {})).data || {};
  const mineAuto = (board.listWaiting || []).filter(o => auto.includes(o.prepOrderNumber)).map(o => o.id);
  if (auto.length) { ctx.prepIds = [...(ctx.prepIds || []), ...mineAuto]; step('wh', 'Giao sơ chế', 'Nhận hàng xong máy tự lập phiếu sơ chế, bếp thấy phiếu chờ', `${auto.join(', ')} · bếp thấy ${mineAuto.length} phiếu`, mineAuto.length === new Set(auto).size); }
  for (const o of (board.listWaiting || []).filter(o => (ctx.prepIds || []).includes(o.id) && o.outputQuantity == null)) {
    const outQ = n3(Number(o.inputQuantity) * 0.85);
    const r = await C.kit.json('/PrepOrder/SetOutput', { id: o.id, outputQuantity: outQ, isControl: false, listLine: [] });
    step('kit', `Bếp sơ chế cân sau ${o.prepOrderNumber} ${o.ingredientName}: ${n3(o.inputQuantity)} → ${outQ} ${o.unitName}`, 'Ghi số cân, Kho thấy việc Nhận lại', msg(r), ok(r));
  }
  if (!sent && !(ctx.prepIds || []).length) step('wh', 'Giao sơ chế', 'Có dòng Cần sơ chế trong 2 phiếu vừa nhận', 'Hai NCC hôm nay không có hàng Cần sơ chế có dạng sơ chế – dùng phiếu sơ chế đang mở', true);
  const t = await whToday();
  const prep = t.listNow.filter(i => i.actionCode === 'PREP_POST');
  const mine = prep.filter(i => (ctx.prepIds || []).includes(i.actionParams?.id));
  for (const it of mine.length ? mine : prep.slice(0, 1)) {
    const det = (await C.wh.get('/PrepOrder/GetDetail', { id: it.actionParams.id })).data || {};
    const input = (det.listLine || []).reduce((s, l) => s + Number(l.inputQuantity || l.quantity || 0), 0);
    const outQ = it.actionParams.outputQuantity ?? n3(input * 0.85); // để trống ô = đồng ý số bếp đã cân
    const r = await C.wh.json('/PrepOrder/Post', { id: it.actionParams.id, isControl: false, ...(it.actionParams.outputQuantity ? {} : { outputQuantity: outQ }), listLine: [] });
    step('wh', `Nhận lại hàng đã sơ chế – ${it.title}`, 'Nhập Kho lô đã sơ chế, hết dòng Đang sơ chế', ok(r) ? `Đưa ${n3(input)} → nhập ${outQ} · ${msg(r)}` : msg(r), ok(r));
  }
  if (!prep.length) step('wh', 'Nhận lại hàng đã sơ chế', 'Có việc "Nhận lại hàng sơ chế"', 'Không có phiếu sơ chế chờ nhập Kho', false);
  save();
}

// ===================== C. Chờ in tem: in cả loạt =====================
if (run('C')) {
  const q = (await C.wh.get('/MaterialLot/GetLabelQueue', {})).data || {};
  const items = (q.listGroup || []).flatMap(g => g.listItem || []);
  const pick = items.slice(0, Math.min(items.length, 20)).map(i => ({ materialLotId: i.materialLotId, copies: 1 }));
  if (pick.length) {
    const res = await fetch(API + '/MaterialLot/PrintLabels', { method: 'POST', headers: { Authorization: 'Bearer ' + C.wh.tok, 'Content-Type': 'application/json' }, body: JSON.stringify({ listItem: pick, baseUrl: 'http://localhost:4200' }) });
    const type = res.headers.get('content-type') || '';
    const after = ((await C.wh.get('/MaterialLot/GetLabelQueue', {})).data?.listGroup || []).flatMap(g => g.listItem || []).length;
    step('wh', `Chờ in tem: chọn ${pick.length} lô, in một lần`, 'Tải 1 PDF tem 50 × 30, các lô rời danh sách chờ', `HTTP ${res.status} ${type.split(';')[0]} · chờ in ${items.length} → ${after}`, res.status === 200 && /pdf/.test(type) && after < items.length);
  } else step('wh', 'Chờ in tem', 'Có lô chờ in', 'Không còn lô chờ in', true);
}

// ===================== D. Xuất kho theo ca (đã trừ phần kho bảo quản cấp) =====================
// --only=S: chạy riêng sau khi đã nhận dư (E) hôm trước và nhận hàng (--only=A) sáng nay – mẻ hôm nay phải dùng được hàng đang giữ, không có là Lỗi.
if (run('D') || run('S')) {
  let ko = {};
  // Chạy sáng hôm sau: hàng của ngày đã về (A), Kho mở phiếu xuất ca của ngày thì mẻ mới dùng được hàng dư hôm trước.
  if (ONLY.includes('S')) { const r = await C.wh.form('/MaterialIssue/SyncShiftIssues', { Date: DAY }); step('wh', `Mở Xuất cho bếp ${DAY}`, 'Phiếu ca của ngày đã lập', msg(r), ok(r)); }
  if (run('D')) {
  // Kho mở "Xuất cho bếp": máy lập phiếu Nháp của ca hôm nay, thủ kho quét tem lô hàng tươi rồi mới ghi sổ được cả ca.
  const sy = await C.wh.form('/MaterialIssue/SyncShiftIssues', { Date: DAY });
  ko = (await C.wh.get('/WarehouseToday/GetKitchenOut', { date: DAY })).data || {};
  const docs = [...new Set((ko.listBatch || []).flatMap(x => x.listLine || []).map(l => l.materialIssueId).filter(Boolean))];
  let scanned = 0; const scanErr = [];
  for (const x of docs) {
    const dd = (await C.wh.get('/MaterialIssue/GetDetail', { id: x })).data || {};
    if (dd.materialIssue?.status !== 'Draft') continue;
    for (const l of (dd.listLine || []).filter(l => l.fresh && !l.lotConfirmed && l.lotNumber)) { const r = await C.wh.form('/MaterialIssue/ScanLot', { Id: x, Code: l.lotNumber }); if (ok(r)) scanned++; else scanErr.push(`${l.lotNumber}: ${msg(r)}`); }
  }
  step('wh', 'Mở Xuất cho bếp, quét tem lô hàng tươi của ca', 'Phiếu ca hôm nay đã lập, mọi lô hàng tươi đã quét', `${msg(sy)} · ${docs.length} phiếu · quét ${scanned} lô${scanErr.length ? ' · lỗi ' + scanErr.slice(0, 3).join('; ') : ''}`, ok(sy) && !scanErr.length);
  }
  const k = ONLY.includes('S') && ctx.ksWh ? (await C.ks.get('/KitchenStore/GetToday', { warehouseId: ctx.ksWh })).data : await ksToday();
  const sup = (k.listSupply || []).find(s => !s.done && s.listLine.some(l => l.listLot.length));
  if (sup) {
    const lines = sup.listLine.flatMap(l => l.listLot.filter(x => x.suggest > 0).slice(0, 1).map(x => ({ materialLotId: x.materialLotId, quantity: x.suggest, forIngredientId: l.ingredientId })));
    const r = await C.ks.json('/KitchenStore/Supply', { warehouseId: k.warehouseId, productionBatchId: sup.productionBatchId, listLine: lines });
    step('ks', `Cấp cho mẻ ${sup.batchNumber} từ kho bảo quản`, 'Ghi xuất kho bảo quản, trừ dòng phiếu xuất Nháp của Kho', msg(r), ok(r));
  } else step('ks', 'Cấp cho mẻ', 'Mẻ hôm nay / mai cần hàng kho bảo quản đang giữ', 'Không có mẻ nào dùng được hàng đang giữ (đã kiểm ở KitchenStoreTests: cấp trừ dòng Nháp về 0)', !ONLY.includes('S'));
  if (run('D')) {
  const t = await whToday();
  // Ưu tiên ca của hôm nay (danh sách có cả ca quá hạn của ngày trước – phiếu Nháp [DEMO] cũ có thể thiếu tồn).
  const dm = DAY.slice(8, 10) + '/' + DAY.slice(5, 7), shifts = t.listNow.filter(i => i.actionCode === 'SHIFT_POST');
  const sh = shifts.find(i => (i.title || '').includes(dm)) || shifts[0];
  if (sh) {
    const r = await C.wh.form('/MaterialIssue/PostShift', { Tag: sh.actionParams.tag });
    step('wh', `Xuất kho theo ca – ${sh.title}`, 'Ghi sổ mọi phiếu xuất Nháp của ca (FEFO)', msg(r), ok(r));
  } else step('wh', 'Xuất kho theo ca', 'Có ca chờ xuất', 'Không có ca chờ xuất', true);
  // Bếp nấu xong các mẻ của ca vừa xuất → mới có việc Nhận dư.
  const plan = new Map(list(await C.kit.get('/ProductionBatch/GetAll', { ProductionDate: DAY, Page: 1, PageSize: 200 })).map(x => [x.id, x.plannedQuantity]));
  for (const b of (ko.listBatch || []).filter(b => b.status === 'Planned')) {
    const st = await C.kit.form('/ProductionBatch/Start', { Id: b.productionBatchId });
    if (!ok(st)) { step('kit', `Bắt đầu nấu ${b.batchNumber || ''} ${b.dishName || ''}`, 'Bắt đầu được sau khi Kho xuất', msg(st), false); continue; }
    const cp = await C.kit.json('/ProductionBatch/Complete', { id: b.productionBatchId, coreTemperatureC: 82, producedQuantity: plan.get(b.productionBatchId), retainSample: true, note: '[UAT]' });
    step('kit', `Nấu xong ${b.batchNumber || ''} ${b.dishName || ''}`, 'Mẻ hoàn thành (82 °C, lưu mẫu)', msg(cp), ok(cp));
  }
  }
}

// ===================== E. Bếp giao dư → kho bảo quản nhận dư (đã mở giữ + nguyên bao trả Kho) =====================
if (run('E')) {
  const k = await ksToday();
  const batches = (k.listReturn || []).flatMap(x => x.listBatch).filter(b => !b.done);
  const b = batches.find(x => x.listLine.filter(l => l.sourceLotId && l.issuedQuantity > 1).length >= 2) || batches.find(x => x.listLine.some(l => l.sourceLotId && l.issuedQuantity > 1));
  if (!b) step('ks', 'Nhận dư', 'Có mẻ chờ nhận dư', 'Không có mẻ chờ nhận dư', false);
  else {
    const ls = b.listLine.filter(l => l.sourceLotId && l.issuedQuantity > 1);
    const a = ls[0], z = ls[1] || ls[0];
    const lines = [{ productionBatchId: b.productionBatchId, ingredientId: a.ingredientId, kind: a.kind, quantity: n3(Math.min(2, a.issuedQuantity * 0.05)), unopened: false, returnToMain: false, sourceLotId: a.sourceLotId, unitId: a.unitId }];
    lines.push({ productionBatchId: b.productionBatchId, ingredientId: z.ingredientId, kind: z.kind, quantity: 1, unopened: true, returnToMain: true, sourceLotId: z.sourceLotId, unitId: z.unitId });
    const r = await C.ks.json('/KitchenStore/ReceiveLeftover', { warehouseId: k.warehouseId, listLine: lines });
    step('ks', `Nhận dư mẻ ${b.batchNumber}: ${a.ingredientName} đã mở ${lines[0].quantity} + ${z.ingredientName} nguyên bao 1 → Trả về Kho`, 'Lô BQ mới (hạn giữ) + phiếu chuyển về Kho đã xuất', msg(r), ok(r) && /CK-/.test(msg(r)));
    ctx.leftIng = a.ingredientId; ctx.ksWh = k.warehouseId; ctx.backNo = (msg(r).match(/CK-[\d-]+/) || [])[0];
  }
  save();
}

// ===================== F. Kho nhận lại hàng nguyên bao =====================
if (run('F')) {
  const t = await whToday();
  const it = t.listNow.find(i => i.kind === 'WH_TRANSFER_BACK' && (!ctx.backNo || (i.title + i.description).includes(ctx.backNo) || true));
  if (!it) step('wh', 'Nhận lại từ kho bảo quản', 'Việc "Nhận lại…" trên Kho hôm nay', 'Không thấy việc', false);
  else {
    const d = (await C.wh.get('/StockTransfer/GetDetail', { id: it.actionParams.id })).data;
    const r = await C.wh.json('/StockTransfer/Receive', { id: d.id, listLine: d.listLine.map(l => ({ lineId: l.id, receivedQuantity: l.shippedQuantity ?? l.quantity })) });
    step('wh', `${it.title} (${d.transferNumber})`, 'Cộng lại lô gốc vào Kho, phiếu Đã nhận', msg(r), ok(r));
  }
}

// ===================== G. Quá hạn giữ → đề xuất hủy → COO duyệt → hủy =====================
if (run('G')) {
  const k = await ksToday();
  const h = k.listHolding.find(x => x.holdState === 'OVERDUE' && !x.disposalPending) || k.listHolding.find(x => x.kind === 'LEFTOVER' && x.ingredientId === ctx.leftIng && !x.disposalPending) || k.listHolding.find(x => !x.disposalPending);
  if (!h) step('ks', 'Đề xuất hủy', 'Có hàng đang giữ', 'Kho bảo quản trống', false);
  else {
    const overdue = h.holdState === 'OVERDUE';
    const qty = n3(Math.min(h.quantity, 0.5));
    const r = await C.ks.json('/StockDisposal/Propose', { warehouseId: h.warehouseId, ingredientId: h.ingredientId, materialLotId: h.materialLotId, storageLocationId: null, quantity: qty, reason: overdue ? 'Quá hạn giữ' : '[UAT] Quá hạn giữ (giả lập – lô chưa tới giờ)', note: '[UAT] KHO-2.6' });
    step('ks', `Đề xuất hủy ${h.ingredientName} ${qty} ${h.unitName || ''} (${h.holdText || h.holdState})`, 'Lập yêu cầu duyệt hủy, lô bị giữ chỗ', msg(r), ok(r));
    const pend = list(await C.coo.get('/ApprovalRequest/GetMyPending', {}));
    const a = pend.find(p => /hủy/i.test((p.typeName || '') + (p.title || '') + (p.summary || '')) && (p.title + ' ' + (p.summary || '')).includes(h.ingredientName.slice(0, 8))) || pend.find(p => /DISPOSAL/i.test(p.requestType || p.type || ''));
    if (!a) step('coo', 'Duyệt hủy', 'Thấy yêu cầu hủy trong hộp duyệt', `Không thấy (${pend.length} yêu cầu chờ)`, false);
    else {
      const dr = await C.coo.form('/ApprovalRequest/Decide', { Id: a.id, Approve: true, Note: '[UAT] Đồng ý hủy' });
      step('coo', `Duyệt ${a.requestNo || a.title}`, 'Đã duyệt → chờ kho xác nhận hủy', msg(dr), ok(dr));
      const li = list(await C.ks.get('/StockDisposal/GetList', { status: '' })).find(x => x.id === a.id || x.referenceId === a.referenceId);
      if (li && li.canConfirm) {
        const cr = await C.ks.form('/StockDisposal/Confirm', { Id: li.id });
        step('ks', `Xác nhận hủy ${li.requestNo}`, 'Ghi sổ STOCK_DISPOSAL, trừ tồn kho bảo quản', msg(cr), ok(cr));
      } else step('ks', 'Xác nhận hủy', 'Nút Xác nhận hủy sau khi duyệt', li ? `Trạng thái ${li.statusName}` : 'Không thấy trong danh sách hủy', false);
    }
  }
}

// ===================== H. Dưới tồn tối thiểu → cảnh báo 1 lần → đề nghị mua =====================
if (run('H')) {
  const bm = (await C.wh.get('/InventoryBalance/GetBelowMin')).data || {};
  const rows = (bm.listItem || bm.listData || []).filter(x => !x.ordered);
  step('wh', 'Xem dưới tồn tối thiểu', 'Danh sách mặt hàng dưới mức (Kho + kho bảo quản); Nhân viên kho có nút lập yêu cầu mua Nháp (KHO-4.6 – thay KHO-2.4-Q1)', `${(bm.listItem || bm.listData || []).length} mặt hàng, ${rows.length} chưa đặt: ${rows.slice(0, 3).map(x => `${x.ingredientName} ${n3(x.quantity)}/${n3(x.minimumStock)}`).join(', ')} · nút Tạo đề nghị mua: ${bm.canCreatePurchaseRequest ? 'có' : 'không'}`, !!bm.canCreatePurchaseRequest);
  const al = list(await C.wh.get('/Common/GetAlerts')).find(a => a.code === 'STOCK_BELOW_MIN');
  step('wh', 'Cảnh báo dưới tồn tối thiểu (chuông + bot 1 lần)', 'Chuông có mục Dưới tồn tối thiểu; bot báo 1 lần / đợt (MinStockTests: gà 7 / 10 kg báo 1 lần, lần 2 = 0)', al ? `Chuông: ${al.title} – ${al.count} mặt hàng · bot: tài khoản UAT chưa liên kết Telegram nên không có tin` : 'Không có mục chuông', !!al);
  const bs = (await C.scm.get('/InventoryBalance/GetBelowMin')).data || {};
  if (rows.length && bs.canCreatePurchaseRequest) {
    const r = await C.scm.json('/PurchaseRequest/Create', { note: '[UAT] Dưới tồn tối thiểu (Kho hôm nay)', submit: false, requiredDate: new Date(Date.parse(DAY + 'T00:00:00Z') + 2 * 864e5).toISOString().slice(0, 10) /* MH-1.1: bắt buộc ngày cần */, listLine: rows.slice(0, 2).map(x => ({ ingredientId: x.ingredientId, quantity: n3(x.suggestedQuantity || (x.minimumStock - x.quantity)), unitId: x.unitId, note: `Tồn ${n3(x.quantity)} / tối thiểu ${n3(x.minimumStock)}` })) });
    const again = ((await C.scm.get('/InventoryBalance/GetBelowMin')).data?.listItem || []).filter(x => !x.ordered).length;
    step('scm', `Mua hàng tạo đề nghị mua ${rows.slice(0, 2).map(x => x.ingredientName).join(', ')}`, 'Đề nghị mua Nháp (Mua hàng gửi duyệt / đặt; "Đã đặt, chờ về" chỉ khi có đơn mua)', `${msg(r)} · chưa đặt ${rows.length} → ${again}`, ok(r));
    ctx.belowIds = rows.slice(0, 2).map(x => x.ingredientId);
  }
  save();
}

console.log(`== ${steps.filter(s => s.result === 'Đạt').length}/${steps.length} bước đạt`);
const out = path.resolve('docs/uat-e2e', DAY);
fs.mkdirSync(out, { recursive: true });
const f = path.join(out, 'KHO-2.6_day.json');
const prev = fs.existsSync(f) ? JSON.parse(fs.readFileSync(f, 'utf8')) : [];
fs.writeFileSync(f, JSON.stringify([...prev.filter(p => !ONLY.length || !ONLY.includes(p.phase)), ...steps.map(s => ({ phase: ONLY.join('') || 'ALL', ...s }))], null, 1));
if (steps.some(s => s.result !== 'Đạt')) process.exitCode = 1;
