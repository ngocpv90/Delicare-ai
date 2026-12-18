/* AI-21 (D-138): Trung tâm Agent – MỘT màn 7 tab trong nhóm Điều hành (#/ai-agents?tab=overview|chat|tasks|flow|schedule|log|usage), nền sáng theo
 * mockup docs/frontend-handoff/assets/ai-center/ (Overview, Chat, Tasks, Flow). Tab hiện theo quyền Xem của mục tương ứng (mục ẩn khỏi sidebar, giữ dòng quyền):
 * Tổng quan = ai-agents · Giao việc = ai-tasks · Luồng = ai-flow · Lịch chạy = ai-schedule · Nhật ký = ai-agent-log · Sử dụng & chi phí = ai-cost (CEO / COO / FIN-IT);
 * Chat mở cho người vào được màn (API Agent/Chat – quyền giao nhau agent ∩ người hỏi). #/ai-agent-log, #/ai-schedule, #/ai-flow, #/ai-tasks cũ → chuyển sang tab.
 * Chi tiết 1 agent: #/ai-agents?code=WH (AI-6). Bật / tắt agent = Sửa Trung tâm Agent (BotStatus, có hiệu lực ngay ở ToolGateway).
 * API: Agent/GetOverview · GetChatAgents · GetTasks · CloseTask · GetFlowDay · GetFlows · GetSchedules · SaveSchedule · GetActivity · GetCost · Chat · GetAll · GetById · SaveIsActive;
 * Knowledge/GetTree · GetNote · Search · GetHistory · Save.
 * AI-26 (D-153): Tổng quan = 13 ô robot (nhấp: khung chi tiết 4 tab · nhấp đúp: Chat đúng agent) + 3 nhóm cũ + dải sức khỏe + 6 chỉ số hỏi đáp (Hôm nay / 7 / 30 ngày)
 * + bảng agent + Câu hỏi cần cải thiện (Giao xử lý) + Hỏi nhiều nhất (Agent/GetMonitor · GetHistory · GetAgentDetail · AssignQa); Chat theo cuộc trò chuyện dùng chung khung nổi (ai-assist.js).
 * Mở thẳng khung chi tiết: #/ai-agents?tab=overview&agent=WH&dtab=hist|ov|err|cfg (link trong cảnh báo bot FIN-IT). */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const FN = APP.FN || {};
  // AI-22.1: vùng con "20 Kinh doanh & Hợp đồng/Hợp đồng khách hàng" → "20 › Hợp đồng khách hàng" (quyền riêng từng vùng).
  const kfName = nm => String(nm || '').replace(/^(\d+)[^/]*\//, '$1 › ');
  const def = (id, name, grp) => { if (!FN[id]) FN[id] = { extra: true, ph: 'AI', grp, fn: name, id, name, types: ['LS'], table: null, rel: [], st: 'MAPPED', note: '' }; };
  def('ai-agents', 'Trung tâm Agent', 'Điều hành'); def('knowledge', 'Kho tri thức', 'Tài liệu & Tri thức'); // HDSD-1: đổi tên nhóm
  ['ai-agent-log', 'ai-flow', 'ai-tasks', 'ai-schedule', 'ai-cost'].forEach(id => def(id, id, 'Điều hành'));

  const TABS = [['overview', 'Tổng quan', 'ai-agents'], ['chat', 'Chat với agent', null], ['tasks', 'Giao việc', 'ai-tasks'], ['flow', 'Luồng liên phòng', 'ai-flow'],
    ['schedule', 'Lịch chạy', 'ai-schedule'], ['log', 'Nhật ký agent', 'ai-agent-log'], ['usage', 'Sử dụng & chi phí', 'ai-cost'], ['bot', 'Bot Trợ lý', 'ai-agents']]; // AI-23.2: Bot Trợ lý – người xem Tổng quan
  const SUB = {
    overview: '13 agent vận hành bếp ăn · lệnh ghi luôn có người xác nhận ở Phê duyệt',
    chat: 'Agent chỉ trả lời trong phạm vi quyền của anh / chị · đề xuất ghi chờ xác nhận ở Phê duyệt › Lệnh của agent',
    tasks: 'Sự cố agent phát hiện, kèm việc nên làm · chỉ hiện việc thuộc quyền của anh / chị · yêu cầu duyệt vẫn ở màn Phê duyệt',
    flow: 'Quy trình QT-SX-01 từ đơn hàng đến báo cáo · trạng thái từng bước tính từ dữ liệu · bước kẹt tự sinh việc cho agent phòng đó',
    schedule: 'Lịch lấy từ app-delicare-agents/schedules.json – cùng một tệp sinh cron cho Hermes',
    log: 'Mọi lời gọi công cụ của agent (kênh HERMES) – ai hỏi, kết quả, thời gian',
    bot: 'Bot Telegram Trợ lý (Hermes) – ai được hỏi theo quyền mục "Dùng bot Trợ lý" · tạm dừng là từ chối ngay',
    usage: 'Chi phí mô hình theo token Hermes báo mỗi lượt × đơn giá · ngân sách Agent:MonthlyBudget',
  };
  const isOverview = () => { const p = Store.perm('ai-agents'); return p.access !== false && !p.tabsOnly; };
  const tabOk = ([key, , id]) => key === 'overview' || key === 'bot' ? isOverview() : !id || Store.perm(id).access !== false;
  const tabsFor = () => TABS.filter(tabOk);
  const go = (tab, extra) => { location.hash = APP.href('ai-agents?tab=') + tab + (extra ? '&' + Object.entries(extra).filter(([, v]) => v != null && v !== '').map(([k, v]) => k + '=' + encodeURIComponent(v)).join('&') : ''); };
  APP.agentChat = (code, q) => go('chat', { agent: code || 'VIVI', q });

  const STATUS = { Succeeded: ['Thành công', 'green'], Denied: ['Bị từ chối', 'orange'], Failed: ['Lỗi', 'red'] };
  const ST = { ok: ['Đang chạy', 'ok'], key: ['Thiếu khóa', 'key'], off: ['Chưa bật', 'off'] };
  const chip = (txt, color) => `<span class="badge ${color || ''}">${esc(txt)}</span>`;
  const stChip = s => `<span class="ac-chip ${(ST[s] || ST.off)[1]}">${esc((ST[s] || ST.off)[0])}</span>`;
  const when = d => (d ? U.dt(d) : '–');
  const hm = d => (d ? String(d).slice(11, 16) : '');
  const loading = '<div class="muted small">Đang tải…</div>';
  const TODAY = () => U.day(U.iso(new Date()));
  const money = v => U.num(Math.round(v || 0)) + ' đ';
  const shortMoney = v => Math.abs(v || 0) >= 1e6 ? U.num((v || 0) / 1e6, 2) + ' tr đ' : money(v);
  /** Avatar robot SVG theo màu agent (mockup ai-center); agent chưa bật → xám. */
  const robot = (c, on, size, mini) => `<span class="ac-ring ${on ? '' : 'off'}" style="--c:${esc(c || '#4F6B1F')};width:${size}px;height:${size}px"><svg width="${Math.round(size * .64)}" height="${Math.round(size * .64)}" viewBox="0 0 40 40" aria-hidden="true">${mini ? '' : `<line x1="20" y1="3" x2="20" y2="9" stroke="${esc(c)}" stroke-width="2"/><circle cx="20" cy="3" r="2.5" fill="${esc(c)}"/>`}<rect x="7" y="9" width="26" height="22" rx="9" fill="#fff" stroke="${esc(c)}" stroke-width="${mini ? 2 : 1.5}"/><rect x="11" y="14" width="18" height="10" rx="5" fill="#1F2A1A"/><path d="M14 19.5q2-2.5 4 0M22 19.5q2-2.5 4 0" stroke="${on ? '#7CE0A8' : '#9AA391'}" stroke-width="1.8" fill="none" stroke-linecap="round"/>${mini ? '' : `<circle cx="20" cy="28" r="1.8" fill="${esc(c)}"/>`}</svg></span>`;
  APP.agentRobot = robot; // AI-26: dùng chung ở khung trợ lý nổi (ai-assist.js)
  const cache = { agents: null, board: null, boardAt: 0 };
  const chatAgents = () => cache.agents ? Promise.resolve(cache.agents) : Store.query('Agent/GetChatAgents').then(x => (cache.agents = x.ok ? (x.list || []) : []));
  // AI-25.2 (D-143): câu hỏi nhanh kênh web theo quyền người xem (Agent/GetQuick – mọi agent 1 lần, giữ trong phiên trang).
  const quickAll = () => cache.quick ? Promise.resolve(cache.quick) : Store.query('Agent/GetQuick', { kenh: 'web' }).then(x => (cache.quick = x.ok ? (x.list || []) : []));
  const loadBoard = force => (!force && cache.board && Date.now() - cache.boardAt < 30000) ? Promise.resolve(cache.board)
    : Store.query('Agent/GetTasks', { includeDone: true }).then(x => { if (x.ok && x.data) { cache.board = x.data; cache.boardAt = Date.now(); } return x.ok ? x.data : null; });

  /** Khung chung: tiêu đề + thanh tab (theo quyền) + vùng nội dung. */
  function frame(el, f, tab, actions) {
    const name = (TABS.find(t => t[0] === tab) || TABS[0])[1];
    el.innerHTML = APP.header(Object.assign({}, f || FN['ai-agents'], { name: 'Trung tâm Agent', grp: 'Điều hành' }), actions || '', { noNote: true, title: name, sub: esc(SUB[tab] || '') })
      + `<nav class="ac-tabs" aria-label="Trung tâm Agent">${tabsFor().map(([k, n]) => `<a href="${APP.href('ai-agents')}?tab=${k}" class="ac-tab ${k === tab ? 'on' : ''}" ${k === tab ? 'aria-current="page"' : ''}>${esc(n)}${k === 'tasks' ? '<span class="ac-cnt" data-taskcnt hidden></span>' : ''}</a>`).join('')}</nav><div id="acBody">${loading}</div>`;
    if (Store.perm('ai-tasks').access !== false) loadBoard(false).then(b => { const c = el.querySelector('[data-taskcnt]'); if (c && b && b.open) { c.textContent = b.open; c.hidden = false; } });
    return el.querySelector('#acBody');
  }

  APP.register('ai-agents', (el, f, p) => {
    p = p || {};
    if (p.code) return detail(el, f, p.code);
    const list = tabsFor();
    let tab = p.tab && list.some(t => t[0] === p.tab) ? p.tab : (list.find(t => t[0] !== 'chat') || list[0] || TABS[1])[0]; // không có Tổng quan → tab đầu có quyền (vd Giao việc), Chat sau cùng
    if (p.tab && p.tab !== tab && TABS.some(t => t[0] === p.tab)) UI.toast('Anh / chị chưa có quyền xem tab này', 'warn');
    ({ overview, chat, tasks, flow, schedule, log, usage, bot })[tab](el, f, p);
  });
  // Mục cũ (AI-6 / AI-11 / AI-12) → tab của Trung tâm Agent.
  [['ai-agent-log', 'log'], ['ai-schedule', 'schedule'], ['ai-flow', 'flow'], ['ai-tasks', 'tasks'], ['ai-cost', 'usage']].forEach(([id, tab]) => APP.register(id, (el, f, p) => {
    const q = Object.entries(p || {}).filter(([k]) => k !== 'tab').map(([k, v]) => '&' + k + '=' + encodeURIComponent(v)).join('');
    location.replace(APP.href('ai-agents?tab=') + tab + q);
  }));

  // ================= Tổng quan (AI-21 + AI-26 D-153 b, c, d: giám sát hỏi đáp) =================
  const ov = { period: 'today' };
  const MST = { ok: ['Hoạt động tốt', 't-ok', 'ok'], slow: ['Phản hồi chậm', 't-warn', 'key'], err: ['Có lỗi công cụ', 't-bad', 'bad'], off: ['Chưa bật', 't-off', ''] };
  const RES = { ok: ['Trả lời được', 't-ok'], nodata: ['Thiếu dữ liệu', 't-warn'], deny: ['Ngoài quyền', 't-blue'], err: ['Lỗi', 't-bad'] };
  const CH = { WEB: 'Web', PANEL: 'Khung trợ lý', BOT: 'Bot Trợ lý', ZALO: 'Zalo', LICH: 'Theo lịch' };
  const tag = (txt, cls) => `<span class="aa-tag ${cls || 't-off'}">${esc(txt)}</span>`;
  const pctB = (v, good = 90, warn = 80) => v == null ? '<span class="muted">–</span>' : `<b style="color:${v >= good ? '#2E6B12' : v >= warn ? '#8A5A00' : '#A12B1F'}">${U.num(v)} %</b>`;
  const sec = v => (v == null ? '–' : U.num(v, 1) + ' s');
  const dm = d => (d ? String(d).slice(8, 10) + '/' + String(d).slice(5, 7) + ' ' + String(d).slice(11, 16) : '');
  const spark = (a, c) => { const mx = Math.max(...a, 1), mn = Math.min(...a); return `<svg width="90" height="26" viewBox="0 0 90 26" aria-hidden="true"><polyline fill="none" stroke="${esc(c || '#4F6B1F')}" stroke-width="2" points="${a.map((v, i) => (i * 15) + ',' + (23 - (v - mn) / ((mx - mn) || 1) * 20)).join(' ')}"/></svg>`; };
  /** Trích câu trả lời đã lưu (bản cũ còn ký hiệu Markdown) → chữ dễ đọc. */
  const plainMd = t => String(t || '').replace(/^[ \t]*#{1,6}[ \t]*/gm, '').replace(/\*\*(.+?)\*\*/g, '$1').replace(/^[ \t]*[-*][ \t]+/gm, '• ');
  /** D-153 b: nhấp 1 lần (chờ 250 ms) = khung chi tiết; nhấp đúp = Chat với đúng agent đó (agent chưa bật → chỉ chi tiết). Cảm ứng: chạm = khung chi tiết ngay, Chat bằng nút 💬 Chat trong khung. */
  let clickT = null;
  const wirePick = (root, one) => root.querySelectorAll('[data-pick]').forEach(x => {
    // RESP-1.5: màn cảm ứng không có nhấp đúp → chạm mở khung chi tiết ngay (khung có nút 💬 Chat), không chờ 250 ms.
    x.onclick = () => { clearTimeout(clickT); if (matchMedia('(hover: none)').matches) { one(x.dataset.pick); return; } clickT = setTimeout(() => one(x.dataset.pick), 250); };
    x.ondblclick = e => { e.preventDefault(); clearTimeout(clickT); if (x.dataset.live === '1') go('chat', { agent: x.dataset.pick }); else one(x.dataset.pick); };
    x.onkeydown = e => { if (e.key === 'Enter' && x.tagName !== 'BUTTON') { e.preventDefault(); one(x.dataset.pick); } };
  });
  /** "Giao xử lý" (D-153 c): câu hỏi cần cải thiện → việc ở Giao việc (98 Công việc). */
  const assignQa = (corr, after) => UI.confirm('Tạo việc theo dõi ở <b>Giao việc</b> cho câu hỏi này (hạn 7 ngày) – phụ trách agent / IT bổ sung dữ liệu, SOP hoặc chỉnh hướng dẫn agent.', note =>
    Store.act('Agent/AssignQa', { json: { correlationId: corr, note: note || null } }).then(r => { if (r.ok) { cache.board = null; after && after(); } }), { title: 'Giao xử lý', input: 'Ghi chú cho người xử lý (không bắt buộc)', ok: 'Giao xử lý' });

  function overview(el, f, p) {
    const seg = `<span class="ac-seg" role="group" aria-label="Khoảng thời gian">${[['today', 'Hôm nay'], ['7d', '7 ngày'], ['30d', '30 ngày']].map(([k, l]) => `<button type="button" data-per="${k}" class="${ov.period === k ? 'on' : ''}" aria-pressed="${ov.period === k}">${l}</button>`).join('')}</span>`;
    const b = frame(el, f, 'overview', `${seg}<button class="btn" id="acRefresh">${I('refresh')} Làm mới</button><a class="btn primary" href="${APP.href('ai-agents')}?tab=chat&agent=VIVI">Hỏi Trợ lý điều hành</a>`);
    el.querySelector('#acRefresh').onclick = () => { cache.board = null; APP.refresh(); };
    el.querySelectorAll('[data-per]').forEach(x => x.onclick = () => { ov.period = x.dataset.per; APP.refresh(); });
    const canCost = Store.perm('ai-cost').access !== false;
    Promise.all([Store.query('Agent/GetOverview'), Store.query('Agent/GetMonitor', { period: ov.period })]).then(([x, mx]) => {
      if (!b.isConnected) return;
      if (!x.ok || !x.data) { b.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được Trung tâm Agent')}</div>`; return; }
      const d = x.data, agents = d.listAgent || [], m = mx.ok ? mx.data : null;
      const mon = c => ((m && m.listAgent) || []).find(z => z.code === c) || null;
      const stOf = a => (a.state === 'off' ? 'off' : (mon(a.code) || {}).state || 'ok');
      const group = (cls, title, href, link, items) => `<section class="ac-group ${cls}"><div class="ac-group-h"><h2>${esc(title)}</h2>${href ? `<a href="${href}">${esc(link)} ›</a>` : ''}</div><div class="ac-group-g">${items.map(k => `<a class="ac-kpi" href="${k.href || '#'}"><div class="l">${esc(k.label)}</div><div class="v" style="${k.color ? 'color:' + k.color : ''}">${esc(k.v)}<span>${esc(k.sub || '')}</span></div><div class="n">${esc(k.note || '')}</div></a>`).join('')}</div></section>`;
      const canTasks = Store.perm('ai-tasks').access !== false, canFlow = Store.perm('ai-flow').access !== false, canAssign = Store.perm('ai-tasks').edit === true;
      const g1 = [];
      if (canTasks) g1.push({ label: 'Việc đang mở', v: U.num(d.tasksOpen), note: d.tasksHot ? `${d.tasksHot} cần xử lý ngay` : 'không có việc gấp', color: d.tasksHot ? '#A12B1F' : '', href: APP.href('ai-agents?tab=tasks') });
      if (canFlow) g1.push({ label: 'Luồng liên phòng', v: U.num(d.flowAttention), sub: ` / ${d.flowSteps} bước`, note: 'cần chú ý hôm nay', color: d.flowAttention ? '#8A5A00' : '', href: APP.href('ai-agents?tab=flow') });
      const logOk = Store.perm('ai-agent-log').access !== false, schOk = Store.perm('ai-schedule').access !== false;
      el.querySelector('#acPill') && el.querySelector('#acPill').remove();
      const tiles = `<div class="ac-tiles">${agents.map(a => { const s = stOf(a); return `<button type="button" class="ac-tile" data-pick="${esc(a.code)}" data-live="${a.state !== 'off' ? 1 : 0}" title="${a.state !== 'off' ? 'Nhấp: xem chi tiết · Nhấp đúp: trò chuyện' : 'Chưa bật – nhấp: xem chi tiết'}" aria-label="${esc(a.name)}">${robot(a.color, a.state !== 'off', 58)}<span class="ell b">${esc(a.short)}</span><span class="ac-tile-n"><i class="ac-dot ${MST[s][2]}"></i>${U.num(a.callsToday)} lượt</span></button>`; }).join('')}</div>`;
      const groups = `<div class="ac-groups">${g1.length ? group('hot', 'Cần xử lý hôm nay', canTasks ? APP.href('ai-agents?tab=tasks') : '', 'Giao việc', g1) : ''}
          ${group('', 'Hoạt động agent', logOk ? APP.href('ai-agents?tab=log') : '', 'Nhật ký agent', [
            { label: 'Agent đang chạy', v: U.num(d.running), sub: ` / ${d.total}`, note: `${d.total - d.running} chưa bật / thiếu khóa` },
            { label: 'Lượt hỏi hôm nay', v: U.num(d.callsToday), note: `${d.askers} người · ${d.failedToday} lỗi · ${d.deniedToday} từ chối`, href: logOk ? APP.href('ai-agents?tab=log') : '' },
            { label: 'Lịch tự động', v: U.num(d.schedulesOn), sub: ` / ${d.schedulesTotal}`, note: 'việc đang bật', href: schOk ? APP.href('ai-agents?tab=schedule') : '' },
            { label: 'Kho tri thức', v: U.num(d.knowledgeNotes), note: 'ghi chú, SOP anh / chị xem được', href: '#/knowledge' }])}
          ${canCost ? '<a class="ac-group cost" id="acCostTile" href="' + APP.href('ai-agents?tab=usage') + '"><div class="ac-group-h"><h2>Chi phí AI</h2><span class="small">Chi tiết ›</span></div><div class="muted small">Đang tải…</div></a>' : ''}</div>`;
      b.innerHTML = tiles + groups + (m ? monitorHtml(m, agents, canAssign) : `<div class="notice warn small">${esc(mx.message || 'Chưa tải được phần giám sát hỏi đáp')}</div>`);
      const open = (code, tab) => agentDrawer(code, tab, agents);
      wirePick(b, code => open(code, 'hist'));
      b.querySelectorAll('[data-err]').forEach(x => x.onclick = () => open(x.dataset.err, 'err'));
      b.querySelectorAll('[data-qa-agent]').forEach(x => x.onclick = e => { if (e.target.closest('[data-assign]')) return; open(x.dataset.qaAgent, 'hist'); });
      b.querySelectorAll('[data-assign]').forEach(x => x.onclick = () => assignQa(x.dataset.assign, () => APP.refresh()));
      if (canCost) Store.query('Agent/GetCost').then(c => costPanels(b, c.ok ? c.data : null, agents));
      if (p && p.agent && agents.some(a => a.code === String(p.agent).toUpperCase())) { const code = String(p.agent).toUpperCase(), t = p.dtab; p.agent = ''; open(code, t); }
    });
  }

  function monitorHtml(m, agents, canAssign) {
    const h = m.health || {}, k = m.kpi || {}, per = { today: 'hôm nay', '7d': '7 ngày', '30d': '30 ngày' }[m.period] || '';
    const SRV = { ok: ['trực tuyến', '#2E6B12'], bad: ['mất kết nối', '#A12B1F'], idle: ['chưa có lượt 24 giờ', '#5E6853'], off: ['chưa cấu hình', '#8A5A00'] };
    const GW = { ok: ['ổn', '#2E6B12'], bad: ['lỗi', '#A12B1F'], idle: ['chưa có lượt 24 giờ', '#5E6853'] };
    const worst = (h.listErrAgent || [])[0];
    const health = `<section class="card ac-health"><span class="aa-tag ${h.state === 'bad' ? 't-bad' : h.state === 'warn' ? 't-warn' : 't-ok'}">● ${esc(h.label || '')}</span>
      <span class="small muted">Máy chủ agent <b style="color:${(SRV[h.server] || SRV.idle)[1]}">${esc((SRV[h.server] || SRV.idle)[0])}</b> · Cổng dữ liệu <b style="color:${(GW[h.gateway] || GW.idle)[1]}">${esc((GW[h.gateway] || GW.idle)[0])}</b> · Lỗi 24 giờ: <b style="color:${h.errors24h ? '#A12B1F' : 'inherit'}">${U.num(h.errors24h || 0)}</b>${(h.listErrAgent || []).length ? ' (' + h.listErrAgent.map(z => esc(z.name) + ' ' + z.count).join(', ') + ')' : ''} · Lịch tự động ${U.num(h.schedRuns || 0)} lượt hôm nay / ${U.num(h.schedOn || 0)} việc bật</span>
      <span style="flex:1"></span>${worst ? `<button type="button" class="btn sm" data-err="${esc(worst.key)}">Xem lỗi ${esc(worst.name)} ›</button>` : ''}</section>`;
    const change = k.prevQuestions ? Math.round((k.questions - k.prevQuestions) / k.prevQuestions * 100) : null;
    const card = (l, v, n, c) => `<div class="card ac-qk"><div class="small muted">${esc(l)}</div><b style="color:${c || 'inherit'}">${v}</b><div class="small muted ell">${n}</div></div>`;
    const kpis = `<div class="ac-qh"><h2>Tình hình hỏi đáp</h2>${m.allAskers ? '' : '<span class="small muted">chỉ câu hỏi của anh / chị (quyền Nhật ký agent mới xem được của mọi người)</span>'}</div><div class="ac-qks">
      ${card('Câu hỏi ' + per, U.num(k.questions || 0), esc((change == null ? '' : (change >= 0 ? '+' : '') + change + ' % so kỳ trước · ') + U.num(k.askers || 0) + ' người hỏi'))}
      ${card('Trả lời được', k.okPct == null ? '–' : U.num(k.okPct) + ' %', 'đủ dữ liệu, đúng quyền', '#2E6B12')}
      ${card('Thiếu dữ liệu', k.nodataPct == null ? '–' : U.num(k.nodataPct) + ' %', esc(U.num(k.nodata || 0) + ' câu → cần bổ sung'), '#8A5A00')}
      ${card('Ngoài quyền', k.denyPct == null ? '–' : U.num(k.denyPct) + ' %', 'đã báo người hỏi đúng người phụ trách', '#1E4E8C')}
      ${card('Hài lòng', k.upPct == null ? '–' : '👍 ' + U.num(k.upPct) + ' %', esc(U.num(k.votes || 0) + ' đánh giá · ' + U.num(k.down || 0)) + ' 👎', '#2E6B12')}
      ${card('Phản hồi trung bình', sec(k.avgSeconds), k.slowestAgent ? esc('chậm nhất: ' + k.slowestAgent + ' ' + sec(k.slowestSeconds)) : '–')}</div>`;
    const live = (m.listAgent || []).filter(a => a.state !== 'off'), off = (m.listAgent || []).filter(a => a.state === 'off');
    const color = c => (agents.find(a => a.code === c) || {}).color || '#4F6B1F';
    const table = `<section class="card ac-mon"><div class="ac-list-h"><h2>Agent đang chạy</h2><span class="small muted">nhấp: tình trạng, lịch sử hỏi đáp · nhấp đúp: trò chuyện</span></div>
      <div class="table-wrap"><table class="table dc-table ac-mon-t"><thead><tr><th>Agent</th><th>Tình trạng</th><th class="num">Câu hỏi</th><th class="hide-m">7 ngày</th><th class="num">Trả lời được</th><th class="num">👍</th><th class="num hide-m">Phản hồi</th><th class="hide-m hide-l">Lần gần nhất</th></tr></thead><tbody>
      ${live.length ? live.map(a => `<tr class="ac-mon-r" data-pick="${esc(a.code)}" data-live="1" tabindex="0" title="Nhấp: xem chi tiết · Nhấp đúp: trò chuyện"><td><div class="row-flex" style="gap:10px;align-items:center;flex-wrap:nowrap">${robot(color(a.code), true, 34, true)}<div style="min-width:0"><b class="ell">${esc(a.name)}</b><div class="small muted ell">${esc(a.serves)}</div></div></div></td>
        <td>${tag(MST[a.state][0] + (a.errors24h ? ' · ' + a.errors24h + ' lỗi' : ''), MST[a.state][1])}</td><td class="num"><b>${U.num(a.questions)}</b></td><td class="hide-m">${spark(a.listTrend || [], color(a.code))}</td>
        <td class="num">${pctB(a.okPct)}</td><td class="num">${pctB(a.upPct)}</td><td class="num hide-m" style="color:${a.avgSeconds > 8 ? '#A12B1F' : 'inherit'}">${sec(a.avgSeconds)}</td><td class="hide-m hide-l small muted">${a.lastAt ? esc(dm(a.lastAt) + (a.lastWho ? ' · ' + a.lastWho : '')) : '–'}</td></tr>`).join('') : '<tr><td colspan="8" class="muted small">Chưa có agent nào bật.</td></tr>'}</tbody></table></div>
      ${off.length ? `<details class="ac-off"><summary class="small muted">${off.length} agent chưa bật (${esc([...new Set(off.map(o => 'đợt ' + o.wave))].join(', '))})</summary><div class="ac-off-l">${off.map(o => `<span class="ac-off-c" data-pick="${esc(o.code)}" data-live="0" tabindex="0" role="button">${robot(color(o.code), false, 24, true)}${esc(o.name)} <span class="muted">· đợt ${o.wave}</span></span>`).join('')}</div></details>` : ''}</section>`;
    const ICON = r => (r.vote === 'down' ? '👎' : r.result === 'err' ? '✕' : '⚠');
    const why = r => (r.vote === 'down' ? (r.reason ? 'chê: ' + r.reason : 'người hỏi chê') : r.result === 'err' ? (r.errorNote || 'lỗi khi trả lời') : 'thiếu dữ liệu');
    const improve = `<section class="card ac-imp"><div class="spread"><h2>Câu hỏi cần cải thiện</h2>${tag(U.num(m.improveCount || 0), 't-warn')}</div><div class="small muted">trả lời thiếu dữ liệu, bị chê 👎 hoặc lỗi – xử lý để agent trả lời tốt hơn</div>
      ${(m.listImprove || []).length ? m.listImprove.map(r => `<div class="ac-imp-r" data-qa-agent="${esc(r.agent)}" role="button" tabindex="0"><span aria-hidden="true">${ICON(r)}</span><div style="flex:1;min-width:0"><b>${esc(r.question || 'Câu hỏi qua ' + (CH[r.channel] || 'bot') + ' – không lưu nội dung')}</b><div class="small muted">${esc(r.agentName)} · ${esc(why(r))}</div></div>${canAssign ? `<button type="button" class="btn sm" data-assign="${esc(r.correlationId)}">Giao xử lý</button>` : ''}</div>`).join('') : '<div class="small muted mt-s">Chưa có câu nào cần cải thiện trong kỳ này.</div>'}</section>`;
    const max = Math.max(1, ...(m.listTop || []).map(t => t.count));
    const top = `<section class="card ac-top"><h2>Hỏi nhiều nhất ${esc(per)}</h2>${(m.listTop || []).length ? m.listTop.map(t => `<div class="ac-top-r"><span class="ell" title="${esc(t.name)}">${esc(t.name)}</span><span class="ac-cost-t"><span style="width:${Math.round(t.count / max * 100)}%;background:#4F6B1F"></span></span><span class="num">${U.num(t.count)}</span></div>`).join('') : '<div class="small muted mt-s">Chưa có câu hỏi trên web trong kỳ này.</div>'}</section>`;
    return health + kpis + `<div class="ac-mon-g">${table}<aside class="ac-side">${improve}${top}</aside></div>`;
  }

  /** D-153 d: khung chi tiết 1 agent – 4 tab Lịch sử hỏi đáp · Tình hình · Lỗi & cảnh báo · Cấu hình (chỉ xem) + nút 💬 Chat. */
  function agentDrawer(code, dtab, agents) {
    document.querySelectorAll('.drawer-wrap.ac-dw').forEach(x => x.remove());
    const w = document.createElement('div'); w.className = 'drawer-wrap show ac-dw';
    w.innerHTML = `<aside class="drawer ac-drawer" role="dialog" aria-modal="true" aria-label="Chi tiết agent">${loading}</aside>`;
    document.body.appendChild(w);
    const close = () => w.remove();
    w.addEventListener('click', e => { if (e.target === w || e.target.closest('[data-close]')) close(); });
    const box = w.querySelector('.drawer');
    const st = { tab: ['hist', 'ov', 'err', 'cfg'].includes(dtab) ? dtab : 'hist', filter: 'all', q: '', page: 1, open: null, hist: null };
    const canAssign = Store.perm('ai-tasks').edit === true;
    Store.query('Agent/GetAgentDetail', { agent: code }).then(x => {
      if (!w.isConnected) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="drawer-head"><div class="t"><h2>Agent ${esc(code)}</h2></div><button type="button" class="btn-close" data-close aria-label="Đóng"></button></div><div class="drawer-body"><div class="notice warn">${esc(x.message || 'Không tải được agent')}</div></div>`; return; }
      const d = x.data, a = agents.find(z => z.code === code) || {}, s = MST[d.state] || MST.ok;
      const loadHist = () => Store.query('Agent/GetHistory', { agent: code, filter: st.filter, q: st.q, page: st.page }).then(h => { st.hist = h.ok ? h.data : { listRow: [], counts: {}, total: 0, err: h.message }; if (w.isConnected) paint(); });
      const histHtml = () => {
        const h = st.hist; if (!h) return loading;
        const c = h.counts || {}, F = [['all', 'Tất cả'], ['down', '👎'], ['nodata', 'Thiếu dữ liệu'], ['err', 'Lỗi'], ['deny', 'Ngoài quyền']];
        return `<div class="row-flex" style="gap:8px;flex-wrap:wrap"><input class="input" id="dwQ" placeholder="Tìm câu hỏi, người hỏi…" value="${esc(st.q)}" style="max-width:260px;height:34px" aria-label="Tìm câu hỏi"><span class="ac-seg">${F.map(([k, l]) => `<button type="button" data-f="${k}" class="${st.filter === k ? 'on' : ''}">${esc(l)} ${U.num(c[k] || 0)}</button>`).join('')}</span></div>
          ${h.allAskers ? '' : '<div class="small muted">Chỉ hiện câu hỏi của anh / chị – quyền Nhật ký agent mới xem được của mọi người.</div>'}${h.err ? `<div class="notice warn small">${esc(h.err)}</div>` : ''}
          ${(h.listRow || []).length ? h.listRow.map((r, i) => `<div class="ac-qa ${st.open === i ? 'on' : ''}" data-row="${i}"><div class="ac-qa-h"><span class="small muted ac-qa-t">${esc(dm(r.at))}</span><b class="ac-qa-q">${esc(r.question || 'Câu hỏi qua ' + (CH[r.channel] || 'bot') + ' – không lưu nội dung')}</b>${tag((RES[r.result] || RES.ok)[0], (RES[r.result] || RES.ok)[1])}${r.vote ? `<span title="${r.vote === 'up' ? 'Hữu ích' : 'Chưa hài lòng'}">${r.vote === 'up' ? '👍' : '👎'}</span>` : ''}</div>
            <div class="small muted ac-qa-s">${esc((r.asker || (r.channel === 'LICH' ? 'Theo lịch' : 'người dùng')) + ' · ' + (CH[r.channel] || r.channel) + ' · ' + sec(r.seconds))}</div>
            ${st.open === i ? `<div class="ac-qa-d">${r.answer ? `<div class="ac-qa-a">💬 ${esc(plainMd(r.answer))}</div>` : '<div class="small muted">Không lưu nội dung trả lời (lượt qua bot / theo lịch).</div>'}
              ${r.vote === 'down' && r.reason ? `<div class="small">👎 Lý do: ${esc(r.reason)}</div>` : ''}${r.errorNote ? `<div class="small" style="color:#A12B1F">✕ ${esc(r.errorNote)}</div>` : ''}
              <div class="small muted">🛠 Chức năng đã gọi: ${(r.listTool || []).length ? esc(r.listTool.join(', ')) : 'không gọi chức năng nào'}</div>
              ${r.listToolCode ? `<details class="aa-tech"><summary>Chi tiết kỹ thuật</summary><code>${esc(r.correlationId)}</code> · ${esc(r.listToolCode.join(', ') || '–')}</details>` : ''}
              <div class="row-flex" style="gap:6px">${r.mine && r.channel !== 'LICH' ? `<button type="button" class="btn sm" data-conv="${i}">Mở cuộc trò chuyện</button>` : ''}${canAssign && (r.result !== 'ok' || r.vote === 'down') ? `<button type="button" class="btn sm" data-assign="${esc(r.correlationId)}">Giao xử lý</button>` : ''}</div></div>` : ''}</div>`).join('')
            : '<div class="muted small">Chưa có lượt hỏi đáp nào khớp trong 30 ngày.</div>'}
          ${h.total > h.pageSize ? `<div class="spread small"><span class="muted">${U.num((h.page - 1) * h.pageSize + 1)}–${U.num(Math.min(h.total, h.page * h.pageSize))} / ${U.num(h.total)}</span><span class="row-flex" style="gap:6px"><button type="button" class="btn sm" data-pg="-1" ${h.page <= 1 ? 'disabled' : ''}>‹ Trước</button><button type="button" class="btn sm" data-pg="1" ${h.page * h.pageSize >= h.total ? 'disabled' : ''}>Sau ›</button></span></div>` : ''}`;
      };
      const t = d.today || {}, maxT = Math.max(1, ...(d.listTrend || []).map(z => z.count));
      const ovHtml = () => `<div class="aa-kpi">${[['Câu hỏi hôm nay', U.num(t.questions || 0)], ['Trả lời được', t.okPct == null ? '–' : U.num(t.okPct) + ' %'], ['Hài lòng', t.upPct == null ? '–' : '👍 ' + U.num(t.upPct) + ' %'], ['Phản hồi TB', sec(t.avgSeconds)], ['Người hỏi', U.num(t.askers || 0)], ['Lỗi 24 giờ', U.num(d.errors24h || 0)]].map(([l, v]) => `<div><small>${esc(l)}</small><b>${esc(v)}</b></div>`).join('')}</div>
        <div class="card ac-pad"><b>Lượt hỏi 7 ngày</b><div class="ac-bars">${(d.listTrend || []).map((z, i, arr) => `<div><span class="small">${U.num(z.count)}</span><i style="height:${Math.round(z.count / maxT * 80)}px;background:${esc(d.color || '#4F6B1F')};opacity:${i === arr.length - 1 ? 1 : 0.55}"></i><span class="small muted">${esc(z.name)}</span></div>`).join('')}</div></div>
        <div class="card ac-pad"><b>Chức năng được gọi nhiều (7 ngày)</b>${(d.listTool || []).length ? d.listTool.map(z => `<div class="spread small ac-tool-r"><span>${esc(z.name)}${z.key ? ` <code class="muted">${esc(z.key)}</code>` : ''}</span><span>${U.num(z.count)} lượt ${z.errors ? tag(z.errors + ' lỗi', 't-bad') : ''}</span></div>`).join('') : '<div class="small muted mt-s">Chưa gọi chức năng nào trong 7 ngày.</div>'}</div>`;
      const errHtml = () => `${d.errors24h ? `<div class="aa-call c-warn">⚠ <span>${U.num(d.errors24h)} lượt lỗi trong 24 giờ – bot Điều hành báo IT khi lỗi lặp lại (ngưỡng ở cấu hình Agent:AlertErrorCount).</span></div>` : '<div class="muted small">Không có lỗi 24 giờ qua.</div>'}
        ${(d.listError || []).map(r => `<div class="ac-qa"><b>${esc(dm(r.at))} · ${esc(r.question || 'Lượt qua ' + (CH[r.channel] || 'bot'))}</b><div class="small muted">${esc(r.errorNote || 'Lỗi khi lấy dữ liệu / trả lời')}${(r.listTool || []).length ? ' · ' + esc(r.listTool.join(', ')) : ''}</div></div>`).join('')}`;
      const cfgHtml = () => `<table class="table dc-table ac-cfg"><tbody>${[['Mô hình', d.model], ['Ai được hỏi', d.serves], ['Việc làm', d.purpose], ['Dữ liệu được xem', (d.listData || []).join(', ') || 'Theo quyền người hỏi'], ['Lệnh ghi', d.writes + ' (luôn chờ người xác nhận ở Phê duyệt)'], ['Lịch tự động', (d.listSchedule || []).join(' · ') || 'Không có'], ['Kênh', (d.listChannel || []).join(' · ')]].map(([l, v]) => `<tr><td class="muted" style="width:150px">${esc(l)}</td><td>${esc(v || '–')}</td></tr>`).join('')}</tbody></table><div class="small muted">Chỉ xem – đổi cấu hình agent do IT thực hiện (Sửa Trung tâm Agent).</div>`;
      const paint = () => {
        const tb = (k, l) => `<button type="button" data-dt="${k}" class="${st.tab === k ? 'on' : ''}">${esc(l)}</button>`;
        box.innerHTML = `<div class="ac-dh">${robot(d.color, d.active, 46)}<div style="flex:1;min-width:0"><b style="font-size:18px">${esc(d.name)}</b> ${tag(s[0], s[1])}<div class="small muted ell">Phục vụ: ${esc(d.serves)}${d.lastAt ? ' · lần gần nhất ' + esc(dm(d.lastAt) + (d.lastWho ? ' · ' + d.lastWho : '')) : ''}</div></div>
          ${Store.perm('ai-agents').edit === true && a.configured ? `<label class="ai-switch" title="${d.active ? 'Tắt' : 'Bật'} agent"><input type="checkbox" data-sw ${d.active ? 'checked' : ''}><span>${d.active ? 'Bật' : 'Tắt'}</span></label>` : ''}
          ${d.active ? `<a class="btn sm primary" href="${APP.href('ai-agents')}?tab=chat&agent=${esc(d.code)}" data-close>💬 Chat</a>` : ''}<button type="button" class="btn sm" data-close aria-label="Đóng">✕</button></div>
          <div class="ac-dtabs"><span class="ac-seg">${tb('hist', 'Lịch sử hỏi đáp')}${tb('ov', 'Tình hình')}${tb('err', 'Lỗi & cảnh báo' + (d.errors24h ? ' (' + d.errors24h + ')' : ''))}${tb('cfg', 'Cấu hình')}</span></div>
          <div class="ac-db">${st.tab === 'hist' ? histHtml() : st.tab === 'ov' ? ovHtml() : st.tab === 'err' ? errHtml() : cfgHtml()}</div>`;
        const sw = box.querySelector('[data-sw]'); if (sw) sw.onchange = () => toggle(code, sw.checked, () => { close(); cache.agents = null; APP.refresh(); }); // bật / tắt agent – quyền Sửa Trung tâm Agent
        box.querySelectorAll('[data-dt]').forEach(z => z.onclick = () => { st.tab = z.dataset.dt; st.open = null; paint(); if (st.tab === 'hist' && !st.hist) loadHist(); });
        box.querySelectorAll('[data-f]').forEach(z => z.onclick = () => { st.filter = z.dataset.f; st.page = 1; st.open = null; st.hist = null; paint(); loadHist(); });
        box.querySelectorAll('[data-pg]').forEach(z => z.onclick = () => { st.page += +z.dataset.pg; st.open = null; st.hist = null; paint(); loadHist(); });
        const q = box.querySelector('#dwQ'); let qt = null;
        if (q) q.oninput = () => { clearTimeout(qt); qt = setTimeout(() => { st.q = q.value.trim(); st.page = 1; st.open = null; st.typing = true; loadHist(); }, 350); };
        box.querySelectorAll('[data-row]').forEach(z => z.onclick = e => { if (e.target.closest('button,a,details')) return; const i = +z.dataset.row; st.open = st.open === i ? null : i; paint(); });
        box.querySelectorAll('[data-assign]').forEach(z => z.onclick = () => assignQa(z.dataset.assign));
        box.querySelectorAll('[data-conv]').forEach(z => z.onclick = () => {
          const r = st.hist.listRow[+z.dataset.conv]; close();
          if (r.conv && APP.agentConv && APP.agentConv.get(r.conv)) go('chat', { conv: r.conv }); else go('chat', { agent: r.agent, q: r.question || '' });
        });
        if (q && st.typing) { st.typing = false; q.focus(); q.setSelectionRange(q.value.length, q.value.length); } // giữ con trỏ khi đang gõ tìm
      };
      paint();
      if (st.tab === 'hist') loadHist();
    });
  }

  /** Nhóm "Chi phí AI · tháng" + khung chi tiết (D-138 g) – chỉ người có quyền ai-cost; chưa có lượt nào báo chi phí → "Chưa có dữ liệu chi phí". */
  function costPanels(b, d, agents) {
    const tile = b.querySelector('#acCostTile'), box = b.querySelector('#acCost'); if (!tile) return; // AI-26: khung chi tiết bên phải đã bỏ – chỉ còn ô nhóm
    if (!d) { tile.remove(); return; }
    const mm = d.month.slice(5) + '/' + d.month.slice(0, 4), dayPct = d.daysInMonth ? Math.round(d.daysPassed / d.daysInMonth * 1000) / 10 : 0;
    const pct = d.pct == null ? null : d.pct, change = d.prevTotalVnd > 0 ? Math.round((d.totalVnd - d.prevTotalVnd) / d.prevTotalVnd * 100) : null;
    const none = !d.turns;
    const bar = cls => `<div class="ac-bar ${cls || ''}"><div style="width:${Math.min(100, pct || 0)}%"></div>${d.budget ? `<span title="Mốc ngày ${d.daysPassed}/${d.daysInMonth}" style="left:${Math.min(100, dayPct)}%"></span>` : ''}</div>`;
    tile.innerHTML = `<div class="ac-group-h"><h2>Chi phí AI · tháng ${esc(mm)}</h2><span class="small">Chi tiết ›</span></div>${none ? '<div class="muted small">Chưa có dữ liệu chi phí (Hermes chưa báo token)</div>'
      : `<div class="ac-cost-v"><b>${esc(shortMoney(d.totalVnd))}</b><span>${d.budget ? '/ ' + esc(shortMoney(d.budget)) : 'chưa đặt ngân sách'}</span></div>${d.budget ? bar('amber') : ''}<div class="spread small muted"><span>${pct == null ? U.num(d.turns) + ' lượt' : U.num(pct, 1) + ' % ngân sách'}</span><span>${change == null ? '' : (change >= 0 ? '+' : '') + change + ' % so T' + esc(d.prevMonth.slice(5))}</span></div>`}`;
    if (!box) return;
    const name = c => (agents.find(a => a.code === c) || {}).short || c, color = c => (agents.find(a => a.code === c) || {}).color || '#4F6B1F';
    const max = Math.max(1, ...(d.listAgent || []).map(a => a.costVnd));
    box.innerHTML = `<section class="card ac-costd" id="chi-phi"><div class="spread"><h2>Chi phí Trợ lý AI · tháng ${esc(mm)}</h2><span class="small muted">đến ${esc(String(d.daysPassed).padStart(2, '0'))}/${esc(d.month.slice(5))}</span></div>
      ${none ? '<div class="notice info small">Chưa có dữ liệu chi phí – số liệu có khi Hermes báo token / chi phí mỗi lượt (công cụ bao_chi_phi, AI-13).</div>' : `<div class="ac-cost-v big"><b>${esc(money(d.totalVnd))}</b><span>${d.budget ? '/ ngân sách ' + esc(money(d.budget)) : '· chưa đặt ngân sách (Agent:MonthlyBudget)'}</span></div>${d.budget ? bar() : ''}
      <div class="spread small muted"><span>${pct == null ? 'Chưa đặt ngân sách' : 'Đã dùng ' + U.num(pct, 1) + ' %'}</span><span>Mốc thời gian ${U.num(dayPct, 0)} % tháng</span></div>
      <div class="ac-mini"><div><div class="l">Dự báo cuối tháng</div><b>≈ ${esc(shortMoney(d.forecastVnd))}</b></div><div><div class="l">Tháng ${esc(d.prevMonth.slice(5))}</div><b>${esc(shortMoney(d.prevTotalVnd))}</b></div><div><div class="l">Bình quân</div><b>${d.perTurnVnd == null ? '–' : '≈ ' + esc(money(d.perTurnVnd)) + ' / lượt'}</b></div></div>
      <div class="small muted">Theo agent · ${U.num(d.turns)} lượt</div>${d.listAgent.slice(0, 6).map(a => `<div class="ac-cost-r"><span class="ell">${esc(name(a.agent))}</span><span class="ac-cost-t"><span style="width:${Math.round(a.costVnd / max * 100)}%;background:${esc(color(a.agent))}"></span></span><span class="num nowrap">${esc(money(a.costVnd))}</span></div>`).join('')}`}
      ${d.blocked ? `<div class="notice danger small mt">Đang dừng chat AI – đã dùng ${U.num(d.pct, 1)} % ngân sách (ngưỡng ${U.num(d.hardStopPct)} %). Hỏi nhanh, bản tin, job vẫn chạy.</div>` : ""}<div class="small muted ac-foot">Tính từ số token trong nhật ký agent × đơn giá model · cảnh báo khi vượt ${U.num(d.alertPct)} % ngân sách · <a href="${APP.href('ai-agents')}?tab=usage">Xem Sử dụng &amp; chi phí</a></div></section>`;
  }

  function toggle(code, active, after) {
    const run = () => Store.act('Agent/SaveIsActive', { form: { code, active } }).then(r => { if (r.ok) UI.toast(esc(r.res && r.res.responseMessage || 'Đã lưu'), 'ok'); cache.agents = null; after(); });
    if (active) return run();
    UI.modal({
      title: `Tắt agent ${esc(code)}?`, body: '<p>Agent sẽ bị từ chối ngay từ lời gọi công cụ tiếp theo (lịch chạy của agent cũng dừng). Nghiệp vụ lõi và job vẫn chạy bình thường.</p>',
      foot: '<button class="btn" data-close>Hủy</button><button class="btn danger" id="aiOff">Tắt agent</button>',
      onMount: (m, close) => { m.querySelector('#aiOff').onclick = () => { close(); run(); }; m.querySelectorAll('[data-close]').forEach(x => x.addEventListener('click', after)); },
    });
  }

  function detail(el, f, code) {
    el.innerHTML = APP.header(Object.assign({}, f || FN['ai-agents'], { name: 'Trung tâm Agent', grp: 'Điều hành' }), '', { noNote: true, title: 'Chi tiết agent', sub: 'Công cụ, thư mục tri thức, lịch chạy và hoạt động gần đây' }) + `<div id="aiD">${loading}</div>`;
    Store.query('Agent/GetById', { code }).then(x => {
      const box = el.querySelector('#aiD'); if (!box) return;
      if (!x.ok || !x.data) { box.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được agent')}</div>`; return; }
      const d = x.data, a = d.agent;
      box.innerHTML = `<a href="${APP.href('ai-agents')}?tab=overview" class="small">← Trung tâm Agent</a>
        <div class="card mt"><div class="row-flex" style="gap:14px;align-items:center">${robot(a.color, a.active, 56)}<div style="flex:1;min-width:0"><h2 style="margin:0">${esc(a.name)} <span class="muted">(${esc(a.code)})</span></h2>
          <div class="muted">Đợt ${a.wave} · phục vụ ${esc(a.serves)}</div></div>${chip(a.active ? 'Đang bật' : 'Đang tắt', a.active ? 'green' : '')}</div>
          <div class="grid2 mt"><div><div class="muted small">Mục đích</div><div>${esc(a.purpose)}</div></div><div><div class="muted small">Ghi (luôn có người xác nhận)</div><div>${esc(a.writes)}</div></div></div>
          ${a.active ? `<div class="mt"><a class="btn primary" href="${APP.href('ai-agents')}?tab=chat&agent=${esc(a.code)}">Chat với agent</a></div>` : ''}</div>
        ${UI.kpis([UI.kpi('Lời gọi hôm nay', U.num(a.callsToday), `${U.num(a.okToday)} thành công`, 'chart', 'blue'), UI.kpi('Bị từ chối', U.num(a.deniedToday), 'quyền / tắt / giới hạn', 'shield', a.deniedToday ? 'orange' : 'green'),
          UI.kpi('Công cụ', U.num(d.listTool.length), 'quyền theo màn web tương ứng', 'settings', 'blue'), UI.kpi('Lịch chạy', U.num(d.listSchedule.filter(s => s.enabled).length), 'việc theo giờ đang bật', 'history', 'blue')], 'mt')}
        <div class="card mt"><h3>Công cụ được dùng</h3><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Công cụ</th><th>Làm gì</th><th>Quyền theo màn</th></tr></thead><tbody>
          ${d.listTool.map(t => `<tr><td><code>${esc(t.name)}</code>${t.write ? ' ' + chip('ghi', 'orange') : ''}</td><td class="small">${esc(t.description)}</td><td>${t.screenId ? `<code>${esc(t.screenId)}</code>` : '<span class="muted small">theo người hỏi / dữ liệu chung</span>'}</td></tr>`).join('')}</tbody></table></div></div>
        <div class="card mt"><h3>Thư mục tri thức được đọc</h3><div class="row-flex" style="flex-wrap:wrap;gap:6px">${d.listFolder.map(z => chip(z)).join('')}</div><div class="muted small mt">Không bao giờ đọc BOD Bảo mật; phạm vi lọc cứng ở máy chủ (§7.8) và giao với quyền của người hỏi.</div></div>
        <div class="card mt"><h3>Lịch chạy</h3>${schedTable(d.listSchedule, false)}</div>
        ${Store.perm('ai-agent-log').access !== false ? `<div class="card mt"><div class="spread"><h3>Hoạt động gần đây</h3><a class="small" href="${APP.href('ai-agents')}?tab=log&agent=${esc(a.code)}">Xem nhật ký</a></div>${logTable(d.listActivity, false)}</div>` : ''}`;
    });
  }

  // ================= Chat với agent (D-138 f; AI-26 D-153 e, f: theo cuộc trò chuyện, dùng chung với khung trợ lý nổi) =================
  // Cuộc trò chuyện giữ trong phiên trình duyệt (APP.agentConv – modules/ai-assist.js); ⤢ ở khung nổi mở đúng cuộc: #/ai-agents?tab=chat&conv=<id>.
  // AI-25.2 (D-143): kết quả Hỏi nhanh (Agent/RunQuick – KHÔNG qua AI, 0 token) hiện thành thẻ / bảng / danh sách / biểu đồ trong khung chat;
  // "Mở màn" chỉ hiện khi có quyền màn; "Phân tích thêm" gửi kết quả (đã lọc theo quyền) + câu phan_tich sang Chat AI.
  const qNum = v => { const t = String(v == null ? '' : v).replace(/\./g, '').replace(',', '.').replace(/[^\d.-]/g, ''); return t === '' || isNaN(+t) ? null : +t; };
  const qScreen = h => (h || '').replace(/^#\//, '').split('?')[0];
  function quickCard(q, i) {
    const d = q.data || {}, cot = d.cot || [], dong = d.dong || [];
    let body = '';
    if (!dong.length) body = `<div class="small muted">${esc(d.rong || 'Không có dữ liệu.')}</div>`;
    else if (d.kieu === 'tom_tat') body = '';
    else if (d.kieu === 'bieu_do' && cot.length > 1) {
      const num = cot.map((c, k) => k > 0 && dong.some(r => qNum(r[k]) != null) ? k : -1).filter(k => k > 0);
      body = UI.chart({ type: 'line', title: d.tieuDe, labels: dong.map(r => r[0]), series: num.map(k => ({ name: cot[k], values: dong.map(r => qNum(r[k])) })), h: 220 });
    } else if (d.kieu === 'the') body = `<div class="ac-q-cards">${dong.map(r => `<div class="ac-q-card">${cot.map((c, k) => r[k] ? `<div class="spread small"><span class="muted">${esc(c)}</span><b>${esc(r[k])}</b></div>` : '').join('')}</div>`).join('')}</div>`;
    else if (d.kieu === 'danh_sach') body = `<ul class="ac-q-list">${dong.map(r => `<li><b>${esc(r[0] || '')}</b>${r.slice(1).filter(Boolean).length ? ' <span class="muted">· ' + r.slice(1).filter(Boolean).map(esc).join(' · ') + '</span>' : ''}</li>`).join('')}</ul>`;
    else body = `<div class="table-wrap"><table class="table dc-table"><thead><tr>${cot.map(c => `<th>${esc(c)}</th>`).join('')}</tr></thead><tbody>${dong.map(r => `<tr>${r.map(c => `<td>${esc(c)}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`;
    const more = d.tongDong > dong.length ? `<div class="small muted">Hiện ${U.num(dong.length)} / ${U.num(d.tongDong)} dòng</div>` : '';
    const scr = qScreen(d.moMan), open = d.moMan && Store.perm(scr).access !== false ? `<a class="btn sm" href="${esc(d.moMan)}">Mở màn</a>` : '';
    const ai = d.phanTich && q.ai !== false ? `<button type="button" class="btn sm" data-more="${i}">Phân tích thêm</button>` : '';
    return `<div class="ac-msg ac-quick"><div class="spread"><b>${esc(d.tieuDe || q.hoi || '')}</b><span class="ac-chip ok">Hỏi nhanh · không dùng AI</span></div>${d.tomTat ? `<div class="mt-s">${esc(d.tomTat)}</div>` : ''}${body ? `<div class="mt-s">${body}</div>` : ''}${more}${open || ai ? `<div class="row-flex mt-s" style="gap:8px">${open}${ai}</div>` : ''}</div>`;
  }
  const quickText = d => [`Số liệu Hỏi nhanh "${d.tieuDe}"${d.tomTat ? ' – ' + d.tomTat : ''} (${d.tongDong} dòng):`, (d.cot || []).join(' | '), ...(d.dong || []).slice(0, 30).map(r => r.join(' | '))].join('\n');
  function chat(el, f, p) {
    const b = frame(el, f, 'chat');
    Promise.all([chatAgents(), quickAll(), APP.hermesStatus ? APP.hermesStatus(true) : Promise.resolve(null)]).then(([list, quick, hs]) => {
      if (!b.isConnected) return;
      if (!list.length) { b.innerHTML = '<div class="notice warn">Không tải được danh sách agent.</div>'; return; }
      const C = APP.agentConv, live = list.filter(a => a.state !== 'off');
      const firstLive = code => list.find(a => a.code === String(code || '').toUpperCase() && a.state !== 'off');
      let conv = p.conv ? C.get(p.conv) : null;
      if (p.conv && !conv) UI.toast('Cuộc trò chuyện đã hết trong phiên trình duyệt này – mở cuộc mới', 'warn');
      let cur = conv ? conv.agent : (firstLive(p.agent) || live[0] || list[0]).code;
      if (!conv) conv = (p.agent && p.q ? null : C.latest(cur)) || C.create(cur);
      let convId = conv.id, ask = null, waiting = false;
      const pick = code => { cur = code; const c = C.latest(code) || C.create(code); convId = c.id; ask = null; draw(); };
      const runQuick = (q, nhap) => {
        const id = convId;
        C.push(id, { role: 'user', content: q.hoi + (nhap && Object.values(nhap).some(Boolean) ? ' – ' + Object.values(nhap).filter(Boolean).join(', ') : '') });
        ask = null; waiting = true; draw();
        Store.act('Agent/RunQuick', { json: { id: q.id, nhap: nhap || {} }, quiet: true }).then(r => {
          C.push(id, r.ok ? { role: 'quick', hoi: q.hoi, data: r.data || {} } : { role: 'assistant', err: true, content: '⚠ ' + (r.message || 'Không chạy được câu hỏi nhanh') });
          waiting = false; if (b.isConnected && convId === id) draw();
        });
      };
      const sendAi = (text, shown, mode) => {
        if (!text || waiting || APP.aiOff(hs, cur)) return;
        if (APP.voiceStop) APP.voiceStop();
        const id = convId; waiting = true;
        const pr = APP.agentSend(id, text, { channel: 'WEB', shown, inputMode: mode }); draw();
        pr.then(() => { waiting = false; if (b.isConnected && convId === id) draw(); });
      };
      const isToday = at => String(at || '').slice(0, 10) === U.iso(new Date());
      const draw = () => {
        const c = C.get(convId) || C.create(cur); convId = c.id; cur = c.agent;
        const a = list.find(z => z.code === cur) || list[0], h = c.msgs || [], qs = quick.filter(q => q.agent === cur);
        // KH-TEST-1.1 (D-199 c – T3): Hermes tắt / không kết nối được → báo rõ, tắt ô hỏi tự do; Hỏi nhanh vẫn chạy (không cần AI).
        const off = APP.aiOff ? APP.aiOff(hs, cur) : null, isIt = Store.perm('ai-agents').edit !== false;
        const convs = C.all().filter(z => (z.msgs || []).length), today = convs.filter(z => isToday(z.at)), older = convs.filter(z => !isToday(z.at));
        const ag = code => list.find(z => z.code === code) || { color: '#4F6B1F', short: code, name: code };
        const convRow = z => `<button type="button" class="ac-ag ${z.id === convId ? 'on' : ''}" data-cv="${esc(z.id)}">${robot(ag(z.agent).color, true, 30, true)}<span class="ac-row-t"><b class="ell">${esc(ag(z.agent).short)}</b><span class="small muted ell">${esc(z.title || 'Cuộc trò chuyện mới')}</span></span></button>`;
        const msgHtml = (m, i) => m.role === 'quick' ? quickCard(m, i) : m.role === 'user' ? (APP.agentMe ? APP.agentMe(m, 'ac-msg me') : `<div class="ac-msg me">${esc(m.content)}</div>`) : APP.agentAnswer(m, { name: a.short || a.name, color: a.color });
        b.innerHTML = `<div class="ac-chat"><aside class="card ac-chat-list"><div class="ac-chat-lh"><button type="button" class="btn primary sm" id="acNew" style="width:100%;justify-content:center">+ Cuộc trò chuyện mới</button></div>
          ${today.length ? `<div class="ac-chat-sec">HÔM NAY</div>${today.map(convRow).join('')}` : ''}${older.length ? `<div class="ac-chat-sec">TRƯỚC ĐÓ</div>${older.map(convRow).join('')}` : ''}
          <div class="ac-chat-sec">AGENT</div><div class="ac-chat-ag">${list.map(z => `<button type="button" class="ac-ag ${z.code === cur && !convs.some(v => v.id === convId) ? 'on' : ''} ${z.state === 'off' ? 'off' : ''}" data-ag="${esc(z.code)}" ${z.state === 'off' ? 'disabled title="Agent chưa bật"' : ''}>${robot(z.color, z.state !== 'off', 30, true)}<span class="ac-row-t"><b class="ell">${esc(z.short)}</b><span class="small muted ell">${esc(z.state === 'off' ? `Đợt ${z.wave} – chưa bật` : z.serves)}</span></span><i class="ac-dot ${esc(z.state)}"></i></button>`).join('')}</div></aside>
          <section class="card ac-chat-main"><div class="ac-chat-h">${robot(a.color, a.state !== 'off', 34, true)}<div style="min-width:0;flex:1"><b class="ell" style="display:block">${esc(a.name)}</b><span class="small muted ell" style="display:block">Mở từ nút 💬 Chat / ⤢ Mở rộng · lịch sử giữ nguyên trong phiên</span></div>${APP.voiceSpeakBtn ? APP.voiceSpeakBtn('acSpk') : ''}${off ? '<span class="ac-chip warn">Trợ lý AI: chưa sẵn sàng</span>' : '<span class="ac-chip ok">Chỉ đọc · ghi qua Phê duyệt</span>'}</div>
            ${off ? `<div class="notice warn ac-aioff">${esc(off)}. Các nút Hỏi nhanh bên dưới vẫn dùng được (không cần AI). ${isIt ? '<b>Quản trị:</b> bật Trợ lý AI trên máy chủ theo hướng dẫn triển khai (mục Trợ lý AI), rồi kiểm lại ở tab Tổng quan.' : 'Liên hệ quản trị hệ thống để bật.'}${hs && hs.checkedAt ? ` <span class="small muted">Kiểm lúc ${esc(U.dt(hs.checkedAt))}.</span>` : ''}</div>` : ''}
            <div class="ac-msgs" id="acMsgs">${h.length ? h.map(msgHtml).join('') : `<div class="muted small ac-empty">Bấm một câu <b>Hỏi nhanh</b> bên dưới để xem số liệu ngay (không dùng AI), hoặc hỏi ${esc(a.short)} bằng lời. Câu trả lời ghi nguồn; đề xuất ghi (nếu có) chờ người có quyền xác nhận ở Phê duyệt › Lệnh của agent.</div>`}${waiting ? '<div class="aa-ans as-typing"><span></span><span></span><span></span></div>' : ''}</div>
            ${qs.length ? `<div class="ac-asks" aria-label="Hỏi nhanh – không dùng AI">${qs.map(q => `<button type="button" data-qk="${esc(q.id)}" title="Hỏi nhanh · không dùng AI" class="${ask && ask.id === q.id ? 'on' : ''}">${esc(q.hoi)}</button>`).join('')}</div>` : ''}
            ${ask ? `<form class="ac-qin" id="acQin"><span class="small"><b>${esc(ask.hoi)}</b></span>${Object.entries(ask.nhap).map(([k, l]) => `<input class="input" name="${esc(k)}" placeholder="${esc(l)}" aria-label="${esc(l)}" maxlength="100" required>`).join('')}<button class="btn primary sm" type="submit">Xem</button><button class="btn sm" type="button" id="acQx">Bỏ</button></form>` : ''}
            <form class="ac-input" id="acForm"><textarea class="input" id="acText" rows="1" maxlength="2000" ${off ? 'disabled' : ''} placeholder="${off ? 'Ô hỏi tự do tắt khi Trợ lý AI chưa bật' : `Hỏi ${esc(a.short)}… (Enter gửi, Shift+Enter xuống dòng)`}" aria-label="Câu hỏi"></textarea><button class="btn primary" type="submit" ${waiting || off ? 'disabled' : ''}>Gửi</button></form></section></div>`;
        const msgs = b.querySelector('#acMsgs'); msgs.scrollTop = msgs.scrollHeight;
        b.querySelector('#acNew').onclick = () => { convId = C.create(cur).id; ask = null; draw(); };
        b.querySelectorAll('[data-cv]').forEach(x => x.onclick = () => { convId = x.dataset.cv; ask = null; draw(); });
        b.querySelectorAll('[data-ag]').forEach(x => x.onclick = () => pick(x.dataset.ag));
        const ta = b.querySelector('#acText');
        if (p.q && cur === (firstLive(p.agent) || {}).code) { ta.value = p.q; p.q = ''; }
        ta.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); b.querySelector('#acForm').requestSubmit(); } };
        b.querySelectorAll('[data-qk]').forEach(x => x.onclick = () => {
          const q = qs.find(z => z.id === x.dataset.qk); if (!q) return;
          if (Object.keys(q.nhap || {}).length) { ask = q; draw(); const i = b.querySelector('#acQin input'); if (i) i.focus(); } else runQuick(q);
        });
        const qin = b.querySelector('#acQin');
        if (qin) { qin.onsubmit = e => { e.preventDefault(); runQuick(ask, Object.fromEntries([...qin.querySelectorAll('input')].map(i => [i.name, i.value.trim()]))); }; b.querySelector('#acQx').onclick = () => { ask = null; draw(); }; }
        if (off) b.querySelectorAll('[data-more]').forEach(x => { x.disabled = true; x.title = 'Cần Trợ lý AI – chưa sẵn sàng'; });
        b.querySelectorAll('[data-more]').forEach(x => x.onclick = () => {
          const m = h[+x.dataset.more]; if (!m || !m.data) return;
          sendAi(`${m.data.phanTich}\n\n${quickText(m.data)}`, 'Phân tích thêm: ' + (m.data.tieuDe || m.hoi));
        });
        APP.agentWire(msgs, { onFollow: t => sendAi(t), find: corr => h.find(m => m.corr === corr), onVote: (corr, vote) => { C.patch(convId, corr, { vote }); draw(); } });
        const fm = b.querySelector('#acForm');
        const vc = APP.voiceBind ? APP.voiceBind({ key: 'chat', form: fm, ta, onAuto: () => fm.requestSubmit() }) : null;
        fm.onsubmit = e => { e.preventDefault(); const text = ta.value.trim(); if (text && !waiting) sendAi(text, undefined, vc && vc.take() ? 'VOICE' : null); };
        if (APP.voiceSpeakWire) APP.voiceSpeakWire(b, 'acSpk', () => { if (b.isConnected) draw(); });
        if (APP.voiceDecorate) APP.voiceDecorate(msgs);
        if (!('ontouchstart' in window) && !ask) ta.focus();
      };
      draw();
      // Thẻ agent ở Tổng quan: #/ai-agents?tab=chat&agent=..&quick=<id> → chạy luôn câu nhanh (1 lần).
      if (p.quick) { const q = quick.find(z => z.id === p.quick && z.agent === cur); p.quick = ''; if (q) { if (Object.keys(q.nhap || {}).length) { ask = q; draw(); } else runQuick(q); } }
    });
  }

  // ================= Giao việc (D-138 d) =================
  const tk = { f: 'all', mine: false };
  const SEV = { HOT: ['Cần xử lý ngay', 'hot'], WARN: ['Cần chú ý', 'warn'] };
  function tasks(el, f) {
    const b = frame(el, f, 'tasks', `<button class="btn" id="acRefresh">${I('refresh')} Làm mới</button>`);
    el.querySelector('#acRefresh').onclick = () => { cache.board = null; APP.refresh(); };
    const canEdit = Store.perm('ai-tasks').edit === true;
    loadBoard(true).then(d => {
      if (!b.isConnected) return;
      if (!d) { b.innerHTML = '<div class="notice warn">Không tải được việc.</div>'; return; }
      const all = d.listTask || [], open = all.filter(t => t.status === 'OPEN');
      const paint = () => {
        const pass = t => (tk.f === 'all' ? t.status === 'OPEN' : tk.f === 'done' ? t.status !== 'OPEN' : t.status === 'OPEN' && SEV[t.severity][1] === tk.f) && (!tk.mine || t.mine);
        const F = [['hot', 'Cần xử lý ngay', open.filter(t => t.severity === 'HOT').length], ['warn', 'Cần chú ý', open.filter(t => t.severity !== 'HOT').length], ['all', 'Đang mở', open.length], ['done', 'Đã xử lý hôm nay', all.length - open.length]];
        const rows = all.filter(pass);
        b.innerHTML = `<div class="ac-filters">${F.map(([k, l, n]) => `<button class="ac-fchip ${k} ${tk.f === k ? 'on' : ''}" data-f="${k}" aria-pressed="${tk.f === k}"><i></i>${esc(l)} <b>${n}</b></button>`).join('')}<span class="grow"></span><label class="small row-flex" style="gap:6px"><input type="checkbox" id="tkMine" ${tk.mine ? 'checked' : ''}> Chỉ việc tôi phụ trách</label></div>
          <div class="ac-tasks"><div class="ac-tlist">${rows.length ? rows.map(t => card(t, canEdit)).join('') : `<div class="card panel empty">${tk.f === 'done' ? 'Chưa có việc nào đóng hôm nay.' : 'Không có việc đang mở trong phạm vi quyền của anh / chị.'}</div>`}</div>
            <aside class="ac-taside">${d.approvalsPending ? `<a class="card ac-apr" href="#/wf-inbox"><b>${U.num(d.approvalsPending)} yêu cầu chờ anh / chị duyệt</b><span class="small">Duyệt ở màn Phê duyệt ›</span></a>` : ''}
              <section class="card"><h3>Theo bộ phận</h3>${(d.listDept || []).length ? d.listDept.map(x => `<div class="spread small ac-dept"><span>${esc(x.dept)}</span><b>${x.count}</b></div>`).join('') : '<div class="small muted">Không có việc mở.</div>'}</section>
              <section class="card"><h3>Cách việc được tạo</h3><div class="small">Agent nhận sự kiện (lô cận hạn, thiếu nguyên liệu, nhiệt độ, phản ánh…) và bước luồng liên phòng bị kẹt, viết việc nên làm, gán phụ trách theo vai trò. <b>Việc tự đóng khi nguồn đã xử lý</b>; bấm "Đã xử lý" để ghi chú lại – ghi chú lưu vào kho tri thức (98 Công việc).</div></section></aside></div>`;
        b.querySelectorAll('[data-f]').forEach(x => x.onclick = () => { tk.f = x.dataset.f; paint(); });
        b.querySelector('#tkMine').onchange = e => { tk.mine = e.target.checked; paint(); };
        b.querySelectorAll('[data-done]').forEach(x => x.onclick = () => UI.confirm('Ghi nhận đã xử lý việc này?', note => Store.act('Agent/CloseTask', { json: { key: x.dataset.done, note } }).then(r => {
          if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); cache.board = null; APP.refresh(); }
        }), { input: 'Ghi chú (đã làm gì – tùy chọn)', ok: 'Đã xử lý' }));
      };
      paint();
    });
  }
  function card(t, canEdit) {
    const s = SEV[t.severity] || SEV.WARN, done = t.status !== 'OPEN';
    return `<article class="card ac-task ${done ? 't-done' : 't-' + s[1]}"><div class="ac-task-h"><i class="ac-sev ${done ? 'ok' : s[1]}"></i><div class="ac-row-t"><div><b>${esc(t.title)}</b> ${done ? `<span class="ac-chip ok">${t.status === 'AUTO' ? 'Tự đóng' : 'Đã xử lý'}</span>` : `<span class="ac-chip ${s[1]}">${esc(s[0])}</span>${t.workStatus === 'DOING' ? ' <span class="ac-chip ok">Đang làm</span>' : t.workStatus === 'NEW' ? ' <span class="ac-chip">Mới</span>' : ''}`}${t.taskNo ? ` <span class="small muted">${esc(t.taskNo)}</span>` : ''}</div>${t.detail ? `<div class="small muted">${esc(t.detail)}</div>` : ''}</div><span class="ac-agent">${esc(t.agent)}</span></div>
      ${!done && t.listTodo.length ? `<div class="ac-todo"><div class="small muted">Việc nên làm (agent đề xuất)</div>${t.listTodo.map(x => `<div>• ${esc(x)}</div>`).join('')}</div>` : ''}
      <div class="ac-meta small">${t.sourceName ? `<span>Nguồn: <b>${esc(t.sourceName)}</b></span>` : ''}${t.owner ? `<span>Phụ trách: <b>${esc(t.owner)}</b></span>` : ''}${t.due && !done ? `<span>Hạn: <b class="${t.severity === 'HOT' ? 'txt-red' : ''}">${esc(t.due)}</b></span>` : ''}${t.closeWhen ? `<span>Tự đóng khi: ${esc(t.closeWhen)}</span>` : ''}
        ${done ? `<span>Đóng lúc ${esc(hm(t.closedAt))}${t.closedBy ? ' · ' + esc(t.closedBy) : ''}${t.note ? ' · ' + esc(t.note) : ''}</span>` : t.openedAt ? `<span>Mở lúc ${esc(hm(t.openedAt))}</span>` : ''}</div>
      ${done ? '' : `<div class="ac-task-a">${t.route ? `<a class="btn sm" href="${esc(t.route)}">Mở chứng từ ↗</a>` : ''}${t.taskId ? `<a class="btn sm" href="${APP.href('wf-task?id=' + t.taskId)}">Xem việc</a>` : ''}<a class="btn sm" href="${APP.href('ai-agents')}?tab=chat&agent=${esc(t.agent)}&q=${encodeURIComponent(t.title)}">Hỏi agent</a>${canEdit ? `<button class="btn sm primary" data-done="${esc(t.key)}">Đã xử lý</button>` : ''}</div>`}</article>`;
  }

  // ================= Luồng liên phòng (D-138 e) =================
  const FL = { OK: ['Đạt', 'ok'], RUN: ['Đang chạy', 'run'], WARN: ['Cần chú ý', 'warn'], BAD: ['Có vấn đề', 'hot'], WAIT: ['Chờ dữ liệu', 'off'] };
  const fl = { day: null, cur: 1 };
  const DOW = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
  function flow(el, f, p) {
    if (p.date) fl.day = p.date; if (!fl.day) fl.day = TODAY();
    const dd = new Date(fl.day + 'T00:00:00');
    const b = frame(el, f, 'flow', `<div class="ac-date"><button class="btn" data-dd="-1" aria-label="Ngày trước">‹</button><span>${DOW[dd.getDay()]}, ${esc(U.date(fl.day))}</span><button class="btn" data-dd="1" aria-label="Ngày sau">›</button>${fl.day !== TODAY() ? '<button class="btn sm" data-dd="0">Hôm nay</button>' : ''}</div>`);
    el.querySelectorAll('[data-dd]').forEach(x => x.onclick = () => { fl.day = x.dataset.dd === '0' ? TODAY() : U.addDays(fl.day, +x.dataset.dd); APP.refresh(); });
    Store.query('Agent/GetFlowDay', { date: fl.day }).then(x => {
      if (!b.isConnected) return;
      if (!x.ok || !x.data) { b.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được luồng')}</div>`; return; }
      const d = x.data, steps = d.listStep || [];
      const paint = () => {
        const s = steps.find(z => z.no === fl.cur) || steps[0], st = FL[s.status] || FL.WAIT;
        b.innerHTML = `<div class="ac-legend">${['OK', 'RUN', 'WARN', 'BAD', 'WAIT'].map(k => `<span><i class="ac-sev ${FL[k][1]}"></i>${esc(FL[k][0])} <b>${steps.filter(z => z.status === k).length}</b></span>`).join('')}<span class="grow"></span><span class="small muted">Cập nhật ${esc(hm(d.generatedAt))}</span></div>
          <div class="ac-flow"><div class="ac-steps">${steps.map(z => `<button class="ac-step ${z.no === fl.cur ? 'on' : ''} ${(FL[z.status] || FL.WAIT)[1]}" data-step="${z.no}"><span class="spread"><span class="small muted">Bước ${z.no}</span><span class="ac-chip ${(FL[z.status] || FL.WAIT)[1]}">${esc((FL[z.status] || FL.WAIT)[0])}</span></span><b>${esc(z.name)}</b><span class="small muted ell">${esc(z.dept)} · agent ${esc(z.agentName)}</span><span class="ac-step-n ${(FL[z.status] || FL.WAIT)[1]}">${esc(z.note)}</span></button>`).join('')}</div>
            <aside class="card ac-fdet"><div class="spread" style="align-items:flex-start"><div><div class="small muted">Bước ${s.no} · ${esc(s.dept)}</div><b style="font-size:17px">${esc(s.name)}</b></div><span class="ac-chip ${st[1]}">${esc(st[0])}</span></div>
              <div class="ac-step-n ${st[1]}">${esc(s.note)}</div><div class="small muted">Chuỗi xử lý</div>
              <div class="ac-chain">${s.listChain.map(c => `<div><span class="small muted nowrap">${esc(c.at ? hm(c.at) : '—')}</span><i class="ac-sev ${c.status === 'OK' ? 'ok' : c.status === 'FAIL' ? 'hot' : c.status === 'WAIT' ? 'warn' : 'run'}"></i><span><b>${esc(c.kind)}</b> · <span class="small">${esc(c.text)}</span></span></div>`).join('')}</div>
              <div class="row-flex" style="gap:8px;flex-wrap:wrap">${s.canOpen ? `<a class="btn" href="${APP.href(esc(s.screen))}">Mở màn ${esc(s.screenName)} ↗</a>` : ''}<a class="btn" href="${APP.href('ai-agents')}?tab=chat&agent=${esc(s.agent)}&q=${encodeURIComponent('Bước ' + s.name + ' ngày ' + U.date(fl.day) + ' đang thế nào?')}">Hỏi agent ${esc(s.agentName)}</a>${(s.status === 'BAD' || s.status === 'WARN') && Store.perm('ai-tasks').access !== false ? '<a class="btn primary" href="' + APP.href('ai-agents?tab=tasks') + '">Xem việc đã sinh</a>' : ''}</div></aside></div>`;
        b.querySelectorAll('[data-step]').forEach(z => z.onclick = () => { fl.cur = +z.dataset.step; paint(); if (window.innerWidth < 900) { const det = b.querySelector('.ac-fdet'); if (det) det.scrollIntoView({ behavior: 'smooth', block: 'start' }); } });
      };
      paint();
    });
  }

  // ================= Nhật ký agent =================
  function logTable(rows, showAgent = true) {
    if (!rows || !rows.length) return '<div class="muted small">Chưa có lời gọi nào trong khoảng này.</div>';
    return `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Thời gian</th>${showAgent ? '<th>Agent</th>' : ''}<th>Công cụ</th><th>Người hỏi</th><th>Kết quả</th><th class="num">ms</th><th class="num">Dòng</th><th>Ghi chú</th></tr></thead><tbody>
      ${rows.map(r => { const s = STATUS[r.status] || [r.status || '', '']; return `<tr><td class="nowrap">${esc(when(r.at))}</td>${showAgent ? `<td class="nowrap">${esc(r.agent)}</td>` : ''}<td><code>${esc(r.tool || '')}</code></td>
        <td class="small">${esc(r.askingUserName || (r.onBehalfOf ? 'Telegram ' + r.onBehalfOf : 'theo lịch / không rõ'))}</td><td>${chip(s[0] + (r.httpStatus && r.httpStatus !== 200 ? ' · ' + r.httpStatus : ''), s[1])}</td>
        <td class="num">${r.ms != null ? U.num(r.ms) : ''}</td><td class="num">${r.rows != null ? U.num(r.rows) : ''}</td><td class="small">${esc(r.error || '')}${r.correlationId && /^sched:/.test(r.correlationId) ? ` <span class="muted">(${esc(r.correlationId.split(':')[1])})</span>` : ''}</td></tr>`; }).join('')}</tbody></table></div>`;
  }
  function log(el, f, p) {
    const st = { agent: p.agent || '', status: p.status || '', kenh: p.kenh || '', tool: '', from: U.addDays(TODAY(), -6), to: TODAY(), page: 1, rows: [] };
    const b = frame(el, f, 'log');
    b.innerHTML = `<div class="card"><div class="row-flex" style="gap:8px;flex-wrap:wrap;align-items:flex-end">
          <label class="field" style="min-width:140px"><span>Agent</span><select class="input" id="lgA"><option value="">Mọi agent</option>${['VIVI', 'WH', 'KITCHEN', 'QA', 'KNOW', 'SALES', 'PLAN', 'PROC', 'LOG', 'PKG', 'HR', 'ACC', 'CSKH'].map(c => `<option ${c === st.agent ? 'selected' : ''}>${c}</option>`).join('')}</select></label>
          <label class="field" style="min-width:140px"><span>Kết quả</span><select class="input" id="lgS"><option value="">Mọi kết quả</option>${Object.entries(STATUS).map(([k, v]) => `<option value="${k}" ${k === st.status ? 'selected' : ''}>${v[0]}</option>`).join('')}</select></label>
          <label class="field" style="min-width:130px"><span>Kênh</span><select class="input" id="lgK"><option value="">Mọi kênh</option>${[['telegram', 'Telegram'], ['web', 'Web'], ['lich', 'Theo lịch']].map(([k, v]) => `<option value="${k}" ${k === st.kenh ? 'selected' : ''}>${v}</option>`).join('')}</select></label>
          <label class="field"><span>Công cụ</span><input class="input" id="lgT" placeholder="vd get_ton_kho" style="max-width:170px"></label>
          <label class="field"><span>Từ ngày</span><input type="date" class="input" id="lgF" value="${esc(st.from)}"></label>
          <label class="field"><span>Đến ngày</span><input type="date" class="input" id="lgTo" value="${esc(st.to)}"></label>
          <button class="btn primary" id="lgGo">${I('search')} Lọc</button></div></div>
        <div id="lgK" class="mt"></div><div class="card mt" id="lgB">${loading}</div>`;
    const load = more => {
      if (!more) { st.page = 1; st.rows = []; }
      Store.query('Agent/GetActivity', { agent: st.agent, status: st.status, kenh: st.kenh, tool: st.tool, from: st.from, to: st.to, page: st.page, pageSize: 50 }).then(x => {
        const box = b.querySelector('#lgB'); if (!box) return;
        if (!x.ok || !x.data) { box.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được nhật ký')}</div>`; return; }
        const d = x.data; st.rows = st.rows.concat(d.listRow || []);
        b.querySelector('#lgK').innerHTML = UI.kpis([UI.kpi('Lời gọi', U.num(d.total), 'trong khoảng đã lọc', 'chart', 'blue'), UI.kpi('Thành công', U.num(d.ok), '', 'check', 'green'),
          UI.kpi('Bị từ chối', U.num(d.denied), 'quyền / khóa / tắt / giới hạn', 'shield', d.denied ? 'orange' : 'green'), UI.kpi('Lỗi', U.num(d.failed), '', 'alert', d.failed ? 'red' : 'green')]);
        box.innerHTML = logTable(st.rows) + (st.rows.length < d.total ? `<div class="mt"><button class="btn sm" id="lgMore">Xem thêm (${U.num(d.total - st.rows.length)})</button></div>` : '');
        const m = box.querySelector('#lgMore'); if (m) m.onclick = () => { st.page++; load(true); };
      });
    };
    b.querySelector('#lgGo').onclick = () => {
      st.agent = b.querySelector('#lgA').value; st.status = b.querySelector('#lgS').value; st.kenh = b.querySelector('#lgK').value; // AI-23.5 st.tool = b.querySelector('#lgT').value.trim();
      st.from = b.querySelector('#lgF').value; st.to = b.querySelector('#lgTo').value; load(false);
    };
    load(false);
  }

  // ================= Lịch chạy =================
  function schedTable(rows, showAgent = true) {
    if (!rows || !rows.length) return '<div class="muted small">Chưa có lịch.</div>';
    return `<div class="table-wrap"><table class="table dc-table"><thead><tr><th>Giờ</th>${showAgent ? '<th>Agent</th>' : ''}<th>Việc</th><th>Dùng AI</th><th>Công cụ</th><th>Job lõi</th><th>Trạng thái</th><th>Lần chạy gần nhất</th></tr></thead><tbody>
      ${rows.map(s => `<tr class="${s.enabled && (s.agentActive || s.mode !== 'ai') ? '' : 'muted'}"><td class="nowrap"><b>${esc(s.at || s.cron || '')}</b></td>${showAgent ? `<td class="nowrap">${esc(s.agentName || s.agent)}</td>` : ''}
        <td>${esc(s.title || '')}</td>
        <td class="nowrap" title="${esc(s.mode === 'ai' ? 'Hermes chạy theo lịch – tính chi phí AI' : (s.replacedBy || 'Chạy ở Job theo mẫu – 0 token'))}">${s.mode === 'ai' ? chip('Có', 'orange') : chip('Không', 'green')}${s.mode !== 'ai' && s.templateJob ? `<div class="small muted">${esc((UI.JOB_VI && UI.JOB_VI[s.templateJob]) || s.templateJob)}</div>` : ''}</td>
        <td class="small">${(s.listTool || []).map(t => `<code>${esc(t)}</code>`).join(' ')}</td><td class="small">${esc(s.coreJob ? (UI.JOB_VI && UI.JOB_VI[s.coreJob]) || s.coreJob : '–')}</td>
        <td class="nowrap">${!s.enabled ? chip((s.listTool || []).length ? 'Đang tắt' : `Chờ đợt ${s.wave}`) : s.agentActive || s.mode !== 'ai' ? chip('Đang chạy', 'green') : chip('Agent đang tắt', 'orange')}${showAgent && Store.perm('ai-schedule').edit && (s.listTool || []).length ? ` <label class="ai-switch" title="Bật / tắt việc này"><input type="checkbox" data-sched="${esc(s.id)}" ${s.enabled ? 'checked' : ''}></label>` : ''}</td>
        <td class="small">${s.lastRunAt ? esc(when(s.lastRunAt)) + ' ' + chip((STATUS[s.lastRunStatus] || [s.lastRunStatus || ''])[0], (STATUS[s.lastRunStatus] || ['', ''])[1]) : '<span class="muted">chưa chạy</span>'}</td></tr>`).join('')}</tbody></table></div>`;
  }
  function schedule(el, f) {
    const b = frame(el, f, 'schedule');
    Store.query('Agent/GetSchedules').then(x => {
      if (!b.isConnected) return;
      if (!x.ok) { b.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được lịch')}</div>`; return; }
      const list = x.list || [];
      b.innerHTML = `<div class="notice info mb">${I('help')}<div>Việc "Dùng AI: Không" chạy ở Job theo mẫu (0 token, vẫn chạy khi Hermes / agent tắt); chỉ việc cần suy luận ("Dùng AI: Có") chạy trên Hermes. Job lõi (khóa đơn, MRP…) luôn chạy đúng giờ. Người có quyền Sửa Lịch chạy bật / tắt từng việc bằng công tắc ở cột Trạng thái – ghi lại tệp lịch, Hermes đọc lại.</div></div>`
        + `<div class="card">${list.length ? schedTable(list) : `<div class="muted">${esc((x.res && x.res.responseMessage) || 'Chưa có lịch')}</div>`}</div>`;
      b.querySelectorAll('[data-sched]').forEach(cb => cb.onchange = () => Store.act('Agent/SaveSchedule', { form: { id: cb.dataset.sched, enabled: cb.checked } }).then(r => { if (r.ok) UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); APP.refresh(); }));
    });
  }

  // ================= Bot Trợ lý (AI-23.2, D-142) =================
  // Trạng thái bot Telegram Trợ lý (Hermes), link + QR (máy chủ vẽ), chỉ số hôm nay; bật / tắt + tên bot – quyền Sửa Trung tâm Agent.
  // Ai được hỏi = quyền mục "Dùng bot Trợ lý" (ai-bot-tro-ly) ở màn Phân quyền (dưới Trung tâm Agent).
  function bot(el, f) {
    const b = frame(el, f, 'bot');
    const paint = () => Store.query('Agent/GetAssistantBot').then(x => {
      if (!b.isConnected) return;
      if (!x.ok || !x.data) { b.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được bot Trợ lý')}</div>`; return; }
      const d = x.data, on = d.active;
      const tile = (l, v, n, c) => `<div class="ac-kpi"><div class="l">${esc(l)}</div><div class="v" style="${c ? 'color:' + c : ''}">${esc(v)}</div><div class="n">${esc(n || '')}</div></div>`;
      b.innerHTML = `<div class="ac-bot">
        <section class="card ac-bot-main"><div class="row-flex" style="gap:12px;align-items:center;flex-wrap:wrap">${robot('#2F6FC4', on, 52)}<div style="flex:1;min-width:200px"><b style="font-size:16px">${esc(d.botName || 'Delicare Trợ lý')}</b>
            <div class="small muted">${d.username ? `@${esc(d.username)}` : 'Chưa đặt tên bot Telegram'} · token ${d.tokenConfigured ? 'đã cấu hình' : 'chưa cấu hình ở máy chủ này (giữ ở Hermes)'}</div></div>
            ${chip(!d.configured ? 'Chưa có cấu hình' : on ? 'Đang bật' : 'Đang tạm dừng', !d.configured ? '' : on ? 'green' : 'orange')}
            ${d.canEdit && d.configured ? `<label class="ai-switch" title="${on ? 'Tạm dừng' : 'Bật'} bot Trợ lý"><input type="checkbox" id="botOn" ${on ? 'checked' : ''}><span>${on ? 'Bật' : 'Tắt'}</span></label>` : ''}</div>
          <div class="ac-group-g mt">${tile('Câu hỏi hôm nay', U.num(d.asksToday), `${U.num(d.askersToday)} người hỏi`)}${tile('Bị từ chối hôm nay', U.num(d.deniedNotLinked + d.deniedNoRight + d.deniedOff), `chưa liên kết ${d.deniedNotLinked} · thiếu quyền ${d.deniedNoRight} · bot tắt ${d.deniedOff}`, d.deniedNotLinked + d.deniedNoRight + d.deniedOff ? '#8A5A00' : '')}
            ${tile('Người được dùng', U.num(d.allowedUsers), 'quyền "Dùng bot Trợ lý"')}${tile('Trả lời gần nhất', d.lastAnswerAt ? hm(d.lastAnswerAt) : '–', d.lastAnswerAt ? U.date(d.lastAnswerAt) : 'hôm nay chưa có')}</div>
          ${d.canEdit && d.configured ? `<form class="row-flex mt" id="botName" style="gap:8px;align-items:flex-end;flex-wrap:wrap"><label class="field" style="margin:0;min-width:240px"><span>Tên bot Telegram (username)</span><input class="input" name="username" value="${esc(d.username || '')}" placeholder="vd delicare_tro_ly_bot" maxlength="64"></label><button class="btn" type="submit">Lưu tên bot</button></form>` : ''}
          <div class="notice info mt">${I('help')}<div>Tạm dừng: mọi câu hỏi qua Telegram bị từ chối ngay ("Bot Trợ lý đang tạm dừng"); chat trên web và việc theo lịch vẫn chạy. Ai được hỏi: cấp quyền mục "Dùng bot Trợ lý" ở Quản trị › Phân quyền (dưới Trung tâm Agent) – đổi là có hiệu lực ngay.</div></div></section>
        <aside class="card ac-bot-qr"><h3>Mở bot</h3>${d.link ? `<div class="ac-qr">${d.qrSvg || ''}</div><a class="btn primary" href="${esc(d.link)}" target="_blank" rel="noopener">Mở ${esc('@' + d.username)}</a><div class="small muted mt">Quét mã bằng điện thoại. Người dùng liên kết tài khoản 1 lần qua bot Vận hành – dùng chung cho Trợ lý.</div>` : '<div class="small muted">Đặt tên bot Telegram để hiện link + mã QR.</div>'}</aside></div>`;
      const sw = b.querySelector('#botOn');
      if (sw) sw.onchange = () => { const want = sw.checked; sw.checked = !want; UI.confirm(want ? 'Bật bot Trợ lý?' : 'Tạm dừng bot Trợ lý? Câu hỏi qua Telegram sẽ bị từ chối ngay.', () => Store.act('Agent/SaveAssistantBot', { json: { active: want } }).then(r => { if (r.ok) UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); paint(); }), { danger: !want, ok: want ? 'Bật' : 'Tạm dừng' }); };
      const fm = b.querySelector('#botName');
      if (fm) fm.onsubmit = e => { e.preventDefault(); Store.act('Agent/SaveAssistantBot', { json: { username: fm.username.value.trim() } }).then(r => { if (r.ok) { UI.toast('Đã lưu tên bot', 'ok'); paint(); } }); };
    });
    paint();
  }

  // ================= Sử dụng & chi phí (D-138 g – CEO / COO / FIN-IT) =================
  const us = { month: null };
  /** AI-25.7 (D-151 a): khung ngân sách – đang chặn chat AI / nguồn ngân sách / nút Đổi ngân sách (quyền Sửa ai-cost) + lịch sử đổi. */
  function budgetCard(d) {
    const canSet = Store.perm('ai-cost').edit === true;
    const src = d.budget == null ? 'Chưa đặt ngân sách (Agent:MonthlyBudget) – không cảnh báo, không chặn.'
      : d.budgetSource === 'CHANGED' ? `Ngân sách <b>${esc(money(d.budget))}</b> / tháng – đã đổi trên web${d.configBudget ? ' (cấu hình: ' + esc(money(d.configBudget)) + ')' : ''}.`
      : `Ngân sách <b>${esc(money(d.budget))}</b> / tháng – theo cấu hình Agent:MonthlyBudget.`;
    const stop = d.hardStopPct > 0 ? `Cảnh báo từ ${U.num(d.alertPct)} % · chặn chat AI từ ${U.num(d.hardStopPct)} %.` : `Cảnh báo từ ${U.num(d.alertPct)} % · không chặn chat AI (Agent:BudgetHardStopPct = 0).`;
    const hist = (d.listBudgetChange || []).slice(0, 5).map(c => `<li>${esc(U.date(c.at))} · ${c.from != null ? esc(money(c.from)) + ' → ' : ''}<b>${esc(money(c.to))}</b>${c.by ? ' · ' + esc(c.by) : ''}${c.note ? ' · <i>' + esc(c.note) + '</i>' : ''}</li>`).join('');
    return (d.blocked ? `<div class="notice danger" id="usBlocked">${I('shield')}<div><b>Đang dừng chat AI</b>Đã dùng ${U.num(d.pct, 1)} % ngân sách tháng (ngưỡng ${U.num(d.hardStopPct)} %). Người hỏi nhận "Đã dùng hết ngân sách AI tháng này – liên hệ quản trị". Hỏi nhanh, bản tin, việc theo lịch và job vẫn chạy.${canSet ? ' Mở lại: bấm nút «Đổi ngân sách» bên dưới.' : ' Liên hệ CEO / FIN-IT để đổi ngân sách.'}</div></div>` : '')
      + `<div class="card mt ac-budget ac-pad"><div class="row-flex" style="gap:12px;align-items:center;flex-wrap:wrap"><div style="flex:1;min-width:220px"><h3 style="margin:0 0 4px">Ngân sách AI</h3>${d.modelAccess === 'Subscription' ? '<div class="notice info small" id="usSubMode" style="margin:4px 0">' + I('help') + '<div>Máy dev này gọi AI bằng subscription Claude của người dùng máy (cầu nối Agent SDK, Agent:ModelAccess = Subscription) – lượt chat ghi 0 đ. Server test / production dùng khóa API.</div></div>' : ''}<div class="small">${src}</div><div class="small muted">${stop}</div>
        <div class="small muted">Tính theo đơn giá mô hình (Agent:Pricing): ${U.num(d.pricedTurns || 0)} lượt · theo chi phí Hermes báo: ${U.num(d.reportedTurns || 0)} lượt${d.subscriptionTurns ? ' · qua subscription (máy dev, 0 đ): ' + U.num(d.subscriptionTurns) + ' lượt' : ''} · mô hình chat ${esc(d.chatModel || '–')} · theo lịch ${esc(d.scheduleModel || '–')}</div></div>
        ${canSet ? '<button class="btn' + (d.blocked ? ' primary' : '') + '" id="usSetBudget">' + I('edit') + ' Đổi ngân sách</button>' : ''}</div>
        ${hist ? '<details class="mt"><summary class="small">Lịch sử đổi ngân sách</summary><ul class="small">' + hist + '</ul></details>' : ''}</div>`;
  }
  function wireBudget(b, d) {
    const btn = b.querySelector('#usSetBudget'); if (!btn) return;
    btn.onclick = () => UI.modal({
      title: 'Đổi ngân sách AI / tháng', size: 'sm', sub: 'Áp dụng ngay (thay Agent:MonthlyBudget) cho tháng này và các tháng sau. Ghi nhật ký thay đổi.',
      body: `<label class="field"><span>Ngân sách (đ / tháng)</span><input type="number" class="input" id="usBud" min="1" step="100000" value="${d.budget || ''}"></label>
        <div class="small muted">Đã dùng tháng này: <b>${esc(money(d.totalVnd || 0))}</b>${d.hardStopPct > 0 ? ' · chặn khi ≥ ' + U.num(d.hardStopPct) + ' % ngân sách' : ''}</div>
        <label class="field mt"><span>Lý do</span><input class="input" id="usNote" maxlength="300" placeholder="Vd. tháng cao điểm, mở thêm agent"></label>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="usSave">Lưu</button>',
      onMount: (m, close) => { m.querySelector('#usSave').onclick = () => {
        const budget = Number(m.querySelector('#usBud').value), note = m.querySelector('#usNote').value.trim();
        if (!(budget > 0)) return UI.toast('Nhập ngân sách lớn hơn 0', 'warn');
        if (note.length < 3) return UI.toast('Nhập lý do (tối thiểu 3 ký tự)', 'warn');
        Store.act('Agent/SetBudget', { json: { budget, note } }).then(r => { if (!r.ok) return; close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã lưu'), 'ok'); APP.refresh(); });
      }; },
    });
  }
  /** AI-25.7 (D-151 b): bảng nhóm chi phí (người hỏi / kênh / mô hình). */
  function groupTable(title, head, list, total) {
    if (!list || !list.length) return '';
    return `<div class="card ac-pad"><h3>${esc(title)}</h3><div class="table-wrap"><table class="table dc-table"><thead><tr><th>${esc(head)}</th><th class="num">Lượt</th><th class="num">Token</th><th class="num">Chi phí (đ)</th><th class="num">%</th></tr></thead><tbody>`
      + list.map(g => `<tr><td>${esc(g.name)}</td><td class="num">${U.num(g.turns)}</td><td class="num">${U.num(g.tokensIn + g.tokensOut)}</td><td class="num">${U.num(Math.round(g.costVnd))}</td><td class="num">${total ? U.num(g.costVnd / total * 100, 1) : '–'}</td></tr>`).join('')
      + '</tbody></table></div></div>';
  }
  function usage(el, f, p) {
    if (p.month) us.month = p.month; if (!us.month) us.month = TODAY().slice(0, 7);
    const b = frame(el, f, 'usage', `<label class="field" style="margin:0"><span class="sr-only">Tháng</span><input type="month" class="input" id="usM" value="${esc(us.month)}"></label>`);
    el.querySelector('#usM').onchange = e => { if (e.target.value) { us.month = e.target.value; APP.refresh(); } };
    Promise.all([Store.query('Agent/GetCost', { month: us.month }), chatAgents()]).then(([x, agents]) => {
      if (!b.isConnected) return;
      if (!x.ok || !x.data) { b.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được chi phí')}</div>`; return; }
      const d = x.data, mm = d.month.slice(5) + '/' + d.month.slice(0, 4), name = c => (agents.find(a => a.code === c) || {}).short || c;
      // AI-25.2 (D-143): lượt theo nguồn – Hỏi nhanh (không dùng AI, 0 đ) · Chat AI · Theo lịch; ước tiết kiệm = lượt Hỏi nhanh × bình quân 1 lượt Chat AI.
      const src = `<div class="card mt ac-pad"><h3>Theo nguồn · tháng ${esc(mm)}</h3><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Nguồn</th><th class="num">Lượt</th><th class="num">Chi phí (đ)</th></tr></thead><tbody>`
        + [['Hỏi nhanh · không dùng AI', d.quickRuns, 0], ['Chat AI', d.chatTurns, d.chatVnd], ['Theo lịch', d.scheduleTurns, d.scheduleVnd]].map(([l, n, v]) => `<tr><td>${esc(l)}</td><td class="num">${U.num(n || 0)}</td><td class="num">${U.num(Math.round(v || 0))}</td></tr>`).join('')
        + `</tbody></table></div><div class="small muted mt">${d.savedVnd == null ? 'Chưa đủ dữ liệu để ước số tiền tiết kiệm (cần ít nhất 1 lượt AI có báo chi phí).' : `Ước tiết kiệm nhờ Hỏi nhanh: <b>≈ ${esc(money(d.savedVnd))}</b> (${U.num(d.quickRuns || 0)} lượt × bình quân 1 lượt Chat AI).`}</div></div>`;
      if (!d.turns) { b.innerHTML = budgetCard(d) + (d.quickRuns ? src : '') + `<div class="card panel empty">${I('chart')}<h2 class="mt">Chưa có dữ liệu chi phí tháng ${esc(mm)}</h2><p class="muted">Số liệu có khi Hermes báo token / chi phí mỗi lượt trả lời (công cụ bao_chi_phi – AI-13). Ngân sách: ${d.budget ? esc(money(d.budget)) : 'chưa đặt (Agent:MonthlyBudget)'}.</p></div>`; wireBudget(b, d); return; }
      const color = d.pct == null ? 'blue' : d.pct >= 100 ? 'red' : d.pct >= d.alertPct ? 'orange' : 'green';
      b.innerHTML = budgetCard(d) + UI.kpis([UI.kpi('Đã dùng', shortMoney(d.totalVnd), d.budget ? 'ngân sách ' + money(d.budget) : 'chưa đặt ngân sách', 'chart', color), UI.kpi('% ngân sách', d.pct == null ? '–' : U.num(d.pct, 1) + ' %', d.blocked ? 'đang dừng chat AI' : `cảnh báo từ ${U.num(d.alertPct)} %`, 'shield', color),
        UI.kpi('Dự báo cuối tháng', shortMoney(d.forecastVnd), 'theo bình quân ngày', 'trend', d.budget && d.forecastVnd > d.budget ? 'red' : 'blue'), UI.kpi('Tháng ' + d.prevMonth.slice(5), shortMoney(d.prevTotalVnd), 'tháng trước', 'history', 'blue'),
        UI.kpi('Bình quân / lượt', d.perTurnVnd == null ? '–' : money(d.perTurnVnd), U.num(d.turns) + ' lượt', 'clock', 'blue'), UI.kpi('Token', U.num((d.tokensIn + d.tokensOut) / 1000, 1) + 'k', 'vào ' + U.num(d.tokensIn / 1000, 1) + 'k · ra ' + U.num(d.tokensOut / 1000, 1) + 'k', 'layers', 'blue')]) + src
        + `<div class="ac-usage mt"><div class="card"><h3>Chi phí theo ngày · tháng ${esc(mm)}</h3>${UI.chart({ type: 'bar', title: 'Chi phí AI theo ngày', unit: 'đ', labels: d.listDay.map(z => String(z.date).slice(8, 10)), fullLabels: d.listDay.map(z => U.date(z.date)), series: [{ name: 'Chi phí (đ)', values: d.listDay.map(z => z.costVnd), role: 'deliver' }], h: 260 })}</div>
          <div class="card"><h3>Theo agent</h3>${UI.chart({ type: 'hbar', title: 'Chi phí theo agent', unit: 'đ', labels: d.listAgent.map(a => name(a.agent)), series: [{ name: 'Chi phí (đ)', values: d.listAgent.map(a => a.costVnd) }], h: Math.max(160, d.listAgent.length * 34) })}</div></div>
        <div class="card mt ac-pad"><h3>Chi tiết theo agent</h3><div class="table-wrap"><table class="table dc-table"><thead><tr><th>Agent</th><th class="num">Lượt</th><th class="num">Token vào</th><th class="num">Token ra</th><th class="num">Chi phí (đ)</th><th class="num">%</th></tr></thead><tbody>
          ${d.listAgent.map(a => `<tr><td>${esc(name(a.agent))}</td><td class="num">${U.num(a.turns)}</td><td class="num">${U.num(a.tokensIn)}</td><td class="num">${U.num(a.tokensOut)}</td><td class="num">${U.num(Math.round(a.costVnd))}</td><td class="num">${d.totalVnd ? U.num(a.costVnd / d.totalVnd * 100, 1) : '–'}</td></tr>`).join('')}</tbody></table></div></div>`
        + `<div class="ac-usage mt">${groupTable('Theo kênh', 'Kênh', d.listChannel, d.totalVnd)}${groupTable('Theo mô hình', 'Mô hình', d.listModel, d.totalVnd)}</div>`
        + `<div class="mt">${groupTable('Theo người hỏi (20 người dùng nhiều nhất)', 'Người hỏi', d.listAsker, d.totalVnd)}</div>`;
      wireBudget(b, d);
    });
  }

  // ================= Kho tri thức =================
  const DOC = { PO: 'scm-po', PR: 'scm-pr', GR: 'scm-gr', PN: 'scm-gr', PX: 'scm-issue', PA: 'log-complaint', ME: 'prod-batch', LO: 'scm-lot', KK: 'scm-stockcount', KH: 'crm-customer', KHB: 'crm-customer', NCC: 'scm-supplier', HD: 'crm-contract', TD: 'menu-menu' };
  const docRx = /\b(PO|PR|GR|PN|PX|PA|ME|LO|KK|KHB|KH|NCC|HD|TD)-[0-9A-Z]{2,}(?:-[0-9A-Z]+)*\b/g;

  /** Markdown → HTML an toàn (thoát trước, dựng sau): tiêu đề, danh sách (lồng 2 cấp), bảng, khối code ```, đường kẻ ---, ảnh nội bộ, đậm / nghiêng / code, [[liên kết]], mã chứng từ → link.
   *  KB-VIEW-1: ảnh chỉ nhận đường dẫn tương đối trong kho (tải qua Knowledge/GetImage có kiểm quyền – APP.knImages); ảnh ngoài / tuyệt đối → chỉ hiện chú thích. */
  function md(src, notes) {
    const inline = s => esc(s)
      .replace(/!\[([^\]]*)\]\(([^)\s]+)\)/g, (m0, alt, url) => /^(https?:|data:|\/\/|\/)/i.test(url) || url.includes('..') ? `<span class="kn-img-miss">[ảnh${alt ? ': ' + alt : ''}]</span>` : `<img class="kn-img" data-kn-img="${url}" alt="${alt}">`)
      .replace(/`([^`]+)`/g, '<code>$1</code>').replace(/\*\*([^*]+)\*\*/g, '<b>$1</b>').replace(/(^|[^*])\*([^*\s][^*]*)\*/g, '$1<i>$2</i>')
      .replace(/\[\[([^\]|#]+)(?:[#|]([^\]]*))?\]\]/g, (m0, target, label) => {
        const t = target.trim(), n = (notes || []).find(x => x.title === t || x.path === t || x.path === t + '.md' || x.path.endsWith('/' + t + '.md') || x.id === t);
        return n ? `<a href="#/knowledge?path=${encodeURIComponent(n.path)}" class="kn-link">${esc(label || t)}</a>` : `<span class="kn-link missing" title="Chưa có ghi chú này">${esc(label || t)}</span>`;
      })
      .replace(docRx, code => { const scr = DOC[code.split('-')[0]]; return scr ? `<a href="#/${scr}?q=${encodeURIComponent(code)}" class="kn-doc" title="Mở chứng từ">${code}</a>` : code; });
    const LIST = /^\s*([-*+]|\d+\.)\s+/, HR = /^\s*(-{3,}|\*{3,}|_{3,})\s*$/, FENCE = /^\s*```/;
    const lines = String(src || '').replace(/\r/g, '').split('\n'); let out = '', i = 0;
    while (i < lines.length) {
      const l = lines[i];
      if (/^\s*$/.test(l)) { i++; continue; }
      if (FENCE.test(l)) { // khối code: giữ nguyên xuống dòng, chỉ thoát HTML
        const code = []; i++;
        while (i < lines.length && !FENCE.test(lines[i])) code.push(lines[i++]);
        i++; out += `<pre><code>${esc(code.join('\n'))}</code></pre>`; continue;
      }
      if (HR.test(l)) { out += '<hr>'; i++; continue; }
      let m = l.match(/^(#{1,4})\s+(.*)$/);
      if (m) { const h = Math.min(6, m[1].length + 1); out += `<h${h}>${inline(m[2])}</h${h}>`; i++; continue; }
      if (/^\|/.test(l)) {
        const rows = []; while (i < lines.length && /^\|/.test(lines[i])) rows.push(lines[i++]);
        const cells = r => r.replace(/^\||\|$/g, '').split('|').map(c => c.trim());
        const body = rows.filter((r, k) => !(k === 1 && /^\|[\s:|-]+\|?$/.test(r)));
        out += `<div class="table-wrap"><table class="table dc-table"><thead><tr>${cells(body[0]).map(c => `<th>${inline(c)}</th>`).join('')}</tr></thead><tbody>${body.slice(1).map(r => `<tr>${cells(r).map(c => `<td>${inline(c)}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`;
        continue;
      }
      if (LIST.test(l)) { // danh sách – lồng theo thụt đầu dòng (2 cấp; sâu hơn gộp vào cấp 2)
        const ind = x => x.match(/^\s*/)[0].length, tag = x => (/^\s*\d+\./.test(x) ? 'ol' : 'ul'), text = x => inline(x.replace(LIST, ''));
        const block = [lines[i++]]; // gạch đầu dòng ↔ đánh số ở cùng cấp → danh sách mới
        while (i < lines.length && LIST.test(lines[i]) && !(ind(lines[i]) <= ind(block[0]) && tag(lines[i]) !== tag(block[0]))) block.push(lines[i++]);
        const base = ind(block[0]); let html = `<${tag(block[0])}>`, open = false, sub = null;
        for (const x of block) {
          if (open && ind(x) >= base + 2) { if (!sub) { sub = tag(x); html += `<${sub}>`; } html += `<li>${text(x)}</li>`; continue; }
          if (sub) { html += `</${sub}>`; sub = null; }
          if (open) html += '</li>';
          html += `<li>${text(x)}`; open = true;
        }
        if (sub) html += `</${sub}>`;
        out += html + (open ? '</li>' : '') + `</${tag(block[0])}>`; continue;
      }
      if (/^>\s?/.test(l)) { const q = []; while (i < lines.length && /^>\s?/.test(lines[i])) q.push(lines[i++].replace(/^>\s?/, '')); out += `<blockquote>${inline(q.join(' '))}</blockquote>`; continue; }
      const para = []; while (i < lines.length && lines[i].trim() && !/^(#{1,4}\s|\||>)/.test(lines[i]) && !LIST.test(lines[i]) && !HR.test(lines[i]) && !FENCE.test(lines[i])) para.push(lines[i++]);
      out += `<p>${inline(para.join(' '))}</p>`;
    }
    return out;
  }
  APP.knowledgeMd = md;
  /** KB-VIEW-1: nạp ảnh nhúng của 1 ghi chú (img[data-kn-img]) qua Knowledge/GetImage – không có quyền / không thấy → chú thích. */
  APP.knImages = (box, notePath) => box.querySelectorAll('img[data-kn-img]').forEach(img => {
    const src = img.getAttribute('data-kn-img'); img.removeAttribute('data-kn-img');
    Store.blob('Knowledge/GetImage', { note: notePath, src }).then(b => {
      if (b) img.src = URL.createObjectURL(b);
      else img.replaceWith(Object.assign(document.createElement('span'), { className: 'kn-img-miss', textContent: '[ảnh' + (img.alt ? ': ' + img.alt : '') + ' – không mở được]' }));
    });
  });

  const TYPE = { sop: 'SOP', 'su-co': 'Sự cố', 'bai-hoc': 'Bài học', 'bao-cao': 'Báo cáo', 'quyet-dinh': 'Quyết định', 'ho-so': 'Hồ sơ', 'nhat-ky': 'Nhật ký', 'huong-dan': 'Hướng dẫn',
    // AI-22.2 (D-141): loại tài liệu gốc (tầng Lưu trữ).
    'cong-van-den': 'Công văn đến', 'cong-van-di': 'Công văn đi', 'bien-ban-hop': 'Biên bản họp', 'hop-dong-kh': 'Hợp đồng khách hàng', 'hop-dong-ncc': 'Hợp đồng NCC',
    'hop-dong-ld': 'Hợp đồng lao động', 'ho-so-nv': 'Hồ sơ nhân viên', 'chung-tu': 'Chứng từ', hdsd: 'Hướng dẫn sử dụng', 'tai-lieu': 'Tài liệu' };
  // Loại gợi ý theo vùng (tải file gốc).
  const AREA_TYPES = { '05': ['cong-van-den', 'cong-van-di'], '15': ['bien-ban-hop', 'bao-cao'], '20-HD': ['hop-dong-kh'], '40-HD': ['hop-dong-ncc'], '60-CT': ['chung-tu'], '70-HS': ['ho-so-nv', 'hop-dong-ld'] };
  const SOPT = ['sop', 'huong-dan', 'quyet-dinh']; // AI-12: loại qua Duyệt SOP (khôi phục – mất khi gộp ai.js ở AI-21)
  const fold = s => String(s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLowerCase();
  const typeName = t => TYPE[fold(t).replace(/\s+/g, '-')] || t || '';

  APP.register('knowledge', (el, f, p) => {
    p = p || {};
    // HDSD-1 (anh 2026-11-29): Hướng dẫn sử dụng là màn riêng – link cũ (thư mục 80-HDSD / ghi chú HDSD) chuyển sang #/user-guide.
    if (/^80-hdsd$/i.test(p.folder || '') || /^80 [^/]*\/Hướng dẫn sử dụng\//.test(p.path || '')) { APP.go('user-guide' + (p.path ? '?path=' + encodeURIComponent(p.path) + (p.anchor ? '&anchor=' + encodeURIComponent(p.anchor) : '') : '')); return; }
    const st = { tree: [], folder: p.folder || '', path: p.path || '', q: p.q || '' };
    el.innerHTML = APP.header(f || FN.knowledge, `<a class="btn" href="#/knowledge?view=my-tasks">${I('check')} Việc tôi được giao</a>`, { noNote: true }) // AI-22.4
      + `<div class="notice info mb">${I('help')}<div>Kho chứa tri thức: cách làm, quy định, bài học, bản chụp báo cáo có ngày. Số liệu hiện tại luôn xem trên màn nghiệp vụ. Ghi chú tự sinh (lõi xuất) chỉ đọc; SOP / quyết định có hiệu lực sau khi duyệt.</div></div>
        <div class="kn-wrap"><aside class="card kn-side"><div class="row-flex mb" style="gap:6px" data-help="kn-search"><input class="input" id="knQ" placeholder="Tìm trong kho (gõ không dấu được)…" value="${esc(st.q)}"><button class="btn" id="knGo" aria-label="Tìm">${I('search')}</button></div><div id="knTree" data-help="kn-tree">${loading}</div></aside>
        <section class="card kn-main" id="knMain">${loading}</section></div>`;
    const allNotes = () => st.tree.flatMap(x => x.listNote || []);
    const main = el.querySelector('#knMain');
    const tree = () => {
      el.querySelector('#knTree').innerHTML = st.tree.length ? st.tree.map(fd => `<div class="kn-folder ${fd.code === st.folder ? 'open' : ''}">
          <button class="kn-fold" data-folder="${esc(fd.code)}">${I('chevron')} ${esc(kfName(fd.name))} <span class="muted small">${U.num(fd.noteCount)}</span></button>
          ${fd.code === st.folder ? `<div class="kn-notes">${(fd.listNote || []).slice(0, 300).map(n => `<a href="#/knowledge?folder=${esc(fd.code)}&path=${encodeURIComponent(n.path)}" class="kn-note ${n.path === st.path ? 'active' : ''}">${esc(n.title)}${n.readOnly ? ' <span class="muted small">· tự sinh</span>' : ''}</a>`).join('') || '<div class="muted small">Chưa có ghi chú</div>'}${fd.noteCount > 300 ? `<div class="muted small">… và ${U.num(fd.noteCount - 300)} ghi chú khác – dùng ô tìm</div>` : ''}</div>` : ''}</div>`).join('')
        : '<div class="muted small">Anh/chị chưa được cấp thư mục nào của kho tri thức.</div>';
      el.querySelectorAll('.kn-fold').forEach(b => b.onclick = () => { st.folder = st.folder === b.dataset.folder ? '' : b.dataset.folder; tree(); if (!st.path) folderView(); });
    };
    const folderView = () => {
      const fd = st.tree.find(x => x.code === st.folder);
      if (fd && fd.code === '80-HDSD' && APP.helpLibrary) { APP.helpLibrary(main); return; } // AI-22.3: thư viện Hướng dẫn sử dụng
      if (fd && (fd.code === '05' || fd.code === '15') && APP.kbRegister) { APP.kbRegister(main, fd); return; } // AI-22.4: sổ công văn / biên bản họp
      if (!fd) { main.innerHTML = `<h2>Kho tri thức</h2><p class="muted">Chọn thư mục bên trái hoặc tìm theo từ khóa.</p>${UI.kpis(st.tree.slice(0, 4).map(x => UI.kpi(x.name, U.num(x.noteCount), x.owner, 'file', 'blue')))}`; return; }
      main.innerHTML = `<div class="spread"><h2 style="margin:0">${esc(kfName(fd.name))}</h2>${fd.canEdit ? `<div class="row-flex" style="gap:6px">${fd.code !== '80-HDSD' ? `<button class="btn sm" id="knUp" data-help="kn-upload">${I('up')} Tải tài liệu lên</button>` : ''}<button class="btn sm" id="knImp">${I('up')} Nhập Word</button><button class="btn primary sm" id="knNew">${I('plus')} Ghi chú mới</button></div>` : ''}</div><div class="muted small">Chủ thư mục: ${esc(fd.owner)} · ${U.num(fd.noteCount)} ghi chú</div>
        <div class="table-wrap mt"><table class="table dc-table"><thead><tr><th>Ghi chú</th><th>Loại</th><th>Trạng thái</th><th>Hiệu lực từ</th><th>Nguồn</th></tr></thead><tbody>
        ${(fd.listNote || []).slice(0, 200).map(n => `<tr><td><a href="#/knowledge?folder=${esc(fd.code)}&path=${encodeURIComponent(n.path)}">${esc(n.title)}</a>${n.needsReview ? ' ' + chip('cần rà soát', 'orange') : ''}</td><td>${esc(typeName(n.type))}</td><td>${esc(n.status || '')}</td><td>${esc(U.date(n.validFrom))}</td><td class="small">${esc(n.source || '')}</td></tr>`).join('')}</tbody></table></div>`;
      const nb = main.querySelector('#knNew'); if (nb) nb.onclick = () => editor(fd, null);
      // AI-22.2 (D-141): tải file gốc (pdf / docx / xlsx / jpg / png) + phiếu mô tả – tên trên máy chủ do hệ thống đặt.
      const ub = main.querySelector('#knUp'); if (ub) ub.onclick = () => {
        const types = AREA_TYPES[fd.code] || ['tai-lieu', 'bao-cao', 'cong-van-den', 'cong-van-di', 'bien-ban-hop'];
        UI.modal({
          title: 'Tải tài liệu lên – ' + esc(kfName(fd.name)), size: 'md', sub: 'PDF, Word, Excel, ảnh JPG / PNG. Tệp gốc chỉ tải lại được qua nút "Tải file gốc" (cần quyền Xuất). Xóa = chuyển Lưu trữ.',
          body: `<label class="field"><span>Tệp</span><input type="file" class="input" id="kuFile" accept=".pdf,.docx,.xlsx,.jpg,.jpeg,.png"></label>
            <div class="grid2"><label class="field"><span>Loại</span><select class="select" id="kuType">${types.map(t => `<option value="${t}">${esc(TYPE[t] || t)}</option>`).join('')}</select></label>
            <label class="field"><span>Số hiệu</span><input class="input" id="kuNo" placeholder="vd 125/CV-DLC, HĐ-2026-014"></label></div>
            <label class="field"><span>Tên / trích yếu</span><input class="input" id="kuTitle"></label>
            <div class="grid2"><label class="field"><span>Ngày văn bản</span><input type="date" class="input" id="kuDay" value="${TODAY()}"></label>
            <label class="field"><span>Hạn lưu giữ (nhắc, không tự xóa)</span><input type="date" class="input" id="kuKeep"></label></div>
            <label class="field"><span>Mã đối tượng (khách / NCC / nhân viên / chứng từ)</span><input class="input" id="kuObj" placeholder="vd KH00012"></label>
            <label class="field"><span>Mô tả / tóm tắt</span><textarea class="input" id="kuSum" rows="3"></textarea></label>`,
          foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="kuGo">Tải lên</button>',
          onMount: (m, close) => m.querySelector('#kuGo').onclick = () => {
            const file = m.querySelector('#kuFile').files[0], v = id => m.querySelector(id).value.trim();
            if (!file) return UI.toast('Chọn tệp', 'warn');
            if (!v('#kuTitle')) return UI.toast('Nhập tên / trích yếu', 'warn');
            const form = new FormData(); form.append('file', file); form.append('folder', fd.code); form.append('type', v('#kuType')); form.append('title', v('#kuTitle'));
            form.append('soHieu', v('#kuNo')); form.append('ngay', v('#kuDay')); form.append('retainUntil', v('#kuKeep')); form.append('doiTuong', v('#kuObj')); form.append('summary', v('#kuSum'));
            Store.act('Knowledge/UploadFile', { json: form }).then(r => { if (!r.ok) return; close(); UI.toast('Đã tải tài liệu lên', 'ok'); APP.go('knowledge?folder=' + fd.code + '&path=' + encodeURIComponent((r.data || {}).path || '')); });
          },
        });
      };
      // AI-12 (D-133): nhập Word .docx → ghi chú Nháp (PDF chưa hỗ trợ – GAP-KB-PDF).
      const ib = main.querySelector('#knImp'); if (ib) ib.onclick = () => UI.modal({
        title: 'Nhập tài liệu Word – ' + esc(fd.name), size: 'sm', sub: 'Tiêu đề, danh sách, bảng, chữ đậm được giữ. Ghi chú vào ở trạng thái Nháp; SOP sửa xong bấm Gửi duyệt.',
        body: '<label class="field"><span>Tệp (.docx, .md, .txt)</span><input type="file" class="input" id="knFile" accept=".docx,.md,.txt"></label><label class="field"><span>Loại</span><select class="select" id="knType"><option value="sop">SOP</option><option value="huong-dan">Hướng dẫn</option><option value="quyet-dinh">Quyết định</option><option value="ho-so">Hồ sơ</option><option value="bai-hoc">Bài học</option></select></label>',
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="knImpGo">Nhập</button>',
        onMount: (m, close) => m.querySelector('#knImpGo').onclick = () => {
          const file = m.querySelector('#knFile').files[0]; if (!file) return UI.toast('Chọn tệp', 'warn');
          const form = new FormData(); form.append('file', file); form.append('folder', fd.code); form.append('type', m.querySelector('#knType').value);
          Store.act('Knowledge/Import', { json: form }).then(r => { if (!r.ok) return; close(); UI.toast(esc((r.res && r.res.responseMessage) || 'Đã nhập'), 'ok'); APP.go('knowledge?folder=' + fd.code + '&path=' + encodeURIComponent((r.data || {}).path || '')); });
        },
      });
    };
    const noteView = () => Store.query('Knowledge/GetNote', { path: st.path }).then(x => {
      if (!main.isConnected) return;
      if (!x.ok || !x.data) { main.innerHTML = `<div class="notice warn">${esc(x.message || 'Không mở được ghi chú')}</div>`; return; }
      const n = x.data;
      main.innerHTML = `<div class="spread"><div style="min-width:0"><div class="muted small kn-path">${esc(n.path)}</div><h2 style="margin:4px 0">${esc(n.title)}</h2></div>
          <div class="row-flex" style="gap:6px">${n.canEdit && SOPT.includes(n.type) && /^nh[aá]p$/i.test(n.status || '') ? `<button class="btn sm orange" id="knSubmit">Gửi duyệt</button>` : ''}${n.canEdit && SOPT.includes(n.type) && /hi[eệ]u l[uự]c/i.test(n.status || '') ? `<button class="btn sm" id="knVer">${I('plus')} Phiên bản mới</button>` : ''}${n.canEdit && !/ch[oờ] duy[eệ]t/i.test(n.status || '') && !(SOPT.includes(n.type) && /hi[eệ]u l[uự]c/i.test(n.status || '')) ? `<button class="btn sm" id="knEdit">${I('edit')} Sửa</button>` : ''}${n.canDownload ? `<button class="btn sm primary" id="knDl">${I('down')} Tải file gốc</button>` : ''}${n.canArchive ? `<button class="btn sm" id="knArc">Lưu trữ</button>` : ''}${n.fileName && n.canEdit ? `<button class="btn sm" id="knAcc">Nhật ký truy cập</button>` : ''}<button class="btn sm" id="knHist">${I('history')} Lịch sử</button></div></div>
        <div class="row-flex mb" style="gap:6px;flex-wrap:wrap">${chip(typeName(n.type))}${chip(n.status || '', /hi[eệ]u l[uự]c/i.test(n.status || '') ? 'green' : '')}${chip('Hiệu lực từ ' + U.date(n.validFrom))}${n.needsReview ? chip('Quá hạn rà soát ' + U.date(n.reviewBy), 'orange') : chip('Rà soát trước ' + U.date(n.reviewBy))}${chip(n.confidentiality || '')}${n.readOnly ? chip('Tự sinh – chỉ đọc', 'blue') : ''}</div>
        ${n.fileName ? `<div class="notice ${n.canDownload ? 'info' : 'warn'} mb">${I('file')}<div><b>Tệp gốc:</b> ${esc(n.fileName)}${n.meta && n.meta.so_hieu ? ' · số hiệu ' + esc(n.meta.so_hieu) : ''}${n.meta && n.meta.retain_until ? ' · lưu giữ đến ' + esc(U.date(n.meta.retain_until)) : ''}${n.canDownload ? '' : ' – cần quyền Xuất của vùng để tải file gốc'}</div></div>` : ''}
        ${n.refs && n.refs.length ? `<div class="small mb">Liên quan: ${md(n.refs.join(', '), allNotes()).replace(/^<p>|<\/p>$/g, '')}</div>` : ''}
        <article class="kn-body">${md(n.body, allNotes())}</article>
        <div class="kn-back mt"><h4>Liên kết ngược</h4>${(n.listBacklink || []).length ? n.listBacklink.map(b => `<a href="#/knowledge?path=${encodeURIComponent(b.path)}" class="kn-link">${esc(b.title)}</a>`).join(' · ') : '<span class="muted small">Chưa có ghi chú nào liên kết tới đây.</span>'}</div>`;
      APP.knImages(main, n.path); // KB-VIEW-1: ảnh nhúng qua API có kiểm quyền
      if (/^hdsd$/i.test(n.type || '') && APP.helpGuidePage) APP.helpGuidePage(main, n); // AI-22.3: Mở màn / In / Hỏi Trợ lý điều hành + mục lục
      const e = main.querySelector('#knEdit'); if (e) e.onclick = () => editor(st.tree.find(t => t.code === n.folder) || { code: n.folder, name: n.folder }, n);
      // AI-12 (D-133): SOP / hướng dẫn / quyết định – Nháp → Gửi duyệt (Phê duyệt › Duyệt SOP); Hiệu lực → Phiên bản mới (bản cũ giữ tới khi bản mới được duyệt, rồi Lưu trữ).
      const sb = main.querySelector('#knSubmit'); if (sb) sb.onclick = () => UI.confirm('Gửi duyệt <b>' + esc(n.title) + '</b>? Sau khi gửi không sửa được cho tới khi duyệt / từ chối.', note => Store.act('Knowledge/SubmitSop', { json: { path: n.path, prevHash: n.hash, note } }).then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã gửi duyệt'), 'ok'); APP.refresh(); } }), { input: 'Ghi chú cho người duyệt', ok: 'Gửi duyệt' });
      const vb = main.querySelector('#knVer'); if (vb) vb.onclick = () => UI.confirm('Tạo phiên bản mới (Nháp) từ bản đang hiệu lực? Bản hiện tại vẫn dùng cho tới khi bản mới được duyệt.', () => Store.act('Knowledge/NewVersion', { json: { path: n.path } }).then(r => { if (r.ok) { UI.toast('Đã tạo phiên bản mới', 'ok'); APP.go('knowledge?path=' + encodeURIComponent((r.data || {}).path || '')); } }), { ok: 'Tạo phiên bản' });
      // AI-22.2: tải file gốc (qua API, kiểm quyền Xuất – vùng hạn chế ghi nhật ký), chuyển Lưu trữ (thay xóa), xem nhật ký truy cập.
      const db = main.querySelector('#knDl'); if (db) db.onclick = () => Store.download('Knowledge/DownloadFile', { path: n.path });
      const ab = main.querySelector('#knArc'); if (ab) ab.onclick = () => UI.confirm('Chuyển <b>' + esc(n.title) + '</b> sang Lưu trữ? Tài liệu không bị xóa, không còn hiện trong kết quả tìm.', () => Store.act('Knowledge/Archive', { json: { path: n.path } }).then(r => { if (r.ok) { UI.toast('Đã chuyển Lưu trữ', 'ok'); APP.refresh(); } }), { ok: 'Lưu trữ' });
      const lb = main.querySelector('#knAcc'); if (lb) lb.onclick = () => Store.query('Knowledge/GetAccessLog', { path: n.path }).then(h => UI.modal({
        title: 'Nhật ký truy cập', sub: esc(n.title),
        body: (h.list || []).length ? `<table class="table dc-table"><thead><tr><th>Lúc</th><th>Thao tác</th><th>Người</th></tr></thead><tbody>${h.list.map(r => `<tr><td class="nowrap">${esc(when(r.at))}</td><td>${esc(r.action || '')}</td><td class="small mono">${esc(r.by || '')}</td></tr>`).join('')}</tbody></table>` : `<p class="muted">${esc(h.message && !h.ok ? h.message : 'Chưa có lần xem / tải nào (chỉ ghi ở vùng hợp đồng, chứng từ, hồ sơ cá nhân, BOD).')}</p>`,
      }));
      main.querySelector('#knHist').onclick = () => Store.query('Knowledge/GetHistory', { path: n.path }).then(h => UI.modal({
        title: 'Lịch sử ghi chú', sub: esc(n.path),
        body: (h.list || []).length ? `<table class="table dc-table"><thead><tr><th>Lúc</th><th>Thao tác</th><th>Chi tiết</th></tr></thead><tbody>${h.list.map(r => { let c = {}; try { c = JSON.parse(r.changes || '{}'); } catch (err) { /* bỏ qua */ } return `<tr><td class="nowrap">${esc(when(r.at))}</td><td>${esc(r.action || '')}</td><td class="small">${esc(c.actor || '')}${c.note ? ' · ' + esc(c.note) : ''}</td></tr>`; }).join('')}</tbody></table>` : '<p class="muted">Chưa có lần lưu nào qua ứng dụng.</p>',
      }));
    });
    const editor = (fd, n) => {
      const today = TODAY(), next = U.addDays(today, 180);
      const tpl = `---\nid: \ntype: huong-dan\nsource: human\nowner: ${fd.owner || ''}\nstatus: nháp\nvalid_from: ${today}\nreview_by: ${next}\nconfidentiality: nội bộ\nrefs: []\n---\n\n# Tiêu đề\n\n`;
      UI.modal({
        title: n ? 'Sửa ghi chú' : 'Ghi chú mới – ' + esc(fd.name), size: 'lg',
        body: `${n ? '' : `<label class="field"><span>Tên tệp (không dấu cũng được)</span><input class="input" id="knName" placeholder="vd SOP nhận hàng lạnh"></label>`}
          <div class="muted small mb">Frontmatter bắt buộc: id, type (sop / su-co / bai-hoc / bao-cao / quyet-dinh / ho-so / nhat-ky / huong-dan), source: human, owner, status (nháp / chờ duyệt / hiệu lực / lưu trữ), valid_from, review_by, confidentiality, refs. Ngưỡng ghi bằng mã cấu hình, vd <code>{{BusinessRules:PurchaseOrderDirectorApprovalAmount}}</code>. Không ghi số điện thoại / CCCD / số tài khoản.</div>
          <textarea class="input kn-edit" id="knText" rows="20">${esc(n ? n.raw || '' : tpl)}</textarea>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="knSave">Lưu</button>',
        onMount: (m, close) => m.querySelector('#knSave').onclick = () => {
          const name = n ? null : (m.querySelector('#knName').value || '').trim();
          if (!n && !name) return UI.toast('Nhập tên tệp', 'warn');
          const path = n ? n.path : `${fd.name}/${name.replace(/[\\/:*?"<>|#^[\]]/g, '-')}.md`;
          Store.act('Knowledge/Save', { json: { path, content: m.querySelector('#knText').value, prevHash: n ? n.hash : null } }).then(r => {
            if (!r.ok) return;
            UI.toast('Đã lưu ghi chú', 'ok'); close(); location.hash = '#/knowledge?folder=' + encodeURIComponent(fd.code) + '&path=' + encodeURIComponent(path);
          });
        },
      });
    };
    const search = () => {
      st.q = el.querySelector('#knQ').value.trim();
      if (!st.q) return UI.toast('Nhập từ khóa', 'warn');
      Store.query('Knowledge/Search', { keyword: st.q, folder: st.folder || '' }).then(x => {
        if (!x.ok) { main.innerHTML = `<div class="notice warn">${esc(x.message || 'Không tìm được')}</div>`; return; }
        const list = x.list || [];
        main.innerHTML = `<h2>Kết quả cho «${esc(st.q)}»</h2>${list.length ? list.map(h => `<div class="kn-hit"><a href="#/knowledge?folder=${esc(h.folder)}&path=${encodeURIComponent(h.path)}"><b>${esc(h.title)}</b></a> <span class="muted small">${esc(h.path)} · ${esc(typeName(h.type))} · hiệu lực ${esc(U.date(h.validFrom))}</span>${h.needsReview ? ' ' + chip('cần rà soát', 'orange') : ''}<div class="small muted mt">${esc(h.snippet)}</div></div>`).join('') : '<p class="muted">Kho chưa có ghi chú phù hợp.</p>'}`;
      });
    };
    el.querySelector('#knGo').onclick = search;
    el.querySelector('#knQ').onkeydown = e => { if (e.key === 'Enter') search(); };
    Store.query('Knowledge/GetTree').then(x => {
      if (!el.isConnected) return;
      if (!x.ok) { el.querySelector('#knTree').innerHTML = `<div class="notice warn">${esc(x.message || 'Không tải được kho')}</div>`; return; }
      st.tree = (x.list || []).filter(fd => fd.code !== '80-HDSD'); // HDSD-1: HDSD ở màn riêng
      if (st.path) { const fd = st.tree.find(t => (t.listNote || []).some(n => n.path === st.path)); if (fd) st.folder = fd.code; }
      tree();
      if (p.view === 'my-tasks' && APP.kbMyTasks) APP.kbMyTasks(main); else if (st.path) noteView(); else if (st.q) search(); else folderView();
    });
  });
})();
