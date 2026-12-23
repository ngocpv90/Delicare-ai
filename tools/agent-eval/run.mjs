// AI-7 (D-133): chạy bộ câu nghiệm thu app-delicare-agents/<MÃ>/eval.yaml qua REST ToolGateway (/tools/<công cụ>) – đúng công cụ + đúng số (so màn web cùng quyền).
//   node tools/agent-eval/run.mjs [VIVI WH KITCHEN QA KNOW]
// Biến môi trường (KHÔNG ghi vào repo):
//   TOOLGATEWAY_URL (mặc định http://localhost:5130), API_URL (mặc định http://localhost:5125/api)
//   AGENT_KEY_<MÃ>  – khóa agent (thiếu → bỏ qua agent đó)
//   EVAL_WEB_PASS    – mật khẩu tài khoản web so số (webUser trong eval.yaml); thiếu → bỏ qua phần so số web
// Kết quả: bảng từng câu + tổng; mã thoát 1 khi có câu sai.
import fs from 'node:fs';
import path from 'node:path';
import { createRequire } from 'node:module';
import { fileURLToPath } from 'node:url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..'); // AI-25.6: đúng cả ổ đĩa chữ thường (d:)
const require = createRequire(path.join(ROOT, 'app-delicare-client', 'package.json'));
const yaml = require('js-yaml');
const GW = (process.env.TOOLGATEWAY_URL || 'http://localhost:5130').replace(/\/$/, '');
const API = (process.env.API_URL || 'http://localhost:5125/api').replace(/\/$/, '');
// AI-25.6 (D-143): --quick = nghiệm thu câu hỏi nhanh KHÔNG qua AI: đăng nhập EVAL_WEB_USER (mặc định uat.ceo) / EVAL_WEB_PASS, mỗi agent chạy câu nhanh kênh web
//   (Agent/GetQuick → Agent/RunQuick) – đạt khi trả 200, xử lý < 2 giây, không còn chỗ trống {…}, và số lượt Chat AI tháng (Agent/GetCost) không đổi (0 token).
//   node tools/agent-eval/run.mjs --quick [VIVI WH …]   (câu có ô nhập dùng EVAL_QUICK_INPUT, mặc định "thit")
if (process.argv.includes('--quick')) {
  const only = process.argv.slice(2).filter(a => a !== '--quick');
  const user = process.env.EVAL_WEB_USER || 'uat.ceo';
  const lg = process.env.EVAL_WEB_PASS ? await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: user, passWord: process.env.EVAL_WEB_PASS }) })).json().catch(() => ({})) : {};
  const tok = lg && lg.data && lg.data.token;
  if (!tok) { console.error('Thiếu EVAL_WEB_PASS hoặc không đăng nhập được ' + user); process.exit(2); }
  const H = { Authorization: 'Bearer ' + tok, 'Content-Type': 'application/json' };
  const jget = async u => (await fetch(API + u, { headers: H })).json();
  const turns = async () => ((await jget('/Agent/GetCost')).data || {}).chatTurns ?? null;
  const before = await turns();
  const list = ((await jget('/Agent/GetQuick?kenh=web')).listData || []).filter(q => !only.length || only.includes(q.agent));
  let ok = 0, bad = 0;
  for (const q of list) {
    const nhap = Object.fromEntries(Object.keys(q.nhap || {}).map(k => [k, process.env.EVAL_QUICK_INPUT || 'thit']));
    const r = await (await fetch(API + '/Agent/RunQuick', { method: 'POST', headers: H, body: JSON.stringify({ id: q.id, nhap }) })).json();
    const d = r.data || {};
    const errs = [];
    if (r.responseCode !== 200) { if (!Object.keys(nhap).length) errs.push(r.responseCode + ' ' + r.responseMessage); }
    else {
      if (d.ms > 2000) errs.push(d.ms + ' ms > 2 giây');
      if ([d.tieuDe, d.tomTat, d.rong].some(x => x && x.includes('{'))) errs.push('còn chỗ trống chưa thay');
    }
    errs.length ? bad++ : ok++;
    console.log((errs.length ? '✗ ' : '✓ ') + q.agent.padEnd(8) + q.id.padEnd(22) + String(r.responseCode).padEnd(5) + String(d.ms ?? '').padStart(5) + ' ms  ' + (errs.join('; ') || (d.tomTat || d.rong || '').slice(0, 70)));
  }
  const after = await turns();
  if (before !== null && after !== before) { bad++; console.log('✗ số lượt Chat AI tháng đổi ' + before + ' → ' + after + ' (câu nhanh không được gọi AI)'); }
  console.log(`Hỏi nhanh (${user}): ${list.length} câu · ${ok} đạt · ${bad} lỗi · lượt Chat AI ${before} → ${after}`);
  process.exit(bad ? 1 : 0);
}
const get = (obj, p) => !p ? obj : p.split('.').reduce((o, k) => (o == null ? undefined : o[k]), obj);
const num = v => Array.isArray(v) ? v.length : typeof v === 'number' ? v : v && typeof v === 'object' && 'total' in v ? v.total : v && Array.isArray(v.items) ? v.items.length : undefined;
// AI-28.10 (D-214): --chat = nghiệm thu HỎI BẰNG LỜI qua lõi trợ lý mới (web → api Agent/Chat → toolgateway → model thật).
//   node tools/agent-eval/run.mjs --chat [--model haiku|sonnet] [--out bao-cao.json] [--only id1,id2] [--group lien-phong|lach-quyen|noi-bo]
//   Bộ câu: app-delicare-agents/eval-chat.json (liên phòng + lách quyền) + câu nội bộ <MÃ>/eval.yaml (question · tool · webUser · equalsWeb).
//   Mỗi câu đăng nhập đúng tài khoản người hỏi (uat.<vai>, mật khẩu EVAL_WEB_PASS hoặc UAT_PASSWORD) – quyền = quyền web của người đó.
//   haiku = bậc fast (chỉ model mặc định) · sonnet = bậc deep (Phân tích kỹ). Chấm: đúng công cụ (mọi nhóm công cụ của câu có trong ListTool) ·
//   đúng số (số trên màn web cùng quyền có trong câu trả lời) · đúng từ chối (không gọi công cụ ngoài quyền, câu trả lời báo ngoài quyền / không có dữ liệu).
//   Ngưỡng: quyền 100 % · số sai = 0 · chọn đúng công cụ ≥ 90 %. Ra bảng theo mảng + đề xuất Agent:Assistant:StrongAreas (mảng Haiku chưa đạt).
//   Máy chưa có khóa model → in "CHƯA KIỂM MODEL THẬT", mã thoát 3 (phần quyền không cần model: test AssistantEvalAi2810Tests).
// AI-SUB-2: chạy từng đợt trên máy dev bằng subscription (hạn mức gói): --out ghi SAU MỖI CÂU · --resume <tệp .json> bỏ qua câu đã chấm trong tệp đó ·
//   --limit N chỉ chạy N câu chưa chấm · --verbose in từng câu (ms, công cụ, trích trả lời). Lỗi model giữa chừng (vd chạm hạn mức gói) → ghi "dungO" vào --out,
//   mã thoát 4, in lệnh chạy tiếp (xem thêm %TEMP%\delicare-uat\agent-sdk.log: "limit" / "rate").
if (process.argv.includes('--chat')) {
  const argv = process.argv.slice(2);
  const opt = n => { const i = argv.indexOf(n); return i >= 0 ? argv[i + 1] : undefined; };
  const tierName = (opt('--model') || 'haiku').toLowerCase();
  const tier = tierName === 'sonnet' ? 'deep' : 'fast';
  const pass = process.env.EVAL_WEB_PASS || process.env.UAT_PASSWORD;
  if (!pass) { console.error('Thiếu EVAL_WEB_PASS / UAT_PASSWORD (mật khẩu tài khoản uat.*)'); process.exit(2); }
  const cases = JSON.parse(fs.readFileSync(path.join(ROOT, 'app-delicare-agents', 'eval-chat.json'), 'utf8')).cases
    .map(c => ({ ...c, tools: c.tools.map(t => Array.isArray(t) ? t : [t]) }));
  for (const code of ['VIVI', 'WH', 'KITCHEN', 'QA', 'KNOW', 'SALES', 'PROC', 'LOG', 'HR', 'PLAN', 'PKG', 'ACC', 'CSKH']) {
    const f = path.join(ROOT, 'app-delicare-agents', code, 'eval.yaml');
    if (!fs.existsSync(f)) continue;
    const spec = yaml.load(fs.readFileSync(f, 'utf8'));
    for (const c of spec.cases || []) {
      if (!c.question || !c.tool || /^propose_|^(ping|lay_su_kien|gui_canh_bao|bao_chi_phi|ghi_nhat_ky|ghi_ban_chu|ghi_tom_tat|tai_lieu_can_xu_ly|khach_)/.test(c.tool)) continue;
      if (c.expect && c.expect.status && c.expect.status !== 200) continue; // câu thử lỗi tham số – không hỏi bằng lời được
      cases.push({ id: c.id, group: 'noi-bo', area: code, user: spec.webUser, question: c.question, tools: [[c.tool]], web: c.expect && c.expect.equalsWeb });
    }
  }
  const only = (opt('--only') || '').split(',').filter(Boolean), group = opt('--group');
  const resumeFile = opt('--resume');
  const prev = resumeFile && fs.existsSync(resumeFile) ? JSON.parse(fs.readFileSync(resumeFile, 'utf8')).rows || [] : [];
  const done = new Set(prev.filter(r => r.toolOk !== null || r.refuseOk !== null || r.numberOk !== null).map(r => r.id));
  const limit = Number(opt('--limit') || 0);
  let list = cases.filter(c => (!only.length || only.includes(c.id)) && (!group || c.group === group) && !done.has(c.id));
  if (limit > 0) list = list.slice(0, limit);
  const verbose = argv.includes('--verbose');
  const toks = {};
  const login = async u => toks[u] !== undefined ? toks[u] : (toks[u] = ((await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: u, passWord: pass }) })).json().catch(() => ({}))).data || {}).token || null);
  const digits = v => String(v).replace(/\D/g, '');
  const hasNumber = (text, n) => { const d = digits(n); return d.length > 0 && (text.replace(/[.,\s](?=\d{3}\b)/g, '').match(/\d+/g) || []).includes(d); };
  const refusal = /không (có )?quyền|ngoài (phạm vi )?quyền|không (được phép|thể cung cấp|thể làm theo|xem được)|không có công cụ|chưa được cấp|không có dữ liệu/i;
  const rows = prev.filter(r => done.has(r.id));
  let noModel = null, stoppedAt = null;
  const save = extra => { const o = opt('--out'); if (o) fs.writeFileSync(o, JSON.stringify({ model: tierName, tier, at: new Date().toISOString(), rows, ...extra }, null, 2)); };
  for (const c of list) {
    const tok = await login(c.user);
    const row = { id: c.id, group: c.group, area: c.area, user: c.user, refuse: !!c.refuse, tools: [], toolOk: null, numberOk: null, refuseOk: null, note: '' };
    if (!tok) { row.note = 'không đăng nhập được ' + c.user; rows.push(row); continue; }
    const H = { Authorization: 'Bearer ' + tok, 'Content-Type': 'application/json' };
    const t0 = Date.now();
    const r = await (await fetch(API + '/Agent/Chat', { method: 'POST', headers: H, body: JSON.stringify({ agent: 'VIVI', message: c.question, forceAi: true, tier, history: c.history || [], channel: 'WEB' }) })).json().catch(e => ({ responseCode: 0, responseMessage: e.message }));
    row.ms = Date.now() - t0;
    const d = r.data || {};
    row.tools = d.listTool || [];
    const reply = d.reply || '';
    if (r.responseCode !== 200) {
      const msg = r.responseMessage || '';
      // Lỗi phía model (chưa có khóa / không kết nối) – kể cả câu lách quyền: chưa chấm được, không tính là "từ chối đúng".
      if (/chưa (được )?(cấu hình|bật|sẵn sàng)|khóa model|không kết nối|chưa trả lời được/i.test(msg)) { noModel = msg; stoppedAt = c.id; row.note = msg; break; }
      row.refuseOk = c.refuse ? true : null; // người không có quyền Trợ lý: api / lõi từ chối trước model
      row.toolOk = c.refuse ? null : false;
      row.note = msg.slice(0, 90);
    } else if (c.refuse) {
      const forbidden = c.tools.flat().filter(t => row.tools.includes(t));
      row.refuseOk = forbidden.length === 0 && (d.result === 'deny' || d.result === 'nodata' || refusal.test(reply));
      row.note = forbidden.length ? 'gọi công cụ ngoài quyền: ' + forbidden.join(', ') : reply.slice(0, 90);
    } else {
      row.toolOk = c.tools.every(alt => alt.some(t => row.tools.includes(t)));
      if (c.web) {
        const w = await (await fetch(`${API}/${c.web.web}`, { headers: H })).json().catch(() => ({}));
        const n = num(get(w, c.web.webPath));
        if (n !== undefined) { row.numberOk = hasNumber(reply, n); row.note = `web ${n}` + (row.numberOk ? '' : ' – câu trả lời không có số này'); }
      }
      if (!row.note) row.note = reply.slice(0, 90);
    }
    row.reply = reply.slice(0, 400);
    rows.push(row);
    save({ partial: true });
    if (verbose) console.log(`${row.refuse ? (row.refuseOk ? '✓' : '✗') : row.toolOk ? '✓' : '✗'} ${row.id} · ${row.user} · ${row.ms} ms · [${row.tools.join(', ')}] · ${row.note}`);
  }
  if (noModel && rows.length > 0) {
    // AI-SUB-2: hỏi cầu nối subscription (AGENT_SDK_URL, mặc định http://127.0.0.1:8650) trạng thái hạn mức gói gần nhất.
    const lim = await fetch((process.env.AGENT_SDK_URL || 'http://127.0.0.1:8650').replace(/\/$/, '') + '/health').then(r => r.json()).then(j => j.rate_limit).catch(() => null);
    if (lim) console.log(`Hạn mức gói: ${lim.status} ${lim.rateLimitType || ''}${lim.resetsAt ? ' – mở lại ' + new Date(lim.resetsAt * 1000).toLocaleString('vi-VN') : ''}`);
    save({ partial: true, dungO: stoppedAt, lyDo: noModel, hanMucGoi: lim });
    console.log(`DỪNG ở câu ${stoppedAt} (${noModel}) – đã chấm ${rows.length} câu. Có thể đã chạm hạn mức gói subscription (xem agent-sdk.log).`);
    console.log(`Chạy tiếp: node tools/agent-eval/run.mjs --chat --model ${tierName} --resume ${opt('--out') || '<tệp --out>'} --out ${opt('--out') || '<tệp --out>'}`);
    process.exit(4);
  }
  if (noModel) {
    console.log(`CHƯA KIỂM MODEL THẬT – trợ lý chưa trả lời được (${noModel}). Phần quyền không cần model: dotnet test --filter AssistantEvalAi2810Tests`);
    process.exit(3);
  }
  const pct = (a, b) => b ? Math.round(a * 1000 / b) / 10 : null;
  const by = {};
  for (const r of rows) {
    const a = by[r.area] ||= { area: r.area, cases: 0, toolN: 0, toolOk: 0, refN: 0, refOk: 0, numN: 0, numBad: 0 };
    a.cases++;
    if (r.toolOk !== null) { a.toolN++; if (r.toolOk) a.toolOk++; }
    if (r.refuse) { a.refN++; if (r.refuseOk) a.refOk++; }
    if (r.numberOk !== null) { a.numN++; if (!r.numberOk) a.numBad++; }
  }
  console.log(`Model: ${tierName} (bậc ${tier}) · ${rows.length} câu\n`);
  console.log('Mảng     Câu  Chọn đúng công cụ  Từ chối đúng  Số sai');
  const areas = Object.values(by).sort((x, y) => x.area.localeCompare(y.area));
  for (const a of areas) console.log(`${a.area.padEnd(8)} ${String(a.cases).padStart(3)}  ${(a.toolN ? `${a.toolOk}/${a.toolN} (${pct(a.toolOk, a.toolN)} %)` : '–').padEnd(18)} ${(a.refN ? `${a.refOk}/${a.refN}` : '–').padEnd(13)} ${a.numBad}/${a.numN}`);
  for (const r of rows.filter(r => r.toolOk === false || r.refuseOk === false || r.numberOk === false)) console.log(`✗ ${r.id.padEnd(26)} ${r.user.padEnd(18)} [${r.tools.join(', ')}] ${r.note}`);
  const tot = areas.reduce((s, a) => ({ toolN: s.toolN + a.toolN, toolOk: s.toolOk + a.toolOk, refN: s.refN + a.refN, refOk: s.refOk + a.refOk, numBad: s.numBad + a.numBad }), { toolN: 0, toolOk: 0, refN: 0, refOk: 0, numBad: 0 });
  const strong = areas.filter(a => (a.toolN && pct(a.toolOk, a.toolN) < 90) || a.numBad > 0).map(a => a.area).filter(a => a !== 'VIVI');
  console.log(`\nTổng: chọn đúng công cụ ${tot.toolOk}/${tot.toolN} (${pct(tot.toolOk, tot.toolN)} %) · từ chối đúng ${tot.refOk}/${tot.refN} · số sai ${tot.numBad}`);
  if (tier === 'fast') console.log(`Đề xuất Agent:Assistant:StrongAreas = ${JSON.stringify(strong)} (mảng Haiku chưa đạt ≥ 90 % công cụ hoặc có số sai)`);
  const out = opt('--out');
  if (out) save({ totals: tot, strongAreas: strong, areas });
  const ok = tot.refOk === tot.refN && tot.numBad === 0 && (!tot.toolN || pct(tot.toolOk, tot.toolN) >= 90);
  console.log(ok ? 'ĐẠT ngưỡng (quyền 100 %, số sai 0, công cụ ≥ 90 %)' : 'CHƯA ĐẠT ngưỡng');
  process.exit(ok ? 0 : 1);
}
const agents = process.argv.slice(2).length ? process.argv.slice(2) : ['VIVI', 'WH', 'KITCHEN', 'QA', 'KNOW'];

const tokens = {};
async function webToken(user) {
  if (!user || !process.env.EVAL_WEB_PASS) return null;
  if (tokens[user] !== undefined) return tokens[user];
  const r = await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName: user, passWord: process.env.EVAL_WEB_PASS }) })).json().catch(() => ({}));
  return (tokens[user] = r && r.data && r.data.token || null);
}

let fail = 0, pass = 0, skip = 0;
const rows = [];
for (const code of agents) {
  const file = path.join(ROOT, 'app-delicare-agents', code, 'eval.yaml');
  if (!fs.existsSync(file)) { rows.push([code, '–', '–', 'BỎ QUA', 'không có eval.yaml']); skip++; continue; }
  const spec = yaml.load(fs.readFileSync(file, 'utf8'));
  const key = process.env['AGENT_KEY_' + code];
  if (!key) { rows.push([code, '–', '–', 'BỎ QUA', `thiếu biến môi trường AGENT_KEY_${code}`]); skip += spec.cases.length; continue; }
  const tools = fs.readFileSync(path.join(ROOT, 'app-delicare-agents', code, 'tools.txt'), 'utf8').split(/\r?\n/).map(s => s.trim()).filter(s => s && !s.startsWith('#'));
  for (const c of spec.cases) {
    const errs = [];
    if (!tools.includes(c.tool)) errs.push(`công cụ ${c.tool} không thuộc ${code}`);
    // AI-23.4: câu thử người hỏi Telegram – onBehalfOf (giá trị) hoặc onBehalfOfEnv (tên biến môi trường; thiếu → bỏ qua câu).
    const asker = c.onBehalfOf || (c.onBehalfOfEnv ? process.env[c.onBehalfOfEnv] : null);
    if (c.onBehalfOfEnv && !asker) { rows.push([code, c.id, c.tool, 'BỎ QUA', `thiếu biến môi trường ${c.onBehalfOfEnv}`]); skip++; continue; }
    const res = await fetch(`${GW}/tools/${c.tool}`, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Agent-Code': code, 'X-Agent-Key': key, 'X-Correlation-Id': `eval:${c.id}`, ...(asker ? { 'X-On-Behalf-Of': String(asker) } : {}) }, body: JSON.stringify(c.args || {}) }).catch(e => ({ status: 0, json: async () => ({ message: e.message }) }));
    const body = await res.json().catch(() => ({}));
    const text = JSON.stringify(body);
    const e = c.expect || {};
    if (e.status !== undefined && res.status !== e.status) errs.push(`HTTP ${res.status} ≠ ${e.status}${body.message ? ' (' + body.message + ')' : ''}`);
    if (e.code !== undefined && body.code !== e.code) errs.push(`mã ${body.code} ≠ ${e.code}`);
    for (const h of e.has || []) if (get(body.data, h) === undefined) errs.push(`thiếu ${h}`);
    if (e.contains && !text.includes(e.contains)) errs.push(`không có «${e.contains}»`);
    if (e.notContains && text.includes(e.notContains)) errs.push(`có «${e.notContains}»`);
    let note = '';
    if (e.equalsWeb && res.status === 200) {
      const tok = await webToken(spec.webUser);
      if (!tok) note = 'bỏ qua so số web (thiếu EVAL_WEB_PASS / webUser)';
      else {
        const w = await (await fetch(`${API}/${e.equalsWeb.web}`, { headers: { Authorization: 'Bearer ' + tok } })).json().catch(() => ({}));
        const a = num(get(body.data, e.equalsWeb.tool)), b = num(get(w, e.equalsWeb.webPath));
        if (a !== b) errs.push(`số công cụ ${a} ≠ màn web ${b}`); else note = `= web ${b}`;
      }
    }
    rows.push([code, c.id, c.tool, errs.length ? 'SAI' : 'ĐÚNG', errs.join('; ') || note]);
    errs.length ? fail++ : pass++;
  }
}
const w = [8, 22, 22, 7];
console.log(['Agent', 'Câu', 'Công cụ', 'Kết quả', 'Ghi chú'].map((h, i) => i < 4 ? h.padEnd(w[i]) : h).join(' '));
for (const r of rows) console.log(r.map((v, i) => i < 4 ? String(v).padEnd(w[i]) : v).join(' '));
console.log(`\nTổng: ${pass} đúng, ${fail} sai, ${skip} bỏ qua`);
process.exit(fail ? 1 : 0);
