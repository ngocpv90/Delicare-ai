// NET-FIX-1 (D-219 k): ô chỉ số tách rời ở các màn nhóm B · K · C (APP.NET_KIND) – chụp trước | sau và đo trên CÙNG một trang đã tải.
//   node tools/ui-check/kpi-tiles.mjs --out <thư mục ảnh> [--old-css <net.css cũ>] [--user admin] [--screen a,b] [--fe http://localhost:4200] [--sweep]
// --old-css: thay tạm net.css bằng tệp cũ ngay trên trang → ảnh "trước" cùng dữ liệu với "sau", ghép thành <màn>-<cỡ>-cmp.png.
// --sweep: đo 24 bề rộng 320 → 1920 và ép số âm dài "-244,76 tr ₫" + chữ phụ dài vào mọi ô (không chụp ảnh).
// Lỗi (mã thoát 1): ô dính nhau (< 6 px), chữ trong ô bị cắt, chữ đậm giữa ghi chú rơi xuống dòng riêng, trang tràn ngang, ô lẻ để trống trên điện thoại, lỗi JS, màn không tải được.
// Mật khẩu: DC_PASS (admin) hoặc UAT_PASSWORD (tools/uat/uat.local.env). Không in mật khẩu.
import '../uat/local-env.mjs';
import fs from 'node:fs';
import path from 'node:path';
import { launch, sleep } from '../uat/browser.mjs';

const argv = process.argv.slice(2);
const arg = (k, d = '') => { const i = argv.indexOf(k); return i >= 0 && argv[i + 1] && !argv[i + 1].startsWith('--') ? argv[i + 1] : d; };
const OUT = arg('--out'), USER = arg('--user', 'admin'), SWEEP = argv.includes('--sweep');
const OLD = arg('--old-css') ? fs.readFileSync(arg('--old-css'), 'utf8') : '';
const PASS = USER === 'admin' ? process.env.DC_PASS : process.env.UAT_PASSWORD;
if (!PASS) { console.error('Thiếu DC_PASS / UAT_PASSWORD'); process.exit(2); }
if (OUT) fs.mkdirSync(OUT, { recursive: true });
const SHOT = [[1920, 1080], [1366, 768], [820, 1180], [390, 844]];
const WIDE = [320, 360, 375, 390, 412, 480, 560, 640, 767, 768, 820, 900, 1024, 1180, 1199, 1200, 1280, 1366, 1440, 1599, 1600, 1680, 1760, 1920].map(w => [w, w < 768 ? 844 : 900]);

const b = await launch({ fe: arg('--fe', 'http://localhost:4200'), width: 1366, height: 768 });
const MEASURE = `(()=>{
  const c=document.getElementById('content'), vis=e=>{const r=e.getBoundingClientRect();return r.width>0&&r.height>0};
  const o={kind:c.dataset.net||'',w:innerWidth,over:document.documentElement.scrollWidth-innerWidth,kpis:[],glued:[],cut:[],hole:[]};
  for(const k of c.querySelectorAll('.kpis')){ if(!vis(k)||k.closest('.d360-top'))continue;
    const cs=[...k.querySelectorAll(':scope>.card.kpi')].filter(vis), rs=cs.map(e=>e.getBoundingClientRect());
    const rows=[...new Set(rs.map(r=>Math.round(r.top)))].map(t=>rs.filter(r=>Math.round(r.top)===t).length);
    o.kpis.push(cs.length+' ô: '+rows.join('+')+(cs.some(e=>{const i=e.querySelector('.kpi-icon');return i&&vis(i)})?' · có biểu tượng':' · không biểu tượng')+' · cao '+Math.round(Math.max(...rs.map(r=>r.height))));
    for(let i=0;i<rs.length;i++)for(let j=i+1;j<rs.length;j++){const a=rs[i],z=rs[j];
      const gx=Math.max(a.left,z.left)-Math.min(a.right,z.right), gy=Math.max(a.top,z.top)-Math.min(a.bottom,z.bottom);
      if(Math.max(gx,gy)<6)o.glued.push((i+1)+'~'+(j+1)); }
    if(innerWidth<768&&rs.length>1){const kr=k.getBoundingClientRect(),l=rs[rs.length-1];if(kr.right-l.right>6)o.hole.push(cs.length+' ô');}
    for(const e of cs){const box=e.getBoundingClientRect();
      for(const t of e.querySelectorAll('.kpi-label,.kpi-value,.kpi-sub,.hm-kf')){ if(!vis(t))continue;
        const g=document.createRange();g.selectNodeContents(t);let bad=false;
        for(const r of g.getClientRects()){ if(!r.width)continue; let p=t;
          if(r.left<box.left-1||r.right>box.right+1||r.top<box.top-1||r.bottom>box.bottom+1)bad=true;
          while(p&&p!==e.parentElement){const s=getComputedStyle(p),q=p.getBoundingClientRect();if(s.overflowX!=='visible'&&(r.right>q.right+1.5||r.left<q.left-1.5))bad=true;if(s.overflowY!=='visible'&&r.top+r.height/2>q.bottom)bad=true;p=p.parentElement;} }
        if(bad)o.cut.push(t.className+': '+t.textContent.trim().slice(0,50)); }}}
  o.rows=[...c.querySelectorAll('table tbody tr')].filter(r=>{const q=r.getBoundingClientRect();return q.height>0&&q.top>=0&&q.bottom<=innerHeight}).length;
  o.note=[...c.querySelectorAll('.notice b')].filter(e=>vis(e)&&getComputedStyle(e).display==='block'&&e.previousSibling&&e.previousSibling.textContent.trim()).map(e=>e.textContent.trim().slice(0,30));
  return o})()`;
const css = old => b.js(`(()=>{const L=[...document.querySelectorAll('link[rel=stylesheet]')].find(l=>/\\/net\\.css/.test(l.href));if(!L)return false;let s=document.getElementById('kt-old');
  if(${old}){if(!s){s=document.createElement('style');s.id='kt-old';s.textContent=${JSON.stringify(OLD)};L.after(s);}L.disabled=true;}else{if(s)s.remove();L.disabled=false;}return true})()`);
const shot = async f => { const r = await b.send('Page.captureScreenshot', { format: 'png' }); fs.writeFileSync(path.join(OUT, f), Buffer.from(r.result.data, 'base64')); return r.result.data; };
const nameOf = r => r.replace(/[^a-z0-9-]+/gi, '-').replace(/-+$/, '');

await b.login(USER, PASS);
const all = await b.js(`Object.keys(APP.NET_KIND).filter(k=>APP.NET_KIND[k]!=='A')`);
const EXTRA = ['dash-exec?tab=kpi', 'dash-exec?tab=cost', ...(arg('--routes') ? arg('--routes').split(',') : [])];
const list = arg('--screen') ? arg('--screen').split(',') : [...all, ...EXTRA];
const report = [], fails = [];
const doView = async (key, sizes) => {
  for (const [w, h] of sizes) {
    await b.size(w, h); await b.js('window.scrollTo(0,0)'); await b.js('window.UI&&UI.kpiScan&&UI.kpiScan()'); await sleep(250);
    const m = await b.js(MEASURE), row = { key, w, ...m };
    if (OUT && !SWEEP) {
      const f = `${nameOf(key)}-${w}`;
      if (OLD) {
        await css(true); await sleep(350); row.before = await b.js(MEASURE); await shot(f + '-truoc.png');
        await css(false); await sleep(350); await shot(f + '-sau.png');
      } else await shot(f + '.png');
    }
    report.push(row);
    const e = [m.glued.length && `ô dính ${m.glued.join(' ')}`, m.cut.length && `chữ bị cắt: ${m.cut.slice(0, 3).join(' | ')}`, m.note.length && `ghi chú ngắt dòng ở «${m.note[0]}»`, m.over > 0 && `tràn ngang ${m.over}px`, m.hole.length && `ô lẻ để trống (${m.hole})`].filter(Boolean);
    if (e.length) fails.push(`${key} @${w}: ${e.join(' · ')}`);
    if (!SWEEP) console.log(`${key} @${w} [${m.kind}] ${m.kpis.join(' ; ') || 'không có ô chỉ số'} · ${m.rows} dòng${row.before ? ` (trước ${row.before.rows})` : ''}${e.length ? '  ✗ ' + e.join(' · ') : ''}`);
  }
};
/** Chờ số liệu về: hết chữ «Đang tải», nội dung đứng yên 1,2 s; màn chưa thấy ô chỉ số thì chờ thêm tối đa 6 s. */
const ready = async () => {
  let last = '', same = 0; const t0 = Date.now();
  while (Date.now() - t0 < 45000) {
    const g = await b.js(`(()=>{const c=document.getElementById('content'),t=c.innerText;return JSON.stringify([/Đang t(ải|ính)|đang tải/.test(t),t.length,c.querySelectorAll('.kpis>.card.kpi').length])})()`);
    same = g === last ? same + 1 : 0; last = g; const [busy, , n] = JSON.parse(g);
    if (!busy && same >= 4 && (n || Date.now() - t0 > 6000)) return;
    await sleep(300);
  }
  fails.push('chờ quá 45 giây chưa tải xong: ' + await b.js('location.hash'));
};
const stress = () => b.js(`document.querySelectorAll('#content .kpis>.card.kpi').forEach(e=>{const v=e.querySelector('.kpi-value');if(v)v.innerHTML='-244,76 <span class="u">tr ₫</span>';const s=e.querySelector('.kpi-sub');if(s)s.textContent='2.000 / 2.000 phần · chưa tạo mẻ 1.250 · 3 lô tạm giữ'})`);
for (const s of list) {
  // Trang chủ và khung điện thoại chọn bố cục lúc vẽ màn (mốc 820 px) → tải lại màn cho từng nhóm bề rộng, không chỉ thu cửa sổ
  for (const part of [x => x[0] > 820, x => x[0] <= 820]) {
    const sizes = (SWEEP ? WIDE : SHOT).filter(part); b.errors.length = 0;
    await b.size(...sizes[0]);
    if (part([1366])) await b.go(s); else { await b.js(`APP.refresh()`); await sleep(500); }
    await ready();
    if (SWEEP) await stress();
    await doView(s, sizes);
    if (b.errors.length) fails.push(`${s}: lỗi JS ${b.errors[0]}`);
  }
  const landed = await b.js(`location.hash.replace('#/quan-tri/','').replace('#/','')`);
  if (landed.split('?')[0] !== s.split('?')[0]) console.log(`  (${s} → ${landed})`);
}
if (OUT) fs.writeFileSync(path.join(OUT, SWEEP ? `do-sweep-${USER}.json` : `do-${USER}.json`), JSON.stringify(report, null, 1));
console.log(`\n${list.length} màn / tab · ${report.length} lượt đo · ${fails.length} lỗi`); fails.forEach(x => console.log('✗ ' + x));
b.chrome.kill(); process.exit(fails.length ? 1 : 0);
