// AGENT-SUB-1 – CHỈ MÁY DEV của người phát triển: cầu nối kiểu OpenAI (POST /v1/chat/completions) chạy Claude Agent SDK
// bằng ĐĂNG NHẬP SUBSCRIPTION của người dùng máy (claude /login – %USERPROFILE%\.claude\.credentials.json), KHÔNG dùng khóa API.
// Máy khác / server test / production: KHÔNG chạy file này – Agent:ModelAccess = ApiKey, gọi Hermes + ANTHROPIC_API_KEY như cũ.
//
// Luồng: AppDelicare.WebApi (Agent:ModelAccess = Subscription → Agent:LocalSdkUrl) → cầu nối này (127.0.0.1:8650)
//        → Claude Agent SDK (subscription) → công cụ qua MCP ToolGateway (http://localhost:5130/mcp) với X-Agent-Code / X-Agent-Key /
//        X-On-Behalf-Of (vé người hỏi, chuyển nguyên) → ToolGateway lọc quyền đúng như qua Hermes.
// Prompt hệ thống: app-delicare-agents/<MÃ>/SOUL.md. Công cụ dựng sẵn của Claude Code (Bash, Read, Write, Web…) TẮT hết.
// Sau mỗi lượt: báo token qua công cụ bao_chi_phi (mo_hinh "subscription:<mô hình>", chi_phi 0) – tab Sử dụng & chi phí thấy lượt, 0 đ.
//
// Biến môi trường (không ghi giá trị vào repo):
//   AGENT_SDK_PORT (8650) · TOOLGATEWAY_URL (http://localhost:5130) · AGENT_SDK_MODEL (claude-sonnet-5-5) · AGENT_SDK_MAX_TURNS (12)
//   AGENT_KEY_<MÃ> – khóa agent, cùng giá trị ToolGateway đang dùng (start-agent-local.ps1 tự đặt)
//   AGENT_SDK_BEARER – tùy chọn: nếu đặt, yêu cầu phải có Authorization: Bearer <giá trị> (WebApi gửi HERMES_API_KEY)
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { query } from '@anthropic-ai/claude-agent-sdk';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const AGENTS_DIR = path.join(ROOT, 'app-delicare-agents');
const PORT = Number(process.env.AGENT_SDK_PORT || 8650);
const GW = (process.env.TOOLGATEWAY_URL || 'http://localhost:5130').replace(/\/$/, '');
const MODEL = process.env.AGENT_SDK_MODEL || 'claude-sonnet-5-5';
const MAX_TURNS = Number(process.env.AGENT_SDK_MAX_TURNS || 12);
const BEARER = process.env.AGENT_SDK_BEARER || '';
const AGENT_RE = /^[A-Z]{2,10}$/;

/** Môi trường tiến trình SDK: bỏ mọi khóa API → SDK buộc dùng đăng nhập subscription của người dùng máy. */
function subscriptionEnv() {
  // ENABLE_CLAUDEAI_MCP_SERVERS=false: KHÔNG nạp connector claude.ai của tài khoản (Drive, Docs…) – agent chỉ thấy công cụ DELI-CARE.
  const env = { ...process.env, CLAUDE_AGENT_SDK_CLIENT_APP: 'delicare-agent-sdk-bridge/1.0', ENABLE_CLAUDEAI_MCP_SERVERS: 'false' };
  for (const k of ['ANTHROPIC_API_KEY', 'ANTHROPIC_AUTH_TOKEN', 'CLAUDE_CODE_USE_BEDROCK', 'CLAUDE_CODE_USE_VERTEX', 'ANTHROPIC_BASE_URL']) delete env[k];
  for (const k of Object.keys(env)) if (/^AGENT_KEY_/.test(k) || k === 'AGENT_SDK_BEARER' || k === 'HERMES_API_KEY') delete env[k];
  return env;
}

function soulOf(agent) {
  const p = path.join(AGENTS_DIR, agent, 'SOUL.md');
  if (!fs.existsSync(p)) return null;
  return fs.readFileSync(p, 'utf8')
    + '\n\n## Kênh hiện tại\nĐang trả lời qua cầu nối Agent SDK trên máy dev (AGENT-SUB-1). Công cụ nghiệp vụ là các công cụ mcp__delicare__*; trả lời tiếng Việt, ngắn gọn.';
}

/** Hội thoại OpenAI → 1 prompt: lịch sử (đã cắt ở WebApi) + câu hỏi cuối. Tin "system" từ phía gọi nối vào prompt hệ thống. */
function toPrompt(messages) {
  const sys = [], turns = [];
  for (const m of messages || []) {
    const c = typeof m.content === 'string' ? m.content : Array.isArray(m.content) ? m.content.map(p => p && p.text || '').join('') : '';
    if (!c) continue;
    if (m.role === 'system') sys.push(c); else turns.push({ role: m.role === 'assistant' ? 'Trợ lý' : 'Người dùng', c });
  }
  const last = turns.pop();
  if (!last) return null;
  const hist = turns.length ? '<lich_su_hoi_thoai>\n' + turns.map(t => `${t.role}: ${t.c}`).join('\n\n') + '\n</lich_su_hoi_thoai>\n\n' : '';
  return { system: sys.join('\n\n'), prompt: hist + last.c };
}

async function reportCost(agent, key, corr, obo, model, usage) {
  if (!key || !usage) return;
  const inTok = (usage.input_tokens || 0) + (usage.cache_read_input_tokens || 0) + (usage.cache_creation_input_tokens || 0);
  try {
    await fetch(GW + '/tools/bao_chi_phi', {
      method: 'POST',
      headers: Object.assign({ 'Content-Type': 'application/json', 'X-Agent-Code': agent, 'X-Agent-Key': key, 'X-Correlation-Id': corr || '' }, obo ? { 'X-On-Behalf-Of': obo } : {}),
      body: JSON.stringify({ mo_hinh: 'subscription:' + model, token_vao: inTok, token_ra: usage.output_tokens || 0, chi_phi: 0, luot: 'sdk-' + (corr || Date.now()) }),
      signal: AbortSignal.timeout(5000),
    });
  } catch (e) { log('bao_chi_phi lỗi: ' + e.message); }
}

const log = s => console.log(new Date().toISOString() + ' ' + s);
const send = (res, status, body) => { res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8' }); res.end(JSON.stringify(body)); };
const err = (res, status, message, type = 'invalid_request_error') => send(res, status, { error: { message, type } });
const isLoopback = a => a === '127.0.0.1' || a === '::1' || a === '::ffff:127.0.0.1';

async function chat(req, res, body) {
  const agent = String(req.headers['x-agent-code'] || String(body.model || '').replace(/^delicare-/i, '')).toUpperCase();
  if (!AGENT_RE.test(agent)) return err(res, 400, 'Thiếu mã agent (model "delicare-<mã>" hoặc X-Agent-Code)');
  const soul = soulOf(agent);
  if (!soul) return err(res, 404, 'Không có app-delicare-agents/' + agent + '/SOUL.md');
  const key = process.env['AGENT_KEY_' + agent];
  if (!key) return err(res, 503, 'Cầu nối chưa có khóa AGENT_KEY_' + agent + ' – chạy tools/agent-sdk-bridge/start-agent-local.ps1');
  const conv = toPrompt(body.messages);
  if (!conv) return err(res, 400, 'Thiếu câu hỏi (messages)');
  const corr = String(req.headers['x-correlation-id'] || 'sdk-' + Date.now().toString(36));
  const obo = req.headers['x-on-behalf-of'] ? String(req.headers['x-on-behalf-of']) : null;
  const model = String(req.headers['x-delicare-model'] || '') || MODEL;
  const headers = { 'X-Agent-Code': agent, 'X-Agent-Key': key, 'X-Correlation-Id': corr };
  if (obo) headers['X-On-Behalf-Of'] = obo;

  // Kiểm người hỏi trước (ping qua REST): bị từ chối (chưa liên kết / chưa có quyền Trợ lý / ngân sách…) → trả đúng câu ToolGateway, không gọi mô hình.
  if (obo) {
    const pre = await fetch(GW + '/tools/ping', { method: 'POST', headers: Object.assign({ 'Content-Type': 'application/json' }, headers), body: '{}', signal: AbortSignal.timeout(10000) })
      .then(async r => ({ status: r.status, body: await r.json().catch(() => ({})) })).catch(e => ({ status: 0, body: { message: e.message } }));
    if (pre.status === 0) return err(res, 502, 'Không kết nối được ToolGateway ' + GW + ': ' + pre.body.message, 'server_error');
    if (pre.status !== 200) {
      log(`${agent} ${corr} người hỏi bị từ chối ${pre.status} ${pre.body.code || ''}`);
      return send(res, 200, { id: 'chatcmpl-' + corr, object: 'chat.completion', created: Math.floor(Date.now() / 1000), model: 'delicare-' + agent.toLowerCase(),
        choices: [{ index: 0, message: { role: 'assistant', content: pre.body.message || 'Không có quyền' }, finish_reason: 'stop' }],
        usage: { prompt_tokens: 0, completion_tokens: 0, total_tokens: 0 }, delicare: { access: 'subscription', refused: pre.body.code || pre.status } });
    }
  }
  const ac = new AbortController();
  res.on('close', () => { if (!res.writableEnded) ac.abort(); });
  const t0 = Date.now();
  let text = '', result = null, authSource = null;
  try {
    for await (const m of query({
      prompt: conv.prompt,
      options: {
        systemPrompt: conv.system ? soul + '\n\n' + conv.system : soul,
        model,
        maxTurns: MAX_TURNS,
        tools: [],
        strictMcpConfig: true, // bỏ .mcp.json / cấu hình MCP người dùng / plugin
        mcpServers: { delicare: { type: 'http', url: GW + '/mcp', headers, alwaysLoad: true, timeout: 60000 } },
        allowedTools: ['mcp__delicare__*'],
        disallowedTools: ['Bash', 'Read', 'Write', 'Edit', 'Glob', 'Grep', 'WebSearch', 'WebFetch', 'NotebookEdit', 'Task', 'Agent'],
        permissionMode: 'dontAsk',
        settingSources: [],
        persistSession: false,
        cwd: path.join(AGENTS_DIR, agent),
        env: subscriptionEnv(),
        abortController: ac,
      },
    })) {
      if (m.type === 'system' && m.subtype === 'init') {
        authSource = m.apiKeySource;
        const foreign = (m.tools || []).filter(t => !/^mcp__delicare__/.test(t));
        if (foreign.length) { ac.abort(); throw new Error('Phát hiện công cụ ngoài DELI-CARE (' + foreign.slice(0, 5).join(', ') + ') – dừng lượt'); }
      }
      if (m.type === 'assistant') for (const b of m.message.content || []) if (b.type === 'text') text = b.text;
      if (m.type === 'result') result = m;
    }
  } catch (e) {
    log(`${agent} ${corr} LỖI SDK: ${e.message}`);
    return err(res, 502, 'Agent SDK lỗi: ' + e.message.slice(0, 300), 'server_error');
  }
  if (authSource && authSource !== 'none' && !/oauth|claude\.ai|subscription/i.test(authSource))
    log(`${agent} CẢNH BÁO: nguồn xác thực SDK = ${authSource} (mong đợi đăng nhập subscription)`);
  if (!result || result.is_error) {
    log(`${agent} ${corr} kết quả lỗi: ${result && result.subtype}`);
    return err(res, 502, 'Agent SDK không trả kết quả (' + (result && result.subtype || 'không rõ') + ')', 'server_error');
  }
  const answer = (typeof result.result === 'string' && result.result) || text;
  const usage = result.usage || {};
  log(`${agent} ${corr} ${Date.now() - t0} ms · ${result.num_turns} vòng · vào ${usage.input_tokens || 0} ra ${usage.output_tokens || 0} · xác thực ${authSource}`);
  reportCost(agent, key, corr, obo, model, usage);
  send(res, 200, {
    id: 'chatcmpl-' + (result.session_id || corr), object: 'chat.completion', created: Math.floor(Date.now() / 1000), model: 'delicare-' + agent.toLowerCase(),
    choices: [{ index: 0, message: { role: 'assistant', content: answer }, finish_reason: 'stop' }],
    usage: { prompt_tokens: usage.input_tokens || 0, completion_tokens: usage.output_tokens || 0, total_tokens: (usage.input_tokens || 0) + (usage.output_tokens || 0) },
    delicare: { access: 'subscription', authSource, model },
  });
}

const server = http.createServer((req, res) => {
  if (!isLoopback(req.socket.remoteAddress)) return err(res, 403, 'Chỉ nhận yêu cầu từ máy này (127.0.0.1)', 'permission_error');
  const url = (req.url || '').split('?')[0];
  if (req.method === 'GET' && (url === '/health' || url === '/v1/models'))
    return send(res, 200, { ok: true, access: 'subscription', model: MODEL, gateway: GW, agents: fs.readdirSync(AGENTS_DIR).filter(d => AGENT_RE.test(d) && !!process.env['AGENT_KEY_' + d]) });
  if (req.method !== 'POST' || url !== '/v1/chat/completions') return err(res, 404, 'Không có đường dẫn ' + url);
  if (BEARER && req.headers.authorization !== 'Bearer ' + BEARER) return err(res, 401, 'Sai Bearer', 'authentication_error');
  let raw = '';
  req.setEncoding('utf8');
  req.on('data', c => { raw += c; if (raw.length > 1_000_000) req.destroy(); });
  req.on('end', () => {
    let body;
    try { body = JSON.parse(raw || '{}'); } catch { return err(res, 400, 'JSON không hợp lệ'); }
    if (body.stream) return err(res, 400, 'Cầu nối chỉ hỗ trợ stream=false');
    chat(req, res, body).catch(e => { log('LỖI ' + e.stack); if (!res.headersSent) err(res, 500, e.message, 'server_error'); });
  });
});
server.listen(PORT, '127.0.0.1', () => log(`Cầu nối Agent SDK (subscription) http://127.0.0.1:${PORT}/v1 · ToolGateway ${GW} · mô hình ${MODEL}`));
