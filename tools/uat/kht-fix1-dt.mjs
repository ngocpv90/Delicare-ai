// KHT-FIX-1.4 (b): thử nốt A15 A17 A38 B35 B36 B37 B47 B60 D15 F3 F11 (KHT_DOI_CHIEU.md) trên giao diện thật – chỉ mở / hủy hộp thoại, không ghi dữ liệu.
// Chạy: set -a; . tools/uat/uat.local.env; set +a; node tools/uat/kht-fix1-dt.mjs   (FE 4280 → API công tắc bật)
import { launch, sleep } from './browser.mjs';
const out = {}; const W = +(process.env.W || 1366);
const b = await launch({ fe: 'http://localhost:4280', width: W, height: 900 });
const ready = async () => { await b.waitFor(`!/Đang tải|Đang tính/.test((document.querySelector('#content')||{}).innerText||'Đang tải')`, 60000).catch(() => {}); await sleep(1500);  await b.js(`(()=>{const r=document.querySelector('#content tr.fw-cus.closed[data-owc], #content tr.fw-cus[data-owc]');if(r&&r.classList.contains('closed'))r.click()})()`); await sleep(600); };
const hash = () => b.js(`location.hash`);
const rec = (k, ok, ev) => { out[k] = { ok, ev }; console.log(k, ok ? 'ĐẠT' : 'CHƯA', ev); };
try {
  await b.login(process.env.WHO||'uat.sal-sales', process.env.UAT_PASSWORD);
  // A15: trang 2 danh sách tuần → mở tuần → ‹ Danh sách → vẫn trang 2
  await b.go('menu-menu'); await ready();
  await b.js(`(()=>{const t=[...document.querySelectorAll('#content [role=tab],#content [data-tab],#content .tab')].find(x=>/Tất cả/.test(x.innerText));if(t)t.click()})()`); await sleep(800);
  const pg = await b.js(`(()=>{const x=document.querySelector('#content [data-pg="2"]');if(!x)return 0;x.click();return 1})()`); await sleep(800);
  const act1 = await b.js(`(document.querySelector('#content .pages .active')||{}).innerText||''`);
  const first = await b.js(`(document.querySelector('#content tbody tr')||{}).innerText||''`);
  await b.js(`(()=>{const r=document.querySelector('#content tbody tr');(r.querySelector('a')||r).click()})()`); await ready();
  const h1 = await hash();
  await b.js(`document.querySelector('[data-mwback]').click()`); await ready();
  const act2 = await b.js(`(document.querySelector('#content .pages .active')||{}).innerText||''`);
  const first2 = await b.js(`(document.querySelector('#content tbody tr')||{}).innerText||''`);
  rec('A15', pg && act1 === '2' && act2 === '2' && first === first2, { act1, h1, act2, same: first === first2 });
  // A17: tuần đang chạy, giả lập editable + lockedDays=3 trên dữ liệu thật của GetWeek
  const hook = `(()=>{if(Store._q0)return;Store._q0=Store.query.bind(Store);Store.query=(p,a)=>Store._q0(p,a).then(r=>{const m=window.__mock&&window.__mock[p];if(m&&r.ok&&r.data)m(r.data,a);return r})})()`;
  await b.js(hook);
  await b.js(`window.__mock={'Menu/GetWeek':d=>{d.editable=true;d.lockedDays=3}}`);
  await b.go('menu-menu?week=2026-12-21'); await ready();
  const a17 = await b.has('Tuần đang chạy: hôm nay và các ngày đã qua đã khóa');
  await b.go('week-plan?week=2026-12-21&step=1'); await ready();
  const a17b = await b.has('Tuần đang chạy: hôm nay và các ngày đã qua đã khóa');
  rec('A17', a17, { menuMenu: a17, weekPlanStep1: a17b, note: 'giả lập editable=true, lockedDays=3 trên dữ liệu GetWeek thật' });
  await b.js(`window.__mock={}`);
  // A38: tuần 04/01/2027 có suất mà chưa có món
  await b.go('menu-menu?week=2027-01-04'); await ready();
  const a38 = await b.js(`[...document.querySelectorAll('#content .notice.bad')].map(x=>x.innerText).join(' | ').slice(0,200)`);
  await b.go('week-plan?week=2027-01-04&step=1'); await ready();
  const a38b = await b.js(`[...document.querySelectorAll('#content .notice.bad')].map(x=>x.innerText).join(' | ').slice(0,200)`);
  rec('A38', /Cần xem ngay/.test(a38) && /Cần xem ngay|chưa có món/.test(a38b), { menuMenu: a38, weekPlan: a38b });
  // B35/B36: ô khóa + tiêu đề ngày → Đơn hàng theo ngày
  for (const [k, addr] of [['alone', 'crm-order-week?week=2026-12-21'], ['wp', 'week-plan?week=2026-12-21&step=2']]) {
    await b.go(addr); await ready();
    const n = await b.js(`document.querySelectorAll('#content [data-owday]').length`);
    const ok1 = await b.js(`(()=>{const a=document.querySelector('#content [data-owday]');if(!a)return '';a.click();return 1})()`); await sleep(1500);
    const hd = await hash();
    await b.go(addr); await ready();
    const dh = await b.js(`(()=>{const a=document.querySelector('#content [data-owdh]');if(!a)return '';const k=a.dataset.owdh;a.click();return k})()`); await sleep(1500);
    const hh = await hash();
    rec('B35-' + k, ok1 && /crm-order\?date=\d{4}-\d{2}-\d{2}&loc=/.test(hd), { locked: n, to: hd });
    rec('B36-' + k, dh && hh.includes('crm-order?date=' + dh), { to: hh });
  }
  // B37: dòng "Im lặng → tự xác nhận"
  await b.go('crm-order-week?week=2027-01-04'); await ready();
  const b37 = await b.js(`(()=>{const t=document.querySelector('#content').innerText;const m=t.match(/Im lặng → tự xác nhận[^\\n]*/);return m?m[0]:''})()`);
  const b37v = await b.js(`[...new Set([...document.querySelectorAll('#content .m, #content .small')].map(x=>x.innerText.trim()).filter(s=>/Gửi |Khách mới|Có số gợi ý|Đã xác nhận|Chờ khách|Im lặng/.test(s)))].slice(0,8)`);
  rec('B37', !!b37 || b37v.length > 0, { autoLine: b37, variants: b37v });
  // B47: giả lập ô lateOpen (ngày đã qua 20:00 hôm trước) trên điểm CONFIRMED có gợi ý, ô NONE
  await b.js(hook);
  await b.js(`window.__mock={'Order/GetWeekOverview':d=>{const ps=(d.listCustomer||[]).flatMap(c=>c.listPoint||[]);for(const p of ps){const c=(p.listCell||[]).find(c=>c.status==='NONE');if(c){p.confirmState='CONFIRMED';c.lateOpen=true;c.forecast=c.forecast||12;window.__late=p.locationName;break;}}}}`);
  await b.go('crm-order-week?week=2026-12-28'); await ready();
  await b.go('crm-order-week?week=2027-01-04'); await ready();
  const lateBtn = await b.js(`[...document.querySelectorAll('#content button')].filter(x=>/Xác nhận thay khách/.test(x.innerText)).length`);
  let dlg = '';
  if (lateBtn) { await b.js(`[...document.querySelectorAll('#content button')].find(x=>/Xác nhận thay khách/.test(x.innerText)).click()`); await sleep(900); dlg = await b.js(`([...document.querySelectorAll('.modal.show .modal-content')].pop()||{}).innerText||''`); await b.closeModals(); }
  rec('B47', lateBtn > 0 && /chờ lãnh đạo duyệt/.test(dlg), { late: await b.js(`window.__late||''`), lateBtn, dialog: dlg.replace(/\s+/g, ' ').slice(0, 260) });
  await b.js(`window.__mock={}`);
  // B60: hộp Đổi menu cả khách (mở rồi Hủy, không áp dụng)
  await b.go('crm-order-week?week=2027-01-04'); await ready();
  const mk = await b.js(`document.querySelectorAll('#content [data-owmk]').length`);
  let b60 = {};
  if (mk) {
    await b.js(`document.querySelector('#content [data-owmk]').click()`); await sleep(2500);
    b60 = await b.js(`(()=>{const m=[...document.querySelectorAll('.modal.show .modal-content')].pop();if(!m)return {};const q=s=>m.querySelector(s);return {fill:!!q('#mkFill'),prev:!!q('#mkPrev'),prevDisabled:q('#mkPrev')&&q('#mkPrev').disabled,prevTitle:q('#mkPrev')&&q('#mkPrev').title,opts:q('#mkQk')?q('#mkQk').options.length:0}})()`);
    // Điền mọi ngày với menu đầu tiên rồi Hủy
    b60.filled = await b.js(`(()=>{const m=[...document.querySelectorAll('.modal.show .modal-content')].pop();const s=m.querySelector('#mkQk');if(!s||s.options.length<2)return 'không có menu khác';s.value=s.options[1].value;s.dispatchEvent(new Event('change',{bubbles:true}));m.querySelector('#mkFill').click();return [...m.querySelectorAll('select')].filter(x=>x.id!=='mkQk'&&x.value===s.value).length})()`);
    await b.closeModals();
  }
  rec('B60', mk > 0 && b60.fill && b60.prev, { buttons: mk, ...b60 });
  // F3 / F11
  await b.go('crm-forecast'); await ready(); const f3 = await hash();
  rec('F3', /crm-order-week/.test(f3), { to: f3 });
  await b.go('menu-menu'); await ready(); const f11a = await b.js(`document.querySelector('#content').innerText.length`);
  await b.go('crm-order-week?tab=nl'); await ready(); const f11b = await hash(); const f11t = await b.js(`document.querySelector('#content').innerText.slice(0,120)`);
  rec('F11', f11a > 50 && /crm-order-week/.test(f11b), { nl: f11b, text: f11t.replace(/\s+/g, ' ') });
  console.log('js', JSON.stringify(b.drain()));
} finally { await b.close(); }
// D15: Job tự động bằng tài khoản quản trị CNTT
const c = await launch({ fe: 'http://localhost:4280', width: W, height: 900 });
try {
  await c.login(process.env.ADM || 'uat.fin-it', process.env.UAT_PASSWORD);
  await c.go('adm-job'); await c.waitFor(`!/Đang tải/.test(document.querySelector('#content').innerText)`, 30000).catch(() => {}); await sleep(1500); await c.js(`(()=>{const s=document.querySelector('#content [data-size]');if(s){s.value='100';s.dispatchEvent(new Event('change',{bubbles:true}))}})()`); await sleep(800); await c.js(`(()=>{const s=document.querySelector('#content [data-pg]:not([disabled])');})()`);
  const t = await c.js(`document.querySelector('#content').innerText`);
  const want = ['Chốt lịch tuần sau', 'Nhắc thực đơn chung tuần sau', 'Mở quyền CEO duyệt thực đơn tuần sau', 'Nhắc khách chưa đăng ký suất tuần sau'];
  const seen = want.filter(w => t.includes(w));
  rec('D15', seen.length === want.length, { seen, denied: /không có quyền|Không đủ quyền/i.test(t), head: t.slice(0, 100).replace(/\s+/g, ' ') });
  console.log('js2', JSON.stringify(c.drain()));
} finally { await c.close(); }
import fs from 'fs'; fs.writeFileSync(process.env.OUT || 'kht-fix1-dt.json', JSON.stringify(out, null, 1));
