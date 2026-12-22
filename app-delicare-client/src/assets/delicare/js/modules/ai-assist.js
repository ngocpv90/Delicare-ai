/* AI-26 (D-153 e, f, g): dùng chung cho Trung tâm Agent › Chat và khung TRỢ LÝ NỔI trên mọi màn.
 * 1) APP.agentAnswer – vẽ câu trả lời Markdown + khối thẻ AN TOÀN (thoát HTML trước khi dựng – APP.knowledgeMd; không HTML thô / script):
 *    tiêu đề có nhãn kết luận ✅ / ⚠ / ❌, khối ```kpi```, ```callout tip|warn```, ```followups```, ```sources```; chân thẻ: nguồn + giờ, 👍 / 👎 (👎 hỏi lý do – tùy chọn), sao chép.
 *    Chi tiết kỹ thuật (tên công cụ / trường như laborIncluded, mã lượt chat:…) bị bỏ khỏi nội dung; chỉ người có quyền Sửa Trung tâm Agent thấy mục "Chi tiết kỹ thuật".
 * 2) APP.agentConv – cuộc trò chuyện giữ trong phiên trình duyệt (sessionStorage), khung nổi ↔ tab Chat dùng chung (⤢ = #/ai-agents?tab=chat&conv=<id>).
 * 3) Nút robot góc phải dưới (người có quyền "Dùng Trợ lý AI" – ai-bot-tro-ly): sáng khi rê chuột, chấm đỏ = việc cần chú ý (Giao việc);
 *    bấm → khung chat bên phải, agent chọn theo màn (Agent:RouteAgents), "📍 Đang xem", kéo mép trái 420 px ↔ 50 % (nhớ độ rộng), ⤢ / ✕ / Esc;
 *    dưới hộp thoại / ngăn chi tiết (z-index thấp hơn, tự ẩn khi hộp thoại mở) – không che nút Lưu; điện thoại = toàn màn hình.
 * API: Agent/GetAssistantPanel · Agent/Chat · Agent/Feedback. */
(function () {
  const U = UTIL, esc = U.esc;
  const VIVI = 'VIVI';
  const tech = () => Store.perm('ai-agents').edit === true;

  // ================= 1) Câu trả lời dạng thẻ =================
  /** Bỏ chi tiết kỹ thuật: tên công cụ / hàm, tên trường camelCase / snake_case (kèm "= giá trị"), mã lượt chat:…, mcp__… */
  const stripTech = s => String(s || '')
    .replace(/`?mcp__[\w-]+`?/g, '')
    .replace(/\b(?:chat|quick|sched):[0-9a-f]{6,}\b/gi, '')
    .replace(/`([a-z]+(?:_[a-z0-9]+)+|[a-z]+[A-Z]\w*)`(\s*[=:]\s*(?:true|false|null|"[^"]*"|-?\d+(?:[.,]\d+)?))?/g, '')
    .replace(/\b[a-z]+[A-Z][A-Za-z0-9]+\b(\s*[=:]\s*(?:true|false|null|"[^"]*"|-?\d+(?:[.,]\d+)?))?/g, '')
    .replace(/\b[a-z]{2,}(?:_[a-z0-9]{2,})+\b/g, '')
    .replace(/\(\s*[,;·]?\s*\)/g, '').replace(/[ \t]{2,}/g, ' ').replace(/ +([,.;:])/g, '$1');
  const VERDICT = [[/^✅/, 't-ok'], [/^⚠/, 't-warn'], [/^❌/, 't-bad']];
  const verdictTag = v => { const c = (VERDICT.find(([r]) => r.test(v)) || [0, 't-off'])[1]; return `<span class="aa-tag ${c}">${esc(v)}</span>`; };
  const tagOf = s => { const m = /\s+((?:✅|⚠️?|❌)\s*[^✅⚠❌]*)$/.exec(s); return m ? [s.slice(0, m.index), m[1].trim()] : [s, null]; };

  /** Tách khối thẻ → HTML (đã thoát); phần còn lại qua APP.knowledgeMd (thoát trước, dựng sau). */
  function parse(src) {
    const blocks = [], follow = []; let sources = '';
    let s = stripTech(String(src || '').replace(/\r/g, ''));
    s = s.replace(/```[ \t]*(kpi|callout|followups|sources)[ \t]*([a-z]*)[^\n]*\n([\s\S]*?)```/gi, (m0, kind, sub, body) => {
      kind = kind.toLowerCase();
      const lines = body.split('\n').map(x => x.trim()).filter(Boolean);
      if (kind === 'followups') { follow.push(...lines.map(x => x.replace(/^[-*•]\s*/, '')).slice(0, 4)); return ''; }
      if (kind === 'sources') { sources = lines.join(' · '); return ''; }
      let html;
      if (kind === 'kpi') html = `<div class="aa-kpi">${lines.slice(0, 8).map(x => { const [n, v, note] = x.split('|').map(t => t.trim()); return `<div><small>${esc(n || '')}</small><b>${esc(v || '')}</b>${note ? ` <span class="aa-tag ${/^[-−]/.test(note) ? 't-bad' : /^\+/.test(note) ? 't-ok' : 't-off'}">${esc(note)}</span>` : ''}</div>`; }).join('')}</div>`;
      else html = `<div class="aa-call ${/warn|canh/i.test(sub) ? 'c-warn' : 'c-tip'}">${/warn|canh/i.test(sub) ? '⚠' : '💡'} <span>${APP.knowledgeMd(lines.join(' '), []).replace(/^<p>|<\/p>$/g, '')}</span></div>`;
      blocks.push(html); return `\nDCBLK${blocks.length - 1}X\n`;
    });
    // tiêu đề đầu: "## icon Tiêu đề ✅ Kết luận" → tiêu đề + nhãn
    let head = '';
    s = s.replace(/^\s*#{1,3}\s+(.+)\n?/, (m0, t) => { const [title, v] = tagOf(t.trim()); head = `<h5 class="aa-h">${esc(title)}${v ? ' ' + verdictTag(v) : ''}</h5>`; return ''; });
    let html = head + APP.knowledgeMd(s, []);
    html = html.replace(/<p>DCBLK(\d+)X<\/p>/g, (m0, k) => blocks[+k] || '').replace(/DCBLK(\d+)X/g, (m0, k) => blocks[+k] || '');
    return { html, follow, sources };
  }

  /** HTML 1 câu trả lời của agent. m = { content, corr, at, ms, res, vote, err, tools }; opt = { agent, name, color, small } */
  APP.agentAnswer = (m, opt = {}) => {
    if (m.err) return `<div class="aa-ans err"><div class="aa-call c-warn">⚠ <span>${esc(stripTech(m.content || 'Trợ lý không phản hồi'))}</span></div></div>`;
    const p = parse(m.content);
    const robot = APP.agentRobot ? APP.agentRobot(opt.color, true, 26, true) : '';
    const t = m.at ? String(m.at).slice(11, 16) : '';
    const RES = { ok: 'Trả lời được', nodata: 'Thiếu dữ liệu', deny: 'Ngoài quyền', err: 'Lỗi' };
    return `<div class="aa-ans" data-corr="${esc(m.corr || '')}"><div class="aa-who">${robot}<b>${esc(opt.name || '')}</b><span class="muted">${esc(t)}</span></div>${p.html}
      ${p.follow.length ? `<div class="aa-sugg">${p.follow.map(f => `<button type="button" data-follow="${esc(f)}">${esc(f)}</button>`).join('')}</div>` : ''}
      <div class="aa-foot"><span class="aa-src">📎 ${esc(p.sources || 'Số liệu trong quyền của anh / chị')}</span><span style="flex:1"></span>
        ${m.corr ? `<button type="button" class="aa-fb ${m.vote === 'up' ? 'on' : ''}" data-vote="up" title="Hữu ích" aria-label="Hữu ích">👍</button><button type="button" class="aa-fb ${m.vote === 'down' ? 'on' : ''}" data-vote="down" title="Chưa đúng / chưa đủ" aria-label="Chưa đúng">👎</button>` : ''}
        <button type="button" class="aa-fb" data-copy-ans title="Sao chép" aria-label="Sao chép">⧉</button></div>
      ${tech() && m.corr ? `<details class="aa-tech"><summary>Chi tiết kỹ thuật</summary><div>Mã lượt: <code>${esc(m.corr)}</code>${m.ms ? ` · ${U.num(m.ms / 1000, 1)} giây` : ''}${m.res ? ` · kết quả: ${esc(RES[m.res] || m.res)}` : ''}</div></details>` : ''}</div>`;
  };
  APP.agentAnswerText = content => { const p = parse(content); const d = document.createElement('div'); d.innerHTML = p.html; return (d.innerText || d.textContent || '').trim() + (p.sources ? '\n📎 ' + p.sources : ''); };

  /** Gắn sự kiện cho vùng chứa câu trả lời: theo dõi (gửi lại câu), 👍 / 👎, sao chép. find(corr) → tin nhắn để cập nhật vote. */
  APP.agentWire = (root, { onFollow, find, onVote }) => {
    root.querySelectorAll('[data-follow]').forEach(b => b.onclick = () => onFollow && onFollow(b.dataset.follow));
    root.querySelectorAll('[data-copy-ans]').forEach(b => b.onclick = () => {
      const box = b.closest('.aa-ans'), m = find && find(box.dataset.corr);
      const text = m ? APP.agentAnswerText(m.content) : box.innerText;
      (navigator.clipboard ? navigator.clipboard.writeText(text) : Promise.reject()).then(() => UI.toast('Đã sao chép câu trả lời', 'ok'), () => UI.toast('Trình duyệt không cho sao chép', 'warn'));
    });
    root.querySelectorAll('[data-vote]').forEach(b => b.onclick = () => {
      const corr = b.closest('.aa-ans').dataset.corr, m = find && find(corr); if (!corr) return;
      const vote = m && m.vote === b.dataset.vote ? '' : b.dataset.vote;
      const send = reason => Store.act('Agent/Feedback', { json: { correlationId: corr, vote, reason: reason || null }, quiet: true }).then(r => {
        if (!r.ok) { UI.toast(esc(r.message || 'Chưa ghi được đánh giá'), 'warn'); return; }
        UI.toast(esc((r.res && r.res.responseMessage) || 'Đã ghi nhận'), 'ok'); onVote && onVote(corr, vote || null);
      });
      if (vote === 'down') UI.confirm('Câu trả lời chưa đúng / chưa đủ ở đâu? (không bắt buộc – giúp IT cải thiện agent)', v => send(v), { title: '👎 Chưa hài lòng', input: 'Lý do ngắn', placeholder: 'vd: số liệu sai kho, thiếu tháng 10…', ok: 'Gửi đánh giá' });
      else send(null);
    });
  };

  // ================= 2) Cuộc trò chuyện (phiên trình duyệt) =================
  const CONV_KEY = 'dc-agent-conv';
  const load = () => {
    let d; try { d = JSON.parse(sessionStorage.getItem(CONV_KEY) || 'null'); } catch (e) { d = null; }
    if (!d || !Array.isArray(d.list)) {
      d = { list: [] };
      try { // chuyển lịch sử cũ theo agent (AI-14 'dc-agent-chat') → 1 cuộc / agent
        const old = JSON.parse(sessionStorage.getItem('dc-agent-chat') || '{}');
        Object.entries(old).forEach(([agent, msgs]) => { if (Array.isArray(msgs) && msgs.length) d.list.push({ id: newId(), agent, title: ((msgs.find(x => x.role === 'user') || {}).content || 'Trò chuyện').slice(0, 80), at: new Date().toISOString(), msgs }); });
      } catch (e) { /* bỏ qua */ }
    }
    return d;
  };
  const save = d => { try { d.list = d.list.slice(-20); sessionStorage.setItem(CONV_KEY, JSON.stringify(d)); } catch (e) { /* đầy bộ nhớ – bỏ qua */ } };
  const newId = () => 'c' + Date.now().toString(36) + Math.random().toString(36).slice(2, 6);
  const nowIso = () => { const d = new Date(); return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 19); };
  APP.agentConv = {
    all: () => load().list.slice().sort((a, b) => String(b.at).localeCompare(String(a.at))),
    get: id => load().list.find(c => c.id === id) || null,
    latest: agent => APP.agentConv.all().find(c => c.agent === agent) || null,
    create: agent => { const d = load(), c = { id: newId(), agent, title: '', at: nowIso(), msgs: [] }; d.list.push(c); save(d); return c; },
    push: (id, ...msgs) => { const d = load(), c = d.list.find(x => x.id === id); if (!c) return; c.msgs = [...c.msgs, ...msgs].slice(-40); c.at = nowIso(); if (!c.title) { const u = c.msgs.find(x => x.role === 'user'); if (u) c.title = String(u.content).slice(0, 80); } save(d); },
    patch: (id, corr, patch) => { const d = load(), c = d.list.find(x => x.id === id); if (!c) return; const m = c.msgs.find(x => x.corr === corr); if (m) Object.assign(m, patch); save(d); },
  };
  /** Gửi 1 câu AI trong cuộc trò chuyện (dùng chung khung nổi / tab Chat). ctx = { channel, route, recordId, screenName, shown, inputMode } → Promise khi có trả lời.
   *  AI-27 (D-160 c): inputMode = 'VOICE' khi câu hỏi có phần nói – tin hiện nhãn "🎤 nói", BE chỉ ghi nhật ký thống kê; Đọc to bật → đọc câu trả lời mới. */
  APP.agentSend = (convId, text, ctx = {}) => {
    const c = APP.agentConv.get(convId); if (!c) return Promise.resolve();
    const hist = c.msgs.filter(m => (m.role === 'user' || m.role === 'assistant') && !m.err).slice(-20).map(m => ({ role: m.role, content: m.content }));
    const voice = ctx.inputMode === 'VOICE';
    APP.agentConv.push(convId, Object.assign({ role: 'user', content: ctx.shown || text, at: nowIso() }, voice ? { voice: true } : {}));
    return Store.act('Agent/Chat', { json: { agent: c.agent, message: text, history: hist, conv: convId, channel: ctx.channel || 'WEB', route: ctx.route || null, recordId: ctx.recordId || null, screenName: ctx.screenName || null, inputMode: voice ? 'VOICE' : null, forceAi: ctx.forceAi ? true : null }, quiet: true }).then(r => {
      const d = r.data || {};
      // AI-28.4: câu gõ trùng câu nhanh → máy chủ trả kết quả câu nhanh (không dùng AI, 0 token) + nút "Hỏi AI" (gửi lại, bỏ qua câu nhanh).
      if (r.ok && d.result === 'quick' && d.quick) { APP.agentConv.push(convId, { role: 'quick', hoi: text, data: d.quick, askAi: text, ai: false, at: nowIso() }); return; }
      APP.agentConv.push(convId, r.ok ? { role: 'assistant', content: d.reply || '', corr: d.correlationId, res: d.result, ms: d.ms, at: nowIso() } : { role: 'assistant', err: true, content: '⚠ ' + (r.message || 'Trợ lý không phản hồi'), at: nowIso() });
      if (r.ok && APP.voiceSpeakAnswer) APP.voiceSpeakAnswer(d.correlationId, d.reply || '');
    });
  };
  /** KH-TEST-1.1 (D-199 c – T3): trạng thái Hermes theo lần kiểm gần nhất của máy chủ (Agent/GetHermesStatus, giữ 60 giây trên trình duyệt).
   *  → { state: on / down / off, message, agents: { MÃ: on / down / off } }. APP.aiOff(st, agent) = không hỏi tự do được → câu thông báo. */
  let hsCache = null, hsAt = 0;
  APP.hermesStatus = force => (!force && hsCache && Date.now() - hsAt < 60000) ? Promise.resolve(hsCache)
    : Store.query('Agent/GetHermesStatus').then(x => { hsCache = x.ok && x.data ? x.data : null; hsAt = Date.now(); return hsCache; });
  APP.aiOff = (st, agent) => {
    if (!st) return null;
    const s = agent && st.agents && st.agents[String(agent).toUpperCase()] ? st.agents[String(agent).toUpperCase()] : st.state;
    return s === 'on' ? null : s === 'down' ? 'Trợ lý AI tạm thời không kết nối được – dùng Hỏi nhanh, thử lại sau ít phút' : 'Trợ lý AI chưa bật trên máy chủ – dùng Hỏi nhanh';
  };
  /** Tin người hỏi (khung nổi / tab Chat): nhãn nhỏ "🎤 nói" khi câu hỏi nhập bằng giọng nói (AI-27). */
  APP.agentMe = (m, cls) => `<div class="${cls}">${esc(m.content)}${m.voice ? '<span class="vc-tag">🎤 nói</span>' : ''}</div>`;

  // ================= 3) Nút robot + khung trợ lý nổi =================
  const W_KEY = 'dc-assist-w', CUR_KEY = 'dc-assist-conv';
  const S = { info: null, loading: null, open: false, agent: null, picked: false, conv: null, waiting: false, hidden: false, screen: null };
  const lsGet = k => { try { return localStorage.getItem(k); } catch (e) { return null; } };
  const lsSet = (k, v) => { try { localStorage.setItem(k, v); } catch (e) { /* chế độ riêng tư – bỏ qua */ } };
  const ssGet = k => { try { return sessionStorage.getItem(k); } catch (e) { return null; } };
  const ssSet = (k, v) => { try { sessionStorage.setItem(k, v); } catch (e) { /* bỏ qua */ } };
  const minW = () => Math.min(420, window.innerWidth - 32), maxW = () => Math.max(minW(), Math.round(window.innerWidth * 0.5));
  const clampW = w => Math.max(minW(), Math.min(maxW(), +w || 420));
  const agents = () => (S.info && S.info.listAgent) || [];
  const agentOf = code => agents().find(a => a.code === code) || { code, name: code, short: code, color: '#4F6B1F' };
  /** Agent theo màn: tiền tố mã màn dài nhất trong Agent:RouteAgents; không khớp → Trợ lý điều hành. */
  APP.agentForRoute = id => {
    const map = (S.info && S.info.routeAgents) || {}; let best = '', code = VIVI;
    Object.entries(map).forEach(([k, v]) => { if (id && String(id).toLowerCase().startsWith(k.toLowerCase()) && k.length > best.length) { best = k; code = String(v).toUpperCase(); } });
    return agents().some(a => a.code === code) ? code : (agents().some(a => a.code === VIVI) ? VIVI : (agents()[0] || {}).code || VIVI);
  };
  const screenName = () => { const f = (APP.FN || {})[APP.current] || {}; return f.name || APP.current || ''; };
  const recordId = () => { const p = APP.params || {}; return p.id || p.code || p.q || null; };
  const onChatTab = () => APP.current === 'ai-agents' && (APP.params || {}).tab === 'chat';

  let root = null;
  function mount() {
    if (root && root.isConnected) return root;
    root = document.createElement('div'); root.id = 'dcAssist'; root.className = 'as-root';
    document.body.appendChild(root);
    // RESP-1.6: khung Trợ lý nội bộ chỉ thuộc trang quản trị – sang cổng khách lẻ / trang khác (cùng tài liệu, đổi #) thì ẩn, quay lại thì hiện.
    const inAdmin = () => location.hash === '#/quan-tri' || location.hash.startsWith('#/quan-tri/');
    const sync = () => { root.style.display = inAdmin() ? '' : 'none'; };
    window.addEventListener('hashchange', sync); sync();
    // Hộp thoại / ngăn chi tiết mở → tạm ẩn khung (không che nút Lưu); đóng → hiện lại.
    new MutationObserver(() => { const dlg = !!document.querySelector('.modal.overlay, .drawer-wrap'); if (dlg !== S.hidden) { S.hidden = dlg; root.classList.toggle('as-dlg', dlg); } }).observe(document.body, { childList: true });
    document.addEventListener('keydown', e => { if (e.key === 'Escape' && S.open && !document.querySelector('.modal.overlay, .drawer-wrap')) { e.stopPropagation(); close(); } });
    window.addEventListener('resize', () => { const p = root.querySelector('.as-panel'); if (p) p.style.width = clampW(lsGet(W_KEY)) + 'px'; });
    return root;
  }
  const FAB_SVG = '<svg width="34" height="34" viewBox="0 0 40 40" aria-hidden="true"><line x1="20" y1="3" x2="20" y2="9" stroke="#4F6B1F" stroke-width="2"/><circle cx="20" cy="3" r="2.5" fill="#4F6B1F"/><rect x="7" y="9" width="26" height="22" rx="9" fill="#fff" stroke="#4F6B1F" stroke-width="2"/><rect x="11" y="14" width="18" height="10" rx="5" fill="#1F2A1A"/><path class="as-eye" d="M14 19.5q2-2.5 4 0M22 19.5q2-2.5 4 0" stroke="#9AA391" stroke-width="2" fill="none" stroke-linecap="round"/></svg>';
  const fabHtml = () => { const n = (S.info && S.info.attention) || 0; return `<button type="button" class="as-fab" id="asFab" aria-label="Hỏi trợ lý${n ? ' – ' + n + ' việc cần chú ý' : ''}">${FAB_SVG}${n ? `<span class="as-badge">${n > 99 ? '99+' : n}</span>` : ''}<span class="as-tip">Hỏi trợ lý${n ? ' · ' + n + ' việc cần chú ý' : ''}</span></button>`; };
  function close() { S.open = false; if (APP.voiceStop) APP.voiceStop(); draw(); }
  function ensureConv() {
    let c = S.conv && APP.agentConv.get(S.conv);
    if (!c || c.agent !== S.agent) { c = APP.agentConv.get(ssGet(CUR_KEY)); if (!c || c.agent !== S.agent) c = APP.agentConv.latest(S.agent); if (!c) c = APP.agentConv.create(S.agent); }
    S.conv = c.id; ssSet(CUR_KEY, c.id); return c;
  }
  function draw() {
    if (!S.info || !S.info.canUse || !mount()) return;
    if (onChatTab()) { root.innerHTML = ''; return; }
    if (!S.open) { root.innerHTML = fabHtml(); root.querySelector('#asFab').onclick = () => { S.open = true; S.hermes = undefined; if (!S.picked) S.agent = APP.agentForRoute(APP.current); draw(); }; return; }
    const a = agentOf(S.agent), c = ensureConv(), w = clampW(lsGet(W_KEY)), off = APP.aiOff(S.hermes, a.code);
    if (S.hermes === undefined) { S.hermes = null; APP.hermesStatus().then(st => { S.hermes = st; if (S.open) draw(); }); }
    const msgs = c.msgs.map((m, i) => m.role === 'user' ? APP.agentMe(m, 'as-me') : m.role === 'assistant' ? APP.agentAnswer(m, { name: a.short || a.name, color: a.color }) : m.role === 'quick' && APP.agentQuickCard ? APP.agentQuickCard(m, i, !!off) : '').join('');
    root.innerHTML = `${fabHtml()}<section class="as-panel" role="dialog" aria-label="Trợ lý – ${esc(a.name)}" style="width:${w}px"><div class="as-grip" id="asGrip" title="Kéo để đổi độ rộng (420 px – 50 % màn hình)"></div>
      <div class="as-h">${APP.agentRobot ? APP.agentRobot(a.color, true, 36, true) : ''}<div class="as-ht"><b class="ell">${esc(a.name)}</b><div class="small muted ell">${off ? '○ Trợ lý AI chưa sẵn sàng' : '● đang hoạt động'} · <span id="asW">${w}</span> px · kéo mép trái để mở rộng</div></div>
        <select class="select as-sel" id="asAg" aria-label="Chọn agent">${agents().map(x => `<option value="${esc(x.code)}" ${x.code === a.code ? 'selected' : ''}>${esc(x.name)}</option>`).join('')}</select>
        ${APP.voiceSpeakBtn ? APP.voiceSpeakBtn('asSpk') : ''}<button type="button" class="btn sm" id="asNew" title="Cuộc trò chuyện mới">＋</button><button type="button" class="btn sm" id="asMax" title="Mở rộng – sang Trung tâm Agent › Chat (giữ hội thoại)" aria-label="Mở rộng">⤢</button><button type="button" class="btn sm" id="asX" title="Đóng (Esc) – giữ hội thoại" aria-label="Đóng">✕</button></div>
      <div class="as-b" id="asB"><div class="aa-call c-tip as-ctx">📍 Đang xem: <b>${esc(screenName())}</b>${recordId() ? ` · <span class="muted">${esc(recordId())}</span>` : ''} – hỏi về màn này, agent hiểu ngữ cảnh.</div>
        ${msgs || `<div class="muted small">Hỏi ${esc(a.short || a.name)} bằng lời – câu trả lời theo đúng quyền của anh / chị, có nguồn số liệu.</div>`}${S.waiting ? '<div class="aa-ans as-typing"><span></span><span></span><span></span></div>' : ''}</div>
      ${off ? `<div class="notice warn as-off">${esc(off)}. Hỏi nhanh ở Trung tâm Agent vẫn dùng được.</div>` : ''}
      <form class="as-f" id="asF"><textarea class="input" id="asT" rows="1" maxlength="2000" ${off ? 'disabled' : ''} placeholder="${off ? 'Ô hỏi tự do tắt khi Trợ lý AI chưa bật' : `Hỏi ${esc(a.short || a.name)}… (Enter gửi)`}" aria-label="Câu hỏi"></textarea><button class="btn primary" type="submit" ${S.waiting || off ? 'disabled' : ''}>Gửi</button></form></section>`;
    const b = root.querySelector('#asB'); b.scrollTop = b.scrollHeight;
    root.querySelector('#asFab').onclick = close;
    root.querySelector('#asX').onclick = close;
    root.querySelector('#asMax').onclick = () => { const id = S.conv; S.open = false; draw(); location.hash = APP.href('ai-agents?tab=chat&conv=') + encodeURIComponent(id); };
    root.querySelector('#asNew').onclick = () => { S.conv = APP.agentConv.create(S.agent).id; ssSet(CUR_KEY, S.conv); draw(); };
    root.querySelector('#asAg').onchange = e => { S.agent = e.target.value; S.picked = true; S.conv = null; draw(); };
    const ta = root.querySelector('#asT');
    ta.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); root.querySelector('#asF').requestSubmit(); } };
    const fm = root.querySelector('#asF');
    const vc = APP.voiceBind ? APP.voiceBind({ key: 'panel', form: fm, ta, onAuto: () => fm.requestSubmit() }) : null;
    const send = (text, mode, forceAi) => { if (!text || S.waiting) return; if (APP.voiceStop) APP.voiceStop(); S.waiting = true; const id = S.conv; const p = APP.agentSend(id, text, { channel: 'PANEL', route: APP.current, recordId: recordId(), screenName: screenName(), inputMode: mode, forceAi, shown: forceAi ? 'Hỏi AI: ' + text : undefined }); draw(); p.then(() => { S.waiting = false; if (S.open) draw(); }); };
    b.querySelectorAll('[data-askai]').forEach(x => x.onclick = () => { const m = (APP.agentConv.get(S.conv) || { msgs: [] }).msgs[+x.dataset.askai]; if (m && m.askAi && !off) send(m.askAi, null, true); });
    fm.onsubmit = e => { e.preventDefault(); const t = ta.value.trim(); if (!t || S.waiting || off) return; send(t, vc && vc.take() ? 'VOICE' : null); };
    if (APP.voiceSpeakWire) APP.voiceSpeakWire(root, 'asSpk', () => { if (S.open) draw(); });
    if (APP.voiceDecorate) APP.voiceDecorate(b);
    APP.agentWire(b, { onFollow: send, find: corr => (APP.agentConv.get(S.conv) || { msgs: [] }).msgs.find(m => m.corr === corr), onVote: (corr, vote) => { APP.agentConv.patch(S.conv, corr, { vote }); draw(); } });
    const grip = root.querySelector('#asGrip'), panel = root.querySelector('.as-panel');
    grip.onpointerdown = e => {
      e.preventDefault(); grip.classList.add('drag'); grip.setPointerCapture && grip.setPointerCapture(e.pointerId);
      const mv = ev => { const v = clampW(window.innerWidth - 16 - ev.clientX); panel.style.width = v + 'px'; root.querySelector('#asW').textContent = v; lsSet(W_KEY, v); };
      const up = () => { grip.classList.remove('drag'); grip.removeEventListener('pointermove', mv); grip.removeEventListener('pointerup', up); };
      grip.addEventListener('pointermove', mv); grip.addEventListener('pointerup', up);
    };
    if (!('ontouchstart' in window) && !S.waiting) ta.focus();
  }
  /** Mở khung nổi với agent / câu hỏi cho trước (dùng ở nút "?" Hỏi Trợ lý điều hành). */
  APP.assistOpen = (agent, q) => { if (!S.info || !S.info.canUse) return false; S.open = true; S.agent = agent || APP.agentForRoute(APP.current); S.picked = !!agent; S.conv = null; draw(); const t = root.querySelector('#asT'); if (t && q) t.value = q; return true; };

  function refreshInfo() {
    if (!Store.isLive) return Promise.resolve();
    return S.loading || (S.loading = Store.query('Agent/GetAssistantPanel').then(x => { S.info = x.ok ? x.data : { canUse: false }; S.loading = null; S.at = Date.now(); }));
  }
  // Mỗi lần vẽ xong 1 màn: cập nhật agent theo màn (nếu người dùng chưa tự chọn), làm mới số việc cần chú ý mỗi 5 phút.
  const prev = APP.afterRender;
  APP.afterRender = (el, id) => {
    if (prev) prev(el, id);
    if (S.screen !== id) { S.screen = id; if (!S.picked && !S.open) S.agent = null; }
    const stale = !S.info || Date.now() - (S.at || 0) > 300000;
    (stale ? refreshInfo() : Promise.resolve()).then(() => { if (S.info && S.info.canUse && !S.agent) S.agent = APP.agentForRoute(id); draw(); });
  };
})();
