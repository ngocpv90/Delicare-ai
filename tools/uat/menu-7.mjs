// MENU-7 (D-212): đăng nhập 19 tài khoản uat.* trên giao diện thật → đọc menu trái (nhóm, mục, 👁 chỉ xem), so với mockup
// docs/frontend-handoff/assets/menu-12-nhom (JSON xuất từ mockup: --expect <file>), chụp ảnh 1366 + 390, thử link cũ / ⌂ / Xin nghỉ.
//   UAT_PASSWORD=… node tools/uat/menu-7.mjs --expect <menu12.json> [--shots <dir>] [--only CEO,SEC]
// Không in / không ghi mật khẩu.
import fs from 'node:fs';
import path from 'node:path';
import { launch, sleep } from './browser.mjs';
import { ROLES } from './roles.mjs';

const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const PASS = process.env.UAT_PASSWORD || process.env.UAT_PASS;
if (!PASS) { console.error('Thiếu UAT_PASSWORD'); process.exit(2); }
const EXP = JSON.parse(fs.readFileSync(arg('--expect'), 'utf8')).R;
const SHOTS = arg('--shots'); if (SHOTS) fs.mkdirSync(SHOTS, { recursive: true });
const ONLY = (arg('--only') || '').split(',').filter(Boolean);
const OUT = [];
const b = await launch();
const readMenu = () => b.js(`[...document.querySelectorAll('#navGroups > li.dc-group')].map(li => [li.dataset.g, [...li.querySelectorAll('a[data-nav]')].map(a => a.dataset.nav + (a.querySelector('.nav-eye') ? '👁' : ''))])`);
const norm = arr => arr.map(([g, it]) => g + ': ' + it.join(' '));
for (const r of ROLES) {
  if (ONLY.length && !ONLY.includes(r.group)) continue;
  const rec = { role: r.group, ok: true, notes: [] };
  try {
    await b.size(1366, 900);
    await b.login(r.user, PASS);
    const menu = await readMenu();
    // Mockup split(): vai lãnh đạo (có Bảng điều hành, trừ IT) có ≥ 2 nhóm toàn mục chỉ xem → các nhóm đó xuống cuối, dưới nhãn "Tra cứu".
    const raw = EXP[r.group] || [];
    const vo = g => g[0] !== 'Phê duyệt' && g[1].every(x => x.endsWith('👁'));
    const lead = raw.some(g => g[1].some(x => x.startsWith('dash-exec'))) && r.group !== 'FIN-IT';
    const look = raw.filter(vo); const exp = lead && look.length >= 2 ? raw.filter(g => !vo(g)).concat(look) : raw;
    rec.lookup = await b.js("!!document.querySelector('#navGroups .dc-nav-label')");
    if (r.group !== 'FIN-IT' && rec.lookup !== (lead && look.length >= 2)) { rec.ok = false; rec.notes.push('nhãn "Tra cứu": thật ' + rec.lookup + ' / mockup ' + (lead && look.length >= 2)); }
    // IT: mockup ghi "Làm" mọi mục, ma trận (D-212 không đổi) cho IT chỉ xem nghiệp vụ → so không tính 👁, ghi chú riêng.
    const it = r.group === 'FIN-IT', noEye = x => x.map(([g, i]) => [g, i.map(y => y.replace('👁', ''))]);
    if (it) rec.notes.push('IT: 👁 hiện ở ' + menu.reduce((s, [, i]) => s + i.filter(y => y.endsWith('👁')).length, 0) + ' mục (theo quyền thật – mockup ghi Làm)');
    const a = norm(it ? noEye(menu) : menu), e = norm(it ? noEye(exp) : exp);
    rec.count = menu.reduce((s, [, it]) => s + it.length, 0); rec.expect = exp.reduce((s, [, it]) => s + it.length, 0);
    const miss = e.filter(x => !a.includes(x)), extra = a.filter(x => !e.includes(x));
    if (miss.length || extra.length) { rec.ok = false; rec.notes.push('KHÁC mockup', ...miss.map(x => '  mockup: ' + x), ...extra.map(x => '  thật  : ' + x)); }
    if (it && rec.lookup) rec.notes.push('IT: nhóm chỉ xem xuống "Tra cứu" (theo quyền thật, không theo tên vai)');
    if (!it && a.join('|') !== e.join('|') && !miss.length && !extra.length) { rec.ok = false; rec.notes.push('thứ tự nhóm khác mockup', '  mockup: ' + exp.map(g => g[0]).join(' | '), '  thật  : ' + menu.map(g => g[0]).join(' | ')); }
    // ⌂ trên đường dẫn → Trang chủ
    await b.go(menu[menu.length - 1]?.[1]?.[0]?.replace('👁', '') || 'home');
    const home = await b.js(`!!document.querySelector('.content .breadcrumb .bc-home, .bc-home')`);
    if (!home) { rec.ok = false; rec.notes.push('không thấy ⌂ trên đường dẫn'); }
    // link cũ: nhóm bên trái mở đúng (mục được tô)
    for (const old of ['crm-order', 'scm-po', 'acc-amis-code', 'wf-task']) {
      const has = await b.js(`!!APP.FN[${JSON.stringify(old)}] && Store.perm(${JSON.stringify(old === 'acc-amis-code' ? 'acc-period' : old)}).access !== false`);
      if (!has && old !== 'wf-task') continue;
      await b.go(old);
      const st = await b.js(`({ hash: location.hash, text: (document.querySelector('#content')||{}).innerText?.slice(0,80) || '', on: [...document.querySelectorAll('#navGroups a.mm-active, #navGroups li.mm-active > a, #navGroups a.active')].map(a=>a.dataset.nav||a.innerText.trim()).slice(0,3) })`);
      rec.notes.push(`link #/${old} → ${st.hash} · tô: ${st.on.join(',') || '–'}`);
      if (/Không có quyền|không tìm thấy màn/i.test(st.text)) { rec.ok = false; rec.notes.push('  ! ' + st.text); }
    }
    // Xin nghỉ / đổi ca từ Trang chủ (tự lập cho mình)
    await b.go('home');
    const lv = await b.js(`!!document.querySelector('[data-lv]')`);
    rec.leaveBtn = lv;
    if (lv) {
      await b.js(`document.querySelector('[data-lv]').click()`); await sleep(1200);
      rec.leaveDlg = await b.js(`!!document.querySelector('.modal.show, .dc-modal') && /nghỉ/i.test((document.querySelector('.modal.show, .dc-modal')||{}).innerText||'')`);
      rec.leaveOther = await b.js(`!!(document.querySelector('.modal.show, .dc-modal')||document).querySelector('[name=employeeId], [data-f=employeeId]')`);
      await b.js(`document.querySelectorAll('.modal.show [data-bs-dismiss], .modal.show .btn-close, .dc-modal [data-close]').forEach(x=>x.click())`); await sleep(400);
    }
    if (SHOTS) {
      await b.go('home');
      await b.js(`(()=>{ const li=[...document.querySelectorAll('#navGroups > li.dc-group:not(.dc-single)')][1]; if (li) li.firstElementChild.click(); })()`); await sleep(500);
      fs.writeFileSync(path.join(SHOTS, `${r.group}-1366.png`), Buffer.from((await b.send('Page.captureScreenshot', { format: 'png' })).result.data, 'base64'));
      await b.size(390, 844); await sleep(600);
      await b.js(`(document.querySelector('.nav-control, .hamburger, [data-menu-toggle]')||{click(){}}).click()`); await sleep(700);
      fs.writeFileSync(path.join(SHOTS, `${r.group}-390.png`), Buffer.from((await b.send('Page.captureScreenshot', { format: 'png' })).result.data, 'base64'));
    }
    if (b.errors.length) { rec.ok = false; rec.notes.push('lỗi JS: ' + b.errors.slice(0, 3).join(' | ')); }
    if (b.http.length) { rec.ok = false; rec.notes.push('lỗi máy chủ: ' + b.http.slice(0, 3).join(' | ')); }
  } catch (e) { rec.ok = false; rec.notes.push('LỖI: ' + e.message); }
  OUT.push(rec);
  console.log(`${rec.ok ? '✓' : '✗'} ${r.group.padEnd(13)} ${rec.count ?? '?'}/${rec.expect ?? '?'} mục · Xin nghỉ: ${rec.leaveBtn ? (rec.leaveDlg ? 'mở được' : 'KHÔNG mở') + (rec.leaveOther ? ' (có ô chọn NV khác!)' : '') : 'không có nút'}`);
  rec.notes.forEach(n => console.log('    ' + n));
}
b.chrome.kill();
const bad = OUT.filter(x => !x.ok).length;
console.log(`\nMENU-7: ${OUT.length - bad}/${OUT.length} vai khớp`);
process.exit(bad ? 1 : 0);
