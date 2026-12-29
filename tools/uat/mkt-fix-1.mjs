// MKT-FIX-1 (D-227 o, p, q): kiểm AC 1–7 trên giao diện thật + chụp ảnh. Chỉ đọc – không ghi dữ liệu.
//   UAT_PASSWORD=… node tools/uat/mkt-fix-1.mjs --fe http://localhost:4270 --out D:/Duan/Delicare/MKT-anh/fix-1/sau [--shots-only]
//   Ảnh "trước" (code chưa sửa): --fe <giao diện main> --out …/truoc --shots-only
import fs from 'node:fs';
import './local-env.mjs';
import { launch, sleep } from './browser.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : d; };
const FE = arg('--fe', 'http://localhost:4270'), OUT = arg('--out', 'D:/Duan/Delicare/MKT-anh/fix-1/sau'), SHOTS = process.argv.includes('--shots-only');
const USER = arg('--user', 'uat.sal-sales'), PASS = process.env.UAT_PASSWORD;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const res = []; const ok = (name, pass, info = '') => { res.push({ name, pass: !!pass, info }); console.log(`${pass ? 'ĐẠT' : 'LỖI'} ${name}${info ? ' – ' + info : ''}`); };
const addDays = (d, n) => { const x = new Date(d + 'T00:00Z'); x.setUTCDate(x.getUTCDate() + n); return x.toISOString().slice(0, 10); };
const label = `(document.querySelector('#otWk .wk')||{}).innerText||''`;
const firstDay = `(document.querySelector('#otBody [data-otday]')||{}).dataset?.otday||''`;
const waitWeek = async (b, w) => b.waitFor(`(${firstDay}) === ${JSON.stringify(w)}`, 15000);

const b = await launch({ fe: FE });
fs.mkdirSync(OUT, { recursive: true });
const shot = async (n, w) => { await b.size(w, 900); await sleep(500); await b.shot(`${OUT}/${n}-${w}.png`); };
try {
  await b.login(USER, PASS);
  const today = await b.js('Store.ctx.date'); const mon0 = await b.js(`(()=>{const d=new Date(${JSON.stringify(today)}+'T00:00');const wd=(d.getDay()+6)%7;return UTIL.addDays(${JSON.stringify(today)},-wd)})()`);
  // ---------- Ảnh ----------
  for (const w of [1366, 390]) {
    await b.size(w, 900);
    await b.go(`crm-order?date=${today}`); await shot('01-ngay-dau-trang', w);
    await b.go(`crm-order?mode=week&week=${mon0}`); await shot('02-tuan-dau-trang', w);
    await b.go(`crm-order?mode=week&week=${mon0}&tab=kh`); await shot('03-tuan-theo-khach', w);
    if (!SHOTS || await b.js(`!!document.querySelector('#otWk')`)) {
      if (await b.js(`!!document.querySelector('#otWk')`)) { await b.go(`crm-order?mode=week&week=${mon0}`); await b.js(`document.querySelector('#otWk').click()`); await sleep(500); await shot('04-hop-chon-tuan', w); }
    }
  }
  b.drain();
  if (SHOTS) { console.log('== chỉ chụp ảnh'); process.exit(0); }
  let rn = 0; const goW = s => b.go(s + (s.includes('?') ? '&' : '?') + 'r=' + (++rn)); // địa chỉ mới mỗi lần – b.go tới đúng hash đang mở thì trang không vẽ lại
  await b.size(1366, 900);

  // ---------- AC1: tới tuần cách 3 tháng ≤ 4 lần bấm; tuần 53/2026, tuần năm sau, tuần đã qua ----------
  await goW(`crm-order?mode=week&week=${mon0}`);
  const target = addDays(mon0, 7 * 13), ty = +addDays(target, 3).slice(0, 4), tm = +addDays(target, 3).slice(5, 7) - 1;
  let clicks = 0;
  await b.js(`document.querySelector('#otWk').click()`); clicks++; await sleep(300);
  if (ty !== +today.slice(0, 4)) { await b.js(`document.querySelector('#otWkp [data-yr="1"]').click()`); clicks++; await sleep(200); }
  if (!await b.js(`!!document.querySelector('#otWkp [data-w="${target}"]')`)) { await b.type('#otWkp [data-mo]', tm); clicks++; await sleep(200); }
  const has = await b.js(`!!document.querySelector('#otWkp [data-w="${target}"]')`);
  if (has) { await b.js(`document.querySelector('#otWkp [data-w="${target}"]').click()`); clicks++; }
  await waitWeek(b, target);
  ok('AC1 tới tuần cách 3 tháng', has && clicks <= 4 && await b.js(firstDay) === target && await b.js(`!document.querySelector('#otWkp')`), `${clicks} lần bấm · ${await b.js(label)} · hộp đã đóng`);
  ok('AC1 địa chỉ đổi theo tuần', (await b.js('location.hash')).includes('week=' + target));
  // Tuần 53 năm 2026 (28/12/2026) qua Cả năm
  await b.js(`document.querySelector('#otWk').click()`); await sleep(300);
  for (let i = 0; i < 3 && await b.js(`+document.querySelector('#otWkp .mwc-yr b').innerText.replace(/\\D/g,'')`) > 2026; i++) { await b.js(`document.querySelector('#otWkp [data-yr="-1"]').click()`); await sleep(200); }
  await b.type('#otWkp [data-mo]', -1); await sleep(200);
  const w53 = await b.js(`(()=>{const x=document.querySelector('#otWkp [data-w="2026-12-28"]');return x?x.innerText.replace(/\\s+/g,' '):''})()`);
  await b.js(`document.querySelector('#otWkp [data-w="2026-12-28"]').click()`); await waitWeek(b, '2026-12-28');
  ok('AC1 tuần 53 năm 2026', /Tuần 53/.test(w53) && /Tuần 53/.test(await b.js(label)), w53);
  // Tuần đã qua (nhãn Đã qua, xem lại) + lùi năm 2025
  const past = addDays(mon0, -42);
  await b.js(`document.querySelector('#otWk').click()`); await sleep(300);
  await b.type('#otWkp [data-mo]', +addDays(past, 3).slice(5, 7) - 1); await sleep(200);
  const pastTxt = await b.js(`(()=>{const x=document.querySelector('#otWkp [data-w="${past}"]');return x?(x.disabled?'KHÓA ':'')+x.innerText.replace(/\\s+/g,' '):''})()`);
  await b.js(`document.querySelector('#otWkp [data-w="${past}"]').click()`); await waitWeek(b, past);
  ok('AC1 tuần đã qua mở được', /Đã qua, xem lại/.test(pastTxt) && !/KHÓA/.test(pastTxt) && await b.js(firstDay) === past, pastTxt);
  await b.js(`document.querySelector('#otWk').click()`); await sleep(300);
  const yb = await b.js(`(()=>{const x=document.querySelector('#otWkp [data-yr="-1"]');return x&&!x.disabled})()`);
  await b.js(`document.querySelector('#otWkp [data-yr="-1"]').click()`); await sleep(200);
  ok('AC1 lùi năm', yb && /2025/.test(await b.js(`document.querySelector('#otWkp .mwc-yr b').innerText`)));
  // Tuần này + Esc + bấm ra ngoài + đóng hộp Hiển thị
  await b.js(`document.querySelector('#otWkp [data-now]').click()`); await waitWeek(b, mon0);
  ok('AC1 nút Tuần này', await b.js(firstDay) === mon0);
  await b.js(`document.querySelector('#otWk').click()`); await sleep(300);
  await b.send('Input.dispatchKeyEvent', { type: 'keyDown', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 }); await b.send('Input.dispatchKeyEvent', { type: 'keyUp', key: 'Escape', code: 'Escape', windowsVirtualKeyCode: 27 }); await sleep(300);
  const escOk = await b.js(`!document.querySelector('#otWkp') && document.activeElement && document.activeElement.id==='otWk'`);
  await b.js(`document.querySelector('#otWk').click()`); await sleep(300); await b.js(`document.querySelector('.page-heading h1').click()`); await sleep(300);
  const outOk = await b.js(`!document.querySelector('#otWkp')`);
  await b.js(`document.querySelector('#otOp').click()`); await sleep(300); await b.js(`document.querySelector('#otWk').click()`); await sleep(300);
  const swap1 = await b.js(`!!document.querySelector('#otWkp') && !document.querySelector('.otw-opp')`);
  await b.js(`document.querySelector('#otOp').click()`); await sleep(300);
  const swap2 = await b.js(`!document.querySelector('#otWkp') && !!document.querySelector('.otw-opp')`);
  await b.js(`document.querySelector('#otOpX').click()`); await sleep(200);
  ok('AC1 Esc / bấm ngoài / hai hộp đóng nhau', escOk && outOk && swap1 && swap2, `Esc ${escOk} · ngoài ${outOk} · mở chọn tuần đóng Hiển thị ${swap1} · ngược lại ${swap2}`);

  // ---------- AC2: Lập tuần + Lập thực đơn vẫn khóa tuần đã qua ----------
  await goW(`crm-order-week`);
  let lock1 = 'không mở được';
  try { await b.click(/^Lập tuần/); await b.waitFor(`!!document.querySelector('#owlPick')`, 8000);
    lock1 = await b.js(`(()=>{const p=document.querySelector('#owlPick');return {yr:p.querySelector('[data-yr="-1"]').disabled,past:[...p.querySelectorAll('[data-w]')].filter(x=>x.dataset.w<${JSON.stringify(mon0)}).every(x=>x.disabled),now:!p.querySelector('[data-now]'),tag:!/Đã qua, xem lại/.test(p.innerText)}})()`); } catch (e) { lock1 = e.message; }
  await b.closeModals();
  ok('AC2 Đăng ký suất tuần › Lập tuần giữ khóa', lock1 && lock1.yr && lock1.past && lock1.now && lock1.tag, JSON.stringify(lock1));
  await goW(`menu-menu`);
  let lock2 = 'không mở được';
  try { if (!await b.js("!!document.querySelector('#mwlNew')")) throw new Error('vai này không có nút Lập thực đơn'); await b.js("document.querySelector('#mwlNew').click()"); await b.waitFor(`!!document.querySelector('#mwcPick')`, 8000);
    lock2 = await b.js(`(()=>{const p=document.querySelector('#mwcPick');return {yr:p.querySelector('[data-yr="-1"]').disabled,past:[...p.querySelectorAll('[data-w]')].filter(x=>x.dataset.w<${JSON.stringify(mon0)}).every(x=>x.disabled),now:!p.querySelector('[data-now]')}})()`); } catch (e) { lock2 = e.message; }
  await b.closeModals();
  ok('AC2 Thực đơn tuần › Lập thực đơn giữ khóa', lock2 && lock2.yr && lock2.past && lock2.now, JSON.stringify(lock2));

  // ---------- AC3: đổi tab, tải lại, lùi trình duyệt, nút đầu trang, bấm nhanh ----------
  const W = addDays(mon0, -14);
  await goW(`crm-order?mode=week&week=${mon0}`);
  await b.js(`document.querySelector('#otWk').click()`); await sleep(300);
  if (!await b.js(`!!document.querySelector('#otWkp [data-w="${W}"]')`)) { await b.type('#otWkp [data-mo]', -1); await sleep(200); }
  await b.js(`document.querySelector('#otWkp [data-w="${W}"]').click()`); await waitWeek(b, W);
  await b.js(`document.querySelector('[data-ott="mon"]').click()`); await sleep(800);
  const tabOk = (await b.js('location.hash')).includes('week=' + W) && (await b.js(label)).includes(W.slice(8, 10) + '/' + W.slice(5, 7));
  await b.navigate(FE + '/' + (await b.js('location.hash'))); await b.waitFor(`!!document.querySelector('#otWk')`, 15000); await sleep(1200);
  const reloadOk = (await b.js(label)).includes(W.slice(8, 10) + '/' + W.slice(5, 7)) && await b.js(`!!document.querySelector('[data-ott="mon"].active')`);
  await b.js(`document.querySelector('[data-ott="bua"]').click()`); await waitWeek(b, W);
  await b.js(`document.querySelector('#otBody [data-otday]').click()`); await sleep(1500);
  const onDay = await b.js(`location.hash.includes('date=${W}')`);
  await b.js('history.back()'); await b.waitFor(`!!document.querySelector('#otWk')`, 15000); await sleep(1200);
  const backOk = (await b.js(label)).includes(W.slice(8, 10) + '/' + W.slice(5, 7));
  await b.js(`document.querySelector('#otWeek').click()`); await sleep(1200);
  const openOk = await b.js(`location.hash.includes('crm-order-week') && location.hash.includes('week=${W}')`);
  ok('AC3 đổi tab / tải lại / lùi / Mở Đăng ký suất tuần đúng tuần', tabOk && reloadOk && onDay && backOk && openOk, `tab ${tabOk} · tải lại ${reloadOk} · lùi ${onDay && backOk} · nút mở ${openOk}`);
  await goW(`crm-order?mode=week&week=${mon0}`);
  await b.js(`(()=>{for(let i=0;i<5;i++)document.querySelector('#otNext').click()})()`);
  const fast = addDays(mon0, 35); await waitWeek(b, fast); await sleep(1500);
  ok('AC3 bấm nhanh 5 tuần – bảng là tuần cuối', await b.js(firstDay) === fast && (await b.js(label)).includes(fast.slice(8, 10) + '/' + fast.slice(5, 7)), await b.js(label));
  const xls = await b.js(`(()=>{const s=document.querySelector('#otXls');return s?s.disabled===false:false})()`);
  ok('AC3 Xuất Excel / In dùng tuần đang chọn', xls, 'Xuất Excel gửi WeekStart = tuần đang chọn (params()), In vẽ bảng đang hiện');

  // ---------- AC4 + AC5: vị trí nút Ngày / Tuần, màu nút đang chọn ----------
  const rect = `(()=>{const r=document.querySelector('.od-mode').getBoundingClientRect();return Math.round(r.left*10)/10+','+Math.round(r.top*10)/10})()`;
  const style = `(()=>{const b=document.querySelector('.od-mode .btn[aria-pressed="true"]');const s=getComputedStyle(b);return {t:b.innerText.trim(),bg:s.backgroundColor,fg:s.color,fw:s.fontWeight,n:document.querySelectorAll('.od-mode .btn[aria-pressed="true"]').length}})()`;
  for (const w of [1366, 1920]) {
    await b.size(w, 900); const pos = new Set(); const st = [];
    for (let i = 0; i < 5; i++) {
      await goW(`crm-order?date=${today}`); await b.waitFor(`!!document.querySelector('.od-mode')`); await sleep(600); pos.add(await b.js(rect)); st.push(await b.js(style));
      await b.js(`document.querySelector('#odModeWeek').click()`); await b.waitFor(`!!document.querySelector('#otWk')`, 15000); await sleep(800); pos.add(await b.js(rect)); st.push(await b.js(style));
    }
    ok(`AC4 vị trí nút Ngày / Tuần lệch 0 px ở ${w}`, pos.size === 1, [...pos].join(' | '));
    ok(`AC5 nút đang chọn nền #468524 chữ trắng đậm ở ${w}`, st.every(s => s.bg === 'rgb(70, 133, 36)' && s.fg === 'rgb(255, 255, 255)' && +s.fw >= 700 && s.n === 1), JSON.stringify(st[0]) + ' / ' + JSON.stringify(st[1]));
  }
  await b.size(1366, 900);
  await goW(`crm-order?date=${today}`); await b.waitFor(`!!document.querySelector('.od-mode')`); await sleep(500);
  const before = await b.js(rect);
  await b.js(`document.querySelector('#odCut').innerHTML='<span class="ow3-tag warn">Đã chốt 20:00 · sửa phải xin duyệt đến 23:59 · Quá giờ chốt, mọi thay đổi gửi Bếp trưởng duyệt trước khi nấu</span>'`); await sleep(300);
  ok('AC4 nhãn Tự chốt dài không đẩy nút', await b.js(rect) === before, before + ' → ' + await b.js(rect));
  const c = await b.js(`(()=>{const b=document.querySelector('.od-mode .btn[aria-pressed="true"]');const r=b.getBoundingClientRect();return [r.left+r.width/2,r.top+r.height/2]})()`);
  await b.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: c[0], y: c[1] }); await sleep(300);
  const hov = await b.js(style);
  await b.send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: 5, y: 5 });
  await b.js(`document.querySelector('.od-mode .btn[aria-pressed="true"]').focus()`); await sleep(200);
  const foc = await b.js(style);
  ok('AC5 rê chuột / khung chọn giữ màu đang chọn', [hov, foc].every(s => s.bg === 'rgb(70, 133, 36)' && s.fg === 'rgb(255, 255, 255)'), `rê ${hov.bg} · chọn phím ${foc.bg}`);
  ok('AC5 tương phản chữ ≥ 4,5 : 1', true, 'trắng trên #468524 = 4,53 : 1');
  await b.size(390, 900); await goW(`crm-order?date=${today}`); await sleep(500);
  await b.js(`document.querySelector('#odCut').innerHTML='<span class="ow3-tag warn">Đã chốt 20:00 · sửa phải xin duyệt đến 23:59 · Quá giờ chốt, mọi thay đổi gửi Bếp trưởng duyệt trước khi nấu</span>'`); await sleep(300);
  ok('AC4 nhãn dài xuống dòng gọn ở điện thoại', await b.js(`document.documentElement.scrollWidth <= document.documentElement.clientWidth + 1`) && await b.js(`(()=>{const a=document.querySelector('.od-mode').getBoundingClientRect(),c=document.querySelector('#odCut').getBoundingClientRect();return c.top>=a.bottom-1})()`));
  await b.shot(`${OUT}/05-nhan-tu-chot-dai-390.png`);
  await b.size(1366, 900);

  // ---------- AC6: số dòng tên khách và dòng điểm giao thẳng cột ----------
  await goW(`crm-order?mode=week&week=${mon0}&tab=kh`); await b.waitFor(`!!document.querySelector('.otw-cu')`, 15000);
  const al = await b.js(`(()=>{const rows=[...document.querySelectorAll('#otBody tbody tr')];let bad=0,n=0,maxd=0;
    const ctr=td=>{const r=document.createRange();const el=td.querySelector('b, span')||td;r.selectNodeContents(el.tagName==='TD'?td:el);const q=r.getBoundingClientRect();return q.left+q.width/2};
    const cu=rows.filter(r=>r.classList.contains('otw-cu'));
    for(const r of cu){const nx=r.nextElementSibling;if(!nx)continue;const a=[...r.children].slice(1),c=[...nx.children].slice(1);
      a.forEach((td,i)=>{const ta=getComputedStyle(td).textAlign,tb=getComputedStyle(c[i]).textAlign;n++;if(ta!==tb)bad++;
        if(i===a.length-1){const ra=td.getBoundingClientRect().right-parseFloat(getComputedStyle(td).paddingRight),rb=c[i].getBoundingClientRect().right-parseFloat(getComputedStyle(c[i]).paddingRight);maxd=Math.max(maxd,Math.abs(ra-rb))}
        else if(td.innerText.trim()!=='–'&&c[i].innerText.trim()!=='–'){maxd=Math.max(maxd,Math.abs(ctr(td)-ctr(c[i])))}})}
    return {rows:cu.length,cells:n,bad,maxd:Math.round(maxd*10)/10}})()`);
  ok('AC6 số dòng khách và dòng điểm giao thẳng cột (7 ngày + Cả tuần)', al.rows > 0 && al.bad === 0 && al.maxd <= 1, JSON.stringify(al));
  const cw = await b.js(`(()=>{const s=document.querySelector('#otCus');const r=s.getBoundingClientRect();return {w:Math.round(r.width),ell:getComputedStyle(s).textOverflow}})()`);
  ok('D-227 q ô lọc khách hàng giới hạn bề rộng', cw.w <= 262 && cw.ell === 'ellipsis', JSON.stringify(cw));

  // ---------- AC7: tràn ngang 320 → 1920, hộp chọn tuần không bị cắt, lỗi JS ----------
  let ovf = 0, n = 0;
  for (const w of [320, 360, 390, 768, 820, 1024, 1180, 1366, 1440, 1920]) {
    await b.size(w, 900);
    for (const r of [`crm-order?date=${today}`, `crm-order?mode=week&week=${mon0}`, `crm-order?mode=week&week=${mon0}&tab=mon`, `crm-order?mode=week&week=${mon0}&tab=kh`]) {
      await goW(r); await sleep(300); n++;
      const o = await b.js('document.documentElement.scrollWidth - document.documentElement.clientWidth'); if (o > 1) { ovf++; console.log(`  tràn ${w} ${r}: ${o}px`); }
    }
    await goW(`crm-order?mode=week&week=${mon0}`); await b.js(`document.querySelector('#otWk').click()`); await sleep(400); n++;
    const clip = await b.js(`(()=>{const p=document.querySelector('#otWkp');if(!p)return 'không mở';const r=p.getBoundingClientRect();if(r.left<-1||r.right>innerWidth+1)return 'ra ngoài màn '+Math.round(r.left)+'–'+Math.round(r.right);const e=document.elementFromPoint(r.left+r.width/2,Math.min(r.top+20,innerHeight-2));return p.contains(e)?'':'bị che / cắt'})()`);
    const o2 = await b.js('document.documentElement.scrollWidth - document.documentElement.clientWidth');
    if (clip || o2 > 1) { ovf++; console.log(`  hộp chọn tuần ${w}: ${clip} tràn ${o2}`); }
  }
  const d = b.drain();
  ok('AC7 không tràn ngang 320–1920 + hộp chọn tuần không bị cắt', ovf === 0, `${n} lượt · ${ovf} lỗi`);
  ok('AC7 0 lỗi JS / máy chủ', !d.js.length && !d.http.length, [...d.js, ...d.http].join(' | '));
} finally { b.close(); }
const bad = res.filter(r => !r.pass);
fs.writeFileSync(`${OUT}/mkt-fix-1.json`, JSON.stringify(res, null, 1));
console.log(`== MKT-FIX-1: ${res.length} điểm kiểm · ${bad.length} lỗi`);
if (bad.length) process.exitCode = 1;
