// UAT-ROLE-1 (D-146): hàm dùng chung cho tools/uat/* – mọi thay đổi qua API (không chèn SQL), chạy lại = 0 thay đổi.
// Biến môi trường:
//   UAT_API       – mặc định http://localhost:5125 (gốc server, không có /api)
//   DC_USER / DC_PASS – tài khoản quản trị (mặc định DC_USER=admin)
//   UAT_PASSWORD  – mật khẩu chung các tài khoản uat.* (đọc lúc chạy, KHÔNG in ra); trống → lấy từ tools/uat/uat.local.env (D-147 b, không commit)
// Tham số: --yes = chạy thật (mặc định chỉ thử – in việc sẽ làm). Tự chặn khi /health báo môi trường Production.
import './local-env.mjs';
export const ROOT = (process.env.UAT_API || 'http://localhost:5125').replace(/\/+$/, '').replace(/\/api$/, '');
export const API = ROOT + '/api';
export const APPLY = process.argv.includes('--yes');

export function need(name) {
  if (!process.env[name]) { console.error(`Thiếu biến môi trường ${name}`); process.exit(2); }
  return process.env[name];
}

/** Chặn Production: đọc /health (không cần đăng nhập). Không đọc được môi trường → cũng dừng (không đoán). */
export async function guard() {
  let env = null;
  try { env = (await (await fetch(ROOT + '/health')).json()).environment; } catch { /* không lên */ }
  if (!env) { console.error(`Không đọc được môi trường từ ${ROOT}/health – dừng.`); process.exit(2); }
  if (/^prod/i.test(env)) { console.error(`Môi trường ${env}: script UAT KHÔNG chạy trên Production – dừng.`); process.exit(3); }
  console.log(`== ${ROOT} · môi trường ${env} · ${APPLY ? 'CHẠY THẬT (--yes)' : 'CHỈ THỬ (thêm --yes để chạy thật)'}`);
  return env;
}

export async function token(userName, passWord) {
  const j = await (await fetch(API + '/Authentication/Login', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userName, passWord }) })).json().catch(() => ({}));
  return j.data?.token || null;
}

const parse = async r => { const t = await r.text(); try { return JSON.parse(t); } catch { return { responseCode: r.status, responseMessage: t.slice(0, 300) }; } };

/** Client gắn token: get / json / form / put. */
export function client(tok) {
  const H = { Authorization: 'Bearer ' + tok };
  const qs = o => o ? '?' + new URLSearchParams(Object.entries(o).filter(([, v]) => v !== undefined && v !== null).map(([k, v]) => [k, String(v)])) : '';
  return {
    get: async (u, q) => parse(await fetch(API + u + qs(q), { headers: H })),
    json: async (u, o, method = 'POST') => parse(await fetch(API + u, { method, headers: { ...H, 'Content-Type': 'application/json' }, body: JSON.stringify(o) })),
    form: async (u, o, method = 'POST') => parse(await fetch(API + u, { method, headers: { ...H, 'Content-Type': 'application/x-www-form-urlencoded' }, body: new URLSearchParams(Object.entries(o).filter(([, v]) => v !== undefined && v !== null).map(([k, v]) => [k, String(v)])) })),
  };
}

export async function admin() {
  const t = await token(process.env.DC_USER || 'admin', need('DC_PASS'));
  if (!t) { console.error('Đăng nhập quản trị thất bại (DC_USER / DC_PASS)'); process.exit(2); }
  return client(t);
}

export const ok = r => r && Number(r.responseCode) === 200;
export const list = r => r?.listData || r?.data?.listData || r?.data?.listItem || (Array.isArray(r?.data) ? r.data : []);
/** Ngày giờ Việt Nam. */
// UAT_TODAY: ngày thử khi API chạy với đồng hồ giả (BusinessRules__TestClockNow).
export const today = () => process.env.UAT_TODAY || new Date(Date.now() + 7 * 3600e3).toISOString().slice(0, 10);
export const addDays = (d, n) => new Date(Date.parse(d + 'T00:00:00Z') + n * 864e5).toISOString().slice(0, 10);
export const monday = d => { const x = new Date(d + 'T00:00:00Z'); const w = (x.getUTCDay() + 6) % 7; return addDays(d, -w); };

/** Bộ đếm thay đổi – "chạy lại = 0 thay đổi" in ở cuối. */
export const stats = { change: 0, same: 0, fail: 0 };
export function did(msg) { stats.change++; console.log((APPLY ? '  + ' : '  ~ (thử) ') + msg); }
export function same(msg) { stats.same++; if (process.argv.includes('-v')) console.log('  = ' + msg); }
export function fail(msg, r) { stats.fail++; console.log('  ! ' + msg + (r ? ' – ' + (r.responseMessage || JSON.stringify(r).slice(0, 200)) : '')); }
export function summary(name) {
  console.log(`== ${name}: ${stats.change} thay đổi${APPLY ? '' : ' (chưa ghi – thêm --yes)'} · ${stats.same} đã đúng · ${stats.fail} lỗi`);
  if (stats.fail) process.exitCode = 1;
}
