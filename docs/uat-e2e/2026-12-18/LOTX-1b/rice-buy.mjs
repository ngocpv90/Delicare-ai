// LOTX-1b – tạo 2 lô gạo [DEMO] qua API nghiệp vụ (phiếu mua → duyệt → gửi NCC → 2 lần nhận hàng → QC Đạt). Không chèn SQL.
// Chạy: DC_PASS=<mật khẩu admin DB dev> node rice-buy.mjs (ID kho / gạo / NCC của bộ seed-demo DEMOSQ88WL trên DB dev).
const base = 'http://localhost:5198';
const rice = '0D33DDE0-56F0-4473-ADCD-08DF5CCCDF60', kg = 'DC6CAECD-A7D1-45C9-EB96-08DF5CCCDF1E';
const wh = 'B37F04CA-7559-48A7-4739-08DF5CCCDF3E', sup = 'C8E1F854-B4C6-4703-9E74-08DF5CCCDF87';
const vn = n => new Date(Date.now() + 7 * 3600e3 + n * 864e5).toISOString().slice(0, 10);
const lr = await (await fetch(base + '/api/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: 'admin', passWord: process.env.DC_PASS }) })).json();
const H = { Authorization: 'Bearer ' + lr.data.token };
const j = async (m, u, body, form) => {
  const r = await fetch(base + u, { method: m, headers: { ...H, ...(body && !form ? { 'Content-Type': 'application/json' } : {}) }, body: body ? (form ? new URLSearchParams(body) : JSON.stringify(body)) : undefined });
  const x = await r.json(); if (x.responseCode && x.responseCode !== 200) throw new Error(u + ' ' + x.responseCode + ' ' + x.responseMessage); return x;
};
const slip = await j('POST', '/api/PurchaseRequest/CreateSlip', { note: '[DEMO] LOTX-1b gạo 2 lô', listLine: [{ ingredientId: rice, requiredDate: vn(1), quantity: 130, unitId: kg, supplierId: sup }] });
console.log(slip.responseMessage);
const slipId = slip.data.slip.id;
console.log((await j('POST', '/api/PurchaseRequest/DecideSlip', { id: slipId, approve: true, listGroupKey: [] })).responseMessage);
const po = (await j('GET', `/api/PurchaseOrder/GetAll?PurchaseRequestId=${slipId}&Page=1&PageSize=5`)).listData[0];
console.log('PO', po.purchaseOrderNumber || po.code, po.status);
await j('POST', '/api/PurchaseOrder/MarkSent', { Id: po.id, Channel: 'ZALO' }, true).catch(e => console.log('MarkSent', e.message));
const d = (await j('GET', `/api/PurchaseOrder/GetDetail?id=${po.id}`)).data;
const line = d.listLine[0];
for (const [q, exp, lot] of [[80, 40, '[DEMO]-LOTX-A'], [50, 55, '[DEMO]-LOTX-B']]) {
  const gr = await j('POST', '/api/GoodsReceipt/Create', { purchaseOrderId: po.id, warehouseId: wh, note: '[DEMO] LOTX-1b nhận gạo', listLine: [{ purchaseOrderLineId: line.id, receivedQuantity: q, supplierLotNumber: lot, manufactureDate: vn(0), expiryDate: vn(exp) }] });
  console.log(gr.responseMessage, gr.data.goodsReceipt.status);
  if (gr.data.qcInspectionId) console.log((await j('POST', '/api/QcInspection/Conclude', { id: gr.data.qcInspectionId, note: '[DEMO] QC đầu vào', listLine: [{ goodsReceiptLineId: gr.data.listLine[0].id, result: 'DAT', appearance: 'Khô', packaging: 'Nguyên' }] })).responseMessage);
  console.log('lot', gr.data.listLine[0].lotNumber || gr.data.listLine[0].materialLotId);
}
