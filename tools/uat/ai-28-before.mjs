// AI-28.0: chụp giao diện trợ lý TRƯỚC khi sửa (1366 + 390). UAT_PASSWORD=… node tools/uat/ai-28-before.mjs [--out <thư mục>]
import { launch, sleep } from './browser.mjs';
import fs from 'fs';
const arg = k => { const i = process.argv.indexOf(k); return i > 0 ? process.argv[i + 1] : null; };
const OUT = arg('--out') || 'docs/uat-e2e/2026-12-22/AI-28/truoc'; fs.mkdirSync(OUT, { recursive: true });
const PASS = process.env.UAT_PASSWORD;
const b = await launch();
const shot = async (name) => {
  for (const wd of [1366, 390]) { await b.size(wd, wd < 600 ? 844 : 900); await sleep(700); await b.shot(`${OUT}/${name}-${wd}.png`); }
  await b.size(1366, 900);
};
const errs = [];
for (const [user, pass] of [['uat.sal-head', PASS], ['admin', process.env.DC_PASS || 'admin']]) {
  try { await b.login(user, pass); } catch (e) { console.log('bỏ qua', user, e.message); continue; }
  const u = user.replace(/\W+/g, '-');
  await b.go('ai-agents?tab=chat'); await sleep(1500); await shot(`${u}-ai-agents-chat`);
  await b.go('home'); await sleep(1200);
  await b.js(`(document.querySelector('#asFab')||{click(){}}).click()`); await sleep(1500); await shot(`${u}-khung-noi`);
  if (user === 'admin') { await b.go('ai-agents'); await sleep(1500); await shot(`${u}-ai-agents-tong-quan`); }
  const d = b.drain(); if (d.js.length || d.http.length) errs.push(user + ': ' + JSON.stringify(d));
}
console.log('Ảnh:', fs.readdirSync(OUT).length, '· lỗi:', errs.length ? errs.join(' | ') : 0);
await b.close?.(); process.exit(0);
