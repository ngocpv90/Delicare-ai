// MH-1.9 (D-217 c, k): quyền + menu Mua hàng – trình duyệt thật, DB dev.
// UAT_PASSWORD=… node tools/uat/mh-1-9-menu-rights.mjs --out <thư mục ảnh>
// uat.coo: không còn Phê duyệt › Phiếu mua, không duyệt được phiếu; uat.ceo: có mục + duyệt được (canDecide);
// mọi vai: menu ghi "Mua hàng", không còn "Đơn mua hàng" / "Kế hoạch & phiếu mua"; uat.ops-wh (chỉ Xem đơn mua) mở Mua hàng → danh sách đơn mua chỉ xem.
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-23/MH-1/sau-1.9'; fs.mkdirSync(OUT, { recursive: true });
const b = await launch();
const ok = [], bad = [];
const check = (name, cond, info = '') => { (cond ? ok : bad).push(name + (info ? ' – ' + info : '')); console.log(cond ? '  ĐẠT ' : '  LỖI ', name, info); };
const shot = async name => { for (const w of [1366, 390]) { await b.size(w, w < 600 ? 844 : 900); await sleep(800); await b.shot(`${OUT}/${name}-${w}.png`); } await b.size(1366, 900); };
const query = (path, params) => b.js(`Store.query(${JSON.stringify(path)}, ${JSON.stringify(params)}).then(x => ({ ok: x.ok, data: x.data, message: x.message }))`);
const menu = () => b.js(`(() => { const s = new Set(); (APP.menuItems ? APP.menuItems() : []).forEach(i => s.add(i.link + '|' + i.name)); document.querySelectorAll('a[href*="#/"]').forEach(a => s.add(a.getAttribute('href').replace(/^.*#\\//, '') + '|' + a.innerText.trim())); return [...s]; })()`);
const links = m => m.map(x => x.split('|')[0].replace(/^index\.html/, '')), names = m => m.map(x => x.split('|')[1]);
try {
  for (const u of ['uat.coo', 'uat.ceo', 'uat.sal-sales', 'uat.ops-wh', 'uat.fin-acc']) {
    await b.login(u, process.env.UAT_PASSWORD);
    await b.go('home'); await sleep(1800);
    const m = await menu();
    const n = names(m).join(' · ');
    check(`${u}: menu không còn "Đơn mua hàng" / "Kế hoạch & phiếu mua"`, !/Đơn mua hàng|Kế hoạch & phiếu mua/.test(n), '');
    const pm = await b.js(`!!(Store.perm('wf-inbox?type=scm-pm') || {}).edit`);
    if (u === 'uat.coo') check('uat.coo: không có Phê duyệt › Phiếu mua', !pm);
    if (u === 'uat.ceo') check('uat.ceo: có Phê duyệt › Phiếu mua', pm);
    if (u === 'uat.sal-sales' || u === 'uat.ops-wh') check(`${u}: có mục "Mua hàng"`, names(m).includes('Mua hàng'), n.slice(0, 200));
    if (u === 'uat.ceo' || u === 'uat.coo') {
      const r = await b.js(`Store.query('PurchaseRequest/GetSlips', { Tab: 'PENDING', Page: 1, PageSize: 5 }).then(x => ({ ok: x.ok, rows: (x.res && x.res.listData) || [], message: x.message }))`);
      const first = r.ok && (Array.isArray(r.rows) ? r.rows : [])[0];
      if (first && first.id) {
        const d = await query('PurchaseRequest/GetSlip', { id: first.id });
        check(`${u}: ${u === 'uat.ceo' ? 'duyệt được' : 'không duyệt được'} phiếu chờ ${first.number || ''}`, !!d.ok && d.data.canDecide === (u === 'uat.ceo'), 'canDecide=' + (d.data && d.data.canDecide));
      } else check(`${u}: đọc phiếu chờ duyệt`, false, (r.message || 'không có phiếu chờ') + ' ' + JSON.stringify(r).slice(0, 160));
      if (u === 'uat.ceo') { await b.go('wf-inbox?type=scm-pm'); await sleep(2000); await shot('ceo-phe-duyet-phieu-mua'); }
    }
    if (u === 'uat.ops-wh') {
      await b.go('scm-purchase'); await sleep(2500);
      const t = await b.js(`document.body.innerText`);
      const main = await b.js(`(document.querySelector('main, .main, #view, .content') || document.body).innerText`);
      check('uat.ops-wh: Mua hàng mở danh sách đơn mua chỉ xem (không thấy phiếu / nút duyệt)', /PO-/.test(main) && !/Lập phiếu|Duyệt phiếu|Phiếu mua PM-/.test(main), main.slice(0, 160).replace(/\s+/g, ' '));
      const po = await query('PurchaseOrder/GetAll', { page: 1, pageSize: 3 });
      check('uat.ops-wh: API đơn mua vẫn xem được (giữ dòng + quyền scm-po)', po.ok, po.message || '');
      await shot('kho-mua-hang-chi-xem-don');
    }
    if (u === 'uat.sal-sales') { await b.go('scm-purchase'); await sleep(2000); await shot('kinh-doanh-menu-mua-hang'); }
  }
  check('Không lỗi JS', b.errors.length === 0, b.errors.slice(0, 3).join(' | '));
} catch (e) {
  check('Chạy hết kịch bản', false, e.message);
} finally {
  console.log(`\nKẾT QUẢ: ${ok.length} đạt / ${bad.length} lỗi`);
  fs.writeFileSync(`${OUT}/ket-qua.json`, JSON.stringify({ ok, bad }, null, 2));
  await b.close();
  process.exit(bad.length ? 1 : 0);
}
