// RELEASE 2026-12-23 (gộp product → main): kiểm giao diện thật sau gộp – tài xế, bếp, CEO ở 390 + 1366.
//   UAT_PASSWORD=… node tools/uat/release-2026-12-23.mjs [--out <thư mục ảnh>] [--fe http://localhost:4200] [--checkin]
// Mỗi vai: Trang chủ (1366 = HOME-2, 390 = HOME-M1 / PWA), màn chính của vai; không lỗi JS / 500, không tràn ngang.
// Tài xế: Chuyến của tôi (GV-1) – 1 ô ảnh biên bản bắt buộc, có hộp vị trí tự gửi (DRV-TRACK-1) khi có chuyến đang chạy.
// Thông báo: mở hộp thông báo, bấm 1 tin → chuyển đúng màn của tin (hoặc Trang chủ khi không có quyền màn đó).
// --checkin: thử chấm công có ảnh (camera / vị trí giả trong trình duyệt) – GHI 1 lượt chấm công lên DB dev cho tài khoản uat.
import fs from 'node:fs';
import path from 'node:path';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const OUT = arg('--out', null), FE = arg('--fe', 'http://localhost:4200'), CHECKIN = process.argv.includes('--checkin');
const PASS = process.env.UAT_PASSWORD; if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const USERS = [['uat.ops-drv', 'Tài xế', ['log-trip']], ['uat.ops-kit', 'NV bếp', ['prod-batch']], ['uat.ops-kit-head', 'Bếp trưởng', ['prod-plan']], ['uat.ceo', 'CEO', ['ops-dash']]];

let fail = 0; const ok = (c, m) => { if (!c) fail++; console.log(`${c ? 'ĐẠT' : 'LỖI'}  ${m}`); };
const shot = async (b, name) => { if (OUT) { fs.mkdirSync(OUT, { recursive: true }); await b.shot(path.join(OUT, name)); } };
const errs = b => { const d = b.drain(); return d.js.length || d.http.length ? ' · LỖI: ' + [...d.js, ...d.http].join(' | ') : ''; };

const b = await launch({ fe: FE });
try {
  for (const [user, role, screens] of USERS) {
    await b.login(user, PASS);
    for (const [w, h, tag] of [[1366, 900, '1366'], [390, 844, '390']]) {
      await b.size(w, h);
      await b.go('home?r=' + Date.now()); await b.waitFor(`!/Đang tải/.test(document.querySelector('#content').innerText)`, 15000); await sleep(1500);
      const H = await b.js(`(()=>{const c=document.querySelector('#content');return {desk:c.querySelectorAll('.hm-blk').length,mob:c.querySelectorAll('.hm-today,.hm-quick,.hm-gl,.hm-gi,[data-hm-near]').length,
        nav:(()=>{const t=document.getElementById('dcTabbar');return !!t&&getComputedStyle(t).display!=='none'})(),over:document.documentElement.scrollWidth>window.innerWidth+1,txt:c.innerText.slice(0,80).replace(/\\s+/g,' ')}})()`);
      const e = errs(b);
      const form = tag === '1366' ? H.desk > 0 : H.desk === 0 && H.mob > 0;
      ok(form && !H.over && !e && (tag === '1366' ? !H.nav : H.nav), `${tag} ${role} · Trang chủ ${tag === '1366' ? 'máy tính (HOME-2)' : 'điện thoại (HOME-M1)'}: khối HOME-2 ${H.desk} · khối điện thoại ${H.mob}${tag === '390' ? ' · thanh dưới ' + H.nav : ''}${H.over ? ' · TRÀN NGANG' : ''}${e}`);
      await shot(b, `${user}-home-${tag}.png`);
      for (const s of screens) {
        await b.go(s + '?r=' + Date.now()); await b.waitFor(`!/Đang tải/.test(document.querySelector('#content').innerText)`, 15000); await sleep(1500);
        const S = await b.js(`(()=>{const c=document.querySelector('#content');return {len:c.innerText.trim().length,over:document.documentElement.scrollWidth>window.innerWidth+1,
          trip:c.querySelectorAll('.gv-trip, [data-gv-trip], .trip-card').length,trk:c.querySelectorAll('[data-trk]').length,denied:/không có quyền/i.test(c.innerText)}})()`);
        const e2 = errs(b);
        ok(S.len > 30 && !S.over && !e2 && !S.denied, `${tag} ${role} · ${s}: ${S.len} ký tự${s === 'log-trip' ? ' · hộp vị trí tự gửi ' + S.trk : ''}${S.over ? ' · TRÀN NGANG' : ''}${S.denied ? ' · KHÔNG CÓ QUYỀN' : ''}${e2}`);
        await shot(b, `${user}-${s}-${tag}.png`);
        if (s === 'log-trip' && tag === '390') {
          // Mở hộp giao hàng (nếu có điểm đang chờ giao) – đếm ô ảnh.
          const g = await b.js(`(()=>{const x=document.querySelector('#content [data-gvgive], #content [data-give], #content button[data-handover]');if(!x)return null;x.click();return true})()`);
          if (g) { await sleep(1200); const P = await b.js(`(()=>{const m=document.querySelector('.modal.show');return m?{cam:m.querySelectorAll('.gv-cam').length,file:m.querySelectorAll('input[type=file]').length}:null})()`);
            ok(P && P.cam === 1, `390 Tài xế · hộp giao hàng: ${P ? P.cam + ' ô chụp ảnh biên bản, ' + P.file + ' ô tệp' : 'không mở được'} (chỉ chụp 1 lần)${errs(b)}`); await shot(b, `${user}-giao-hang-390.png`); await b.closeModals(); }
          else console.log('—     390 Tài xế: không có điểm chờ giao trong chuyến hôm nay – bỏ qua hộp giao hàng');
        }
      }
    }
    // Thông báo → mở đúng màn.
    await b.size(1366, 900); await b.go('home?r=' + Date.now()); await sleep(1500);
    const opened = await b.js(`(()=>{const x=document.getElementById('notificationBtn');if(!x)return false;x.click();return true})()`); await sleep(1500);
    const N = await b.js(`(()=>{const it=[...document.querySelectorAll('[data-nb]')];return {n:it.length}})()`);
    if (!opened) ok(false, `${role}: không thấy nút thông báo`);
    else if (!N.n) console.log(`—     ${role}: hộp thông báo mở được, chưa có tin${errs(b)}`);
    else {
      const before = await b.js('location.hash');
      await b.js(`document.querySelector('[data-nb]').click()`); await sleep(1800);
      const after = await b.js(`({h:location.hash,len:document.querySelector('#content').innerText.trim().length})`); const e3 = errs(b);
      ok(after.len > 30 && !e3, `${role}: thông báo (${N.n} tin) – bấm tin đầu: ${before} → ${after.h}${e3}`);
    }
    await b.closeModals();
  }
  if (CHECKIN) {
    // Chấm công có ảnh: vị trí + camera giả; lấy toạ độ điểm chấm công gần nhất của máy chủ.
    await b.login('uat.ops-drv', PASS); await b.size(390, 844); await b.go('home?r=' + Date.now()); await sleep(1500);
    await b.js(`(()=>{const c=document.createElement('canvas');c.width=640;c.height=480;const g=c.getContext('2d');let i=0;setInterval(()=>{g.fillStyle='hsl('+(i++*7%360)+',60%,55%)';g.fillRect(0,0,640,480)},60);
      navigator.mediaDevices.getUserMedia=async()=>c.captureStream(10);
      window.__pos={coords:{latitude:10.8231,longitude:106.6297,accuracy:8}};navigator.geolocation.getCurrentPosition=(res)=>res(window.__pos);navigator.geolocation.watchPosition=(res)=>{res(window.__pos);return 1};window.__ckt=[];const A=Store.act;Store.act=(p,o)=>A(p,o).then(r=>{if(String(p).indexOf("AttendanceEvent/Check")===0)window.__ckt.push((r&&r.ok?'ghi được':'máy chủ từ chối')+': '+((r&&(r.message||(r.raw&&r.raw.responseMessage)))||''));return r});})()`);
    const near = null; // GetNearest không trả tọa độ điểm – dùng tọa độ điểm [DEMO] trên DB dev (10.8231, 106.6297)
    const loc = near && (near.nearest || near.location || near);
    if (loc && loc.latitude) await b.js(`window.__pos={coords:{latitude:${Number(loc.latitude)},longitude:${Number(loc.longitude)},accuracy:8}}`);
    await b.js(`APP.attendancePage()`); await sleep(2500);
    const A = await b.js(`(()=>{const m=document.querySelector('.modal.show');const bt=m&&m.querySelector('[data-ckp]');return {txt:m?m.innerText.replace(/\\s+/g,' ').slice(0,160):'',btn:bt?bt.innerText.trim():null,dis:bt?bt.disabled:null}})()`);
    await shot(b, 'cham-cong-390.png');
    if (!A.btn) console.log(`—     Chấm công: không có nút chấm (${A.txt})`);
    else {
      await b.js(`document.querySelector('.modal.show [data-ckp]').click()`); await sleep(2500);
      const C = await b.js(`(()=>{const m=[...document.querySelectorAll('.modal.show')].pop();return m?{t:(m.querySelector('.modal-title,h3,h2')||{}).innerText||'',cam:!!m.querySelector('video'),ok:!!m.querySelector('#camOk')}:null})()`);
      ok(C && C.cam, `Chấm công "${A.btn}": mở camera chụp ảnh (${C ? C.t : 'không mở'})`);
      await shot(b, 'cham-cong-camera-390.png');
      if (C && C.ok) { await b.waitFor(`!document.querySelector('#camOk').disabled`, 8000); await b.js(`document.querySelector('#camOk').click()`); await sleep(4000);
        const R = await b.js(`new Promise(r=>setTimeout(()=>r((window.__ckt||[]).join(' | ')),10))`);
        const e4 = errs(b); ok(!e4 && !!R, `Chấm công có ảnh: đã gửi ảnh lên máy chủ – ${R || '(không thấy)'}${e4}`); await shot(b, 'cham-cong-xong-390.png'); }
    }
  }
} finally { await b.close(); }
console.log(fail ? `\n${fail} mục LỖI` : '\nTất cả ĐẠT'); process.exit(fail ? 1 : 0);
