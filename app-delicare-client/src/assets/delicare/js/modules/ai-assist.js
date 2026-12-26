/* AI-28.6 (D-215): MỘT trợ lý – màn #/ai-bot-tro-ly + khung nổi dùng chung (mục 3). Tab Chat của Trung tâm Agent đã bỏ (chuyển hướng sang màn Trợ lý).
 * AI-26 (D-153 e, f, g): dùng chung cho màn Trợ lý và khung TRỢ LÝ NỔI trên mọi màn.
 * 1) APP.agentAnswer – vẽ câu trả lời Markdown + khối thẻ AN TOÀN (thoát HTML trước khi dựng – APP.knowledgeMd; không HTML thô / script):
 *    tiêu đề có nhãn kết luận ✅ / ⚠ / ❌, khối ```kpi```, ```callout tip|warn```, ```followups```, ```sources```; chân thẻ: nguồn + giờ, 👍 / 👎 (👎 hỏi lý do – tùy chọn), sao chép.
 *    Chi tiết kỹ thuật (tên công cụ / trường như laborIncluded, mã lượt chat:…) bị bỏ khỏi nội dung; chỉ người có quyền Sửa Trung tâm Agent thấy mục "Chi tiết kỹ thuật".
 * 2) APP.agentConv – cuộc trò chuyện giữ trong phiên trình duyệt (sessionStorage), khung nổi ↔ màn Trợ lý dùng chung (⤢ = #/ai-bot-tro-ly?conv=<id>).
 * 3) Nút robot góc phải dưới (người có quyền "Dùng Trợ lý AI" – ai-bot-tro-ly): sáng khi rê chuột, chấm đỏ = việc cần chú ý (Giao việc);
 *    bấm → khung chat bên phải, agent chọn theo màn (Agent:RouteAgents), "📍 Đang xem", kéo mép trái 420 px ↔ 50 % (nhớ độ rộng), ⤢ / ✕ / Esc;
 *    dưới hộp thoại / ngăn chi tiết (z-index thấp hơn, tự ẩn khi hộp thoại mở) – không che nút Lưu; điện thoại = toàn màn hình.
 * API: Agent/GetAssistantPanel · Agent/Chat · Agent/Feedback. */
(function () {
  const U = UTIL, esc = U.esc;
  const VIVI = 'VIVI';
  const tech = () => Store.perm('ai-agents').edit === true;
  // AI-28.6 (mockup mot-tro-ly bản 5): icon nét mảnh dùng chung (hộp hỏi, chân câu trả lời, khung nổi).
  const SVG = (d, w, rot) => `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="${w || 1.8}" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"${rot ? ' style="transform:rotate(180deg)"' : ''}><path d="${d}"/></svg>`;
  const THUMB = 'M8 11v8H5v-8zM8 11l3.5-7a2 2 0 0 1 2 2.3L13 10h4.5a1.8 1.8 0 0 1 1.7 2.2l-1.3 5.4a1.8 1.8 0 0 1-1.7 1.4H8';
  const IC = {
    full: SVG('M9 4H4v5M15 20h5v-5M4 4l6 6M20 20l-6-6'), x: SVG('M6 6l12 12M18 6L6 18'), plus: SVG('M12 5v14M5 12h14'),
    hist: SVG('M4 12a8 8 0 1 0 2.5-5.8M4 4v4h4M12 8v4l3 2'), bolt: SVG('M13 3L5 13h6l-1 8 8-10h-6z'), more: SVG('M6 12h.01M12 12h.01M18 12h.01', 2.8),
    send: SVG('M12 19V5M6 11l6-6 6 6'), deep: SVG('M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM16 16l4 4M11 8v6M8 11h6'), copy: SVG('M9 9h10v10H9zM5 15V5h10'),
    up: SVG(THUMB), down: SVG(THUMB, 0, true), bot: SVG('M5 9h14v10H5zM12 9V5M9 13v2M15 13v2'),
    mic: SVG('M12 4a2.5 2.5 0 0 0-2.5 2.5v5a2.5 2.5 0 0 0 5 0v-5A2.5 2.5 0 0 0 12 4zM6 11a6 6 0 0 0 12 0M12 17v3'),
  };
  APP.assistIcon = k => IC[k] || '';
  const quickText = d => (APP.agentQuickText ? APP.agentQuickText(d) : String(d.tieuDe || ''));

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

  /** Màn có quyền mở được nhắc trong câu trả lời (liên kết #/<màn>) → nút "Mở <tên màn> ↗" ở chân thẻ (AI-28.6). */
  const openOf = content => {
    const re = /#\/([a-z][a-z0-9-]+)(\?[^\s)"'<>]*)?/g; let m;
    while ((m = re.exec(String(content || '')))) { const f = (APP.FN || {})[m[1]]; if (f && Store.perm(m[1]).access !== false) return { href: APP.href(m[1] + (m[2] || '')), name: f.name || m[1] }; }
    return null;
  };
  /** HTML 1 câu trả lời. m = { content, corr, at, ms, res, vote, err, tools }; opt = { name, color (khung cũ: dòng tên agent), deep (nút Phân tích kỹ hơn) } */
  APP.agentAnswer = (m, opt = {}) => {
    if (m.err) return `<div class="aa-ans err"><div class="aa-call c-warn">⚠ <span>${esc(stripTech(m.content || 'Trợ lý không phản hồi'))}</span></div></div>`;
    const p = parse(m.content);
    const robot = opt.name && APP.agentRobot ? APP.agentRobot(opt.color, true, 26, true) : '';
    const t = m.at ? String(m.at).slice(11, 16) : '';
    const RES = { ok: 'Trả lời được', nodata: 'Thiếu dữ liệu', deny: 'Ngoài quyền', err: 'Lỗi' };
    const open = openOf(m.content), ib = (attr, ic, title, on) => `<button type="button" class="aa-ib ${on ? 'on' : ''}" ${attr} title="${title}" aria-label="${title}">${ic}</button>`;
    return `<div class="aa-ans" data-corr="${esc(m.corr || '')}">${opt.name ? `<div class="aa-who">${robot}<b>${esc(opt.name)}</b><span class="muted">${esc(t)}</span></div>` : ''}${p.html}
      ${p.follow.length ? `<div class="aa-sugg">${p.follow.map(f => `<button type="button" data-follow="${esc(f)}">${esc(f)}</button>`).join('')}</div>` : ''}
      <div class="aa-foot"><span class="aa-src ell">${esc(p.sources || 'Số liệu trong quyền của anh / chị')}${!opt.name && t ? ' · ' + esc(t) : ''}</span><span style="flex:1"></span>
        ${open ? `<a class="btn sm aa-open" href="${esc(open.href)}">Mở ${esc(open.name)} ↗</a>` : ''}
        ${m.corr && opt.deep ? ib('data-deep', IC.deep, 'Phân tích kỹ hơn') : ''}${ib('data-copy-ans', IC.copy, 'Chép câu trả lời')}
        ${m.corr ? ib('data-vote="up"', IC.up, 'Đúng', m.vote === 'up') + ib('data-vote="down"', IC.down, 'Chưa đúng', m.vote === 'down') : ''}</div>
      ${tech() && m.corr ? `<details class="aa-tech"><summary>Chi tiết kỹ thuật</summary><div>Mã lượt: <code>${esc(m.corr)}</code>${m.ms ? ` · ${U.num(m.ms / 1000, 1)} giây` : ''}${m.res ? ` · kết quả: ${esc(RES[m.res] || m.res)}` : ''}</div></details>` : ''}</div>`;
  };
  APP.agentAnswerText = content => { const p = parse(content); const d = document.createElement('div'); d.innerHTML = p.html; return (d.innerText || d.textContent || '').trim() + (p.sources ? '\n📎 ' + p.sources : ''); };

  /** Gắn sự kiện cho vùng chứa câu trả lời: theo dõi (gửi lại câu), 👍 / 👎, sao chép. find(corr) → tin nhắn để cập nhật vote. */
  APP.agentWire = (root, { onFollow, find, onVote, onDeep }) => {
    root.querySelectorAll('[data-follow]').forEach(b => b.onclick = () => onFollow && onFollow(b.dataset.follow));
    root.querySelectorAll('[data-deep]').forEach(b => b.onclick = () => onDeep && onDeep(b.closest('.aa-ans').dataset.corr)); // AI-28.6: hỏi lại bằng model mạnh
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
    APP.agentConv.push(convId, Object.assign({ role: 'user', content: ctx.shown || text, at: nowIso() }, voice ? { voice: true } : {}, ctx.fileName ? { file: ctx.fileName } : {}));
    // AI-29.6: fileId = tệp đang đính (Trợ lý phân tích tệp) – máy chủ kiểm quyền + chủ tệp, ghép ngữ cảnh tệp, model mạnh.
    return Store.act('Agent/Chat', { json: { agent: c.agent, message: text, history: hist, conv: convId, channel: ctx.channel || 'WEB', route: ctx.route || null, recordId: ctx.recordId || null, screenName: ctx.screenName || null, inputMode: voice ? 'VOICE' : null, forceAi: ctx.forceAi ? true : null, tier: ctx.tier || null, fileId: ctx.fileId || null }, quiet: true }).then(r => {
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
  APP.agentMe = (m, cls) => `<div class="${cls}">${esc(m.content)}${m.voice ? '<span class="vc-tag">🎤 nói</span>' : ''}${m.file ? `<span class="af-fq">${APP.assistFile ? APP.assistFile.icon : ''}${esc(m.file)}</span>` : ''}</div>`; // AI-29: tin kèm tệp hiện tên tệp

  // ================= 3) MỘT TRỢ LÝ (AI-28.6 – D-214, D-215; mockup mot-tro-ly bản 5) =================
  // Dùng chung cho màn toàn trang #/ai-bot-tro-ly (không dải tiêu đề) và khung nổi 440 px (tiêu đề 42 px "Trợ lý · Đang xem: <màn>", ⤢ toàn màn, ✕).
  // Không chọn agent: lõi trợ lý nạp chỉ dẫn mảng việc theo màn / công cụ (AI-28.4). Cuộc trò chuyện cũ theo agent vẫn mở xem được; hỏi tiếp → cuộc mới.
  // Hộp nhập: ＋ mới · lịch sử · ⚡ câu hỏi nhanh (chip theo mảng, không dùng AI) · ô hỏi · 🎤 · ⋯ (đọc to, hạn mức, Vận hành trợ lý) · gửi; dòng lưu ý dưới hộp.
  const W_KEY = 'dc-assist-w', CUR_KEY = 'dc-assist-conv', SCREEN = 'ai-bot-tro-ly';
  const S = { info: null, loading: null, open: false, conv: null, waiting: false, hidden: false, screen: null, quick: null, qLoading: null, area: '', pop: '', ask: null, hermes: undefined, mode: 'panel', redraw: null };
  const lsGet = k => { try { return localStorage.getItem(k); } catch (e) { return null; } };
  const lsSet = (k, v) => { try { localStorage.setItem(k, v); } catch (e) { /* chế độ riêng tư – bỏ qua */ } };
  const ssGet = k => { try { return sessionStorage.getItem(k); } catch (e) { return null; } };
  const ssSet = (k, v) => { try { sessionStorage.setItem(k, v); } catch (e) { /* bỏ qua */ } };
  const minW = () => Math.min(420, window.innerWidth - 32), maxW = () => Math.max(minW(), Math.round(window.innerWidth * 0.5));
  const clampW = w => Math.max(minW(), Math.min(maxW(), +w || 440));
  const agents = () => (S.info && S.info.listAgent) || [];
  const agentOf = code => agents().find(a => a.code === code) || { code, name: code, short: code, color: '#4F6B1F' };
  const areaName = code => { if (code === VIVI) return 'Điều hành'; const a = agentOf(code); return a.short || a.name || code; };
  /** Mảng việc theo màn: tiền tố mã màn dài nhất trong Agent:RouteAgents; không khớp → Điều hành (dùng chọn 3 câu hỏi nhanh của màn). */
  APP.agentForRoute = id => {
    const map = (S.info && S.info.routeAgents) || {}; let best = '', code = VIVI;
    Object.entries(map).forEach(([k, v]) => { if (id && String(id).toLowerCase().startsWith(k.toLowerCase()) && k.length > best.length) { best = k; code = String(v).toUpperCase(); } });
    return code;
  };
  /** Ngữ cảnh màn đang xem gửi kèm câu hỏi: mã màn (lõi nạp mảng việc), mã bản ghi, tên màn + tab + bộ lọc trên địa chỉ (≤ 80 ký tự – máy chủ ghép vào câu hỏi). */
  APP.assistContext = () => {
    const id = APP.current || '', p = APP.params || {}, f = (APP.FN || {})[id] || {};
    const tabEl = p.tab ? document.querySelector('.content [aria-current="page"], .content .ac-tab.on, .content .tabs .on, .content [role="tab"][aria-selected="true"]') : null;
    const tab = p.tab ? String((tabEl && tabEl.textContent) || p.tab).trim().slice(0, 30) : '';
    const filt = Object.entries(p).filter(([k, v]) => !['tab', 'id', 'code', 'conv', 'q', 'quick'].includes(k) && v != null && v !== '').map(([k, v]) => k + '=' + v).join(', ');
    const shown = (f.name || id) + (tab ? ' › ' + tab : '');
    let name = shown + (filt ? ' (' + filt + ')' : '');
    if (name.length > 80) name = name.slice(0, 79) + '…';
    return { route: id || null, recordId: p.id || p.code || null, screenName: name || null, shown };
  };

  const C = () => APP.agentConv;
  const AF = () => APP.assistFile; // AI-29: Trợ lý phân tích tệp (modules/ai-file.js)
  function curConv() {
    let c = S.conv && C().get(S.conv);
    if (!c) c = C().get(ssGet(CUR_KEY)) || C().all().find(x => x.agent === VIVI) || C().create(VIVI);
    S.conv = c.id; ssSet(CUR_KEY, c.id); return c;
  }
  function newConv() { const c = C().create(VIVI); S.conv = c.id; ssSet(CUR_KEY, c.id); S.ask = null; S.pop = ''; return c; }
  const loadQuick = () => S.quick ? Promise.resolve(S.quick) : (S.qLoading || (S.qLoading = Store.query('Agent/GetQuick', { kenh: 'web' }).then(x => { S.quick = x.ok ? (x.list || []) : []; S.qLoading = null; return S.quick; })));
  const loadHermes = () => { if (S.hermes !== undefined) return; S.hermes = null; APP.hermesStatus().then(st => { S.hermes = st; redraw(); }); };
  const redraw = () => { if (S.redraw) S.redraw(); };

  /** Gửi câu hỏi AI vào cuộc hiện tại (cuộc cũ của agent khác → mở cuộc mới). o = { mode: 'VOICE', forceAi, tier: 'deep', shown, fileId (AI-29), fileName } */
  function ask(text, o = {}) {
    if (!text || S.waiting || APP.aiOff(S.hermes, VIVI)) return;
    if (APP.voiceStop) APP.voiceStop();
    let c = curConv(); if (c.agent !== VIVI) c = newConv();
    const ctx = APP.assistContext(); S.waiting = true; S.pop = ''; S.ask = null;
    const p = APP.agentSend(c.id, text, { channel: S.mode === 'full' ? 'WEB' : 'PANEL', route: ctx.route, recordId: ctx.recordId, screenName: ctx.screenName, inputMode: o.mode, forceAi: o.forceAi, tier: o.tier, shown: o.shown, fileId: o.fileId, fileName: o.fileName });
    redraw(); p.then(() => { S.waiting = false; redraw(); });
  }
  /** Câu hỏi nhanh (Agent/RunQuick – không qua AI, 0 token). Câu cần nhập (nhap) → hiện ô nhập ngay trên hộp hỏi. */
  function runQuick(q, nhap) {
    if (!q || S.waiting) return;
    if (!nhap && Object.keys(q.nhap || {}).length) { S.ask = q; S.pop = ''; redraw(); const i = document.querySelector('#tlQin input'); if (i) i.focus(); return; }
    let c = curConv(); if (c.agent !== VIVI) c = newConv();
    const id = c.id, extra = nhap && Object.values(nhap).some(Boolean) ? ' – ' + Object.values(nhap).filter(Boolean).join(', ') : '';
    C().push(id, { role: 'user', content: q.hoi + extra, at: nowIso() });
    S.ask = null; S.pop = ''; S.waiting = true; redraw();
    Store.act('Agent/RunQuick', { json: { id: q.id, nhap: nhap || {} }, quiet: true }).then(r => {
      C().push(id, r.ok ? { role: 'quick', hoi: q.hoi, data: r.data || {}, at: nowIso() } : { role: 'assistant', err: true, content: '⚠ ' + (r.message || 'Không chạy được câu hỏi nhanh'), at: nowIso() });
      S.waiting = false; redraw();
    });
  }

  const quickGrid = list => {
    const areas = [...new Set(list.map(q => q.agent))], cur = areas.includes(S.area) ? S.area : '';
    const chips = areas.length > 1 ? `<div class="tl-chips" role="group" aria-label="Lọc theo mảng">${[['', 'Tất cả'], ...areas.map(a => [a, areaName(a)])].map(([k, n]) => `<button type="button" data-ar="${esc(k)}" class="${k === cur ? 'on' : ''}" aria-pressed="${k === cur}">${esc(n)}</button>`).join('')}</div>` : '';
    const seen = new Set(), items = list.filter(q => (!cur || q.agent === cur) && !seen.has(q.hoi) && seen.add(q.hoi)); // cùng câu ở nhiều mảng → 1 nút
    return `<div class="tl-qh"><b>Câu hỏi nhanh</b><span class="small muted">trả lời ngay, không dùng AI</span></div>${chips}
      <div class="tl-grid">${items.map(q => `<button type="button" class="tl-li" data-qk="${esc(q.id)}">${esc(q.hoi)}</button>`).join('') || `<div class="small muted">${S.quick ? 'Chưa có câu hỏi nhanh trong quyền của anh / chị.' : 'Đang tải…'}</div>`}</div>`;
  };
  const screenQuick = () => { const list = S.quick || [], a = APP.agentForRoute(APP.current); const own = list.filter(q => q.agent === a); return (own.length ? own : list.filter(q => q.agent === VIVI)).slice(0, 3); };
  const isToday = at => String(at || '').slice(0, 10) === U.iso(new Date());
  function histHtml() {
    const all = C().all().filter(z => (z.msgs || []).length), row = z => `<button type="button" class="tl-li ${z.id === S.conv ? 'on' : ''}" data-cv="${esc(z.id)}"><span class="ell">${esc(z.title || 'Cuộc trò chuyện')}</span>${z.agent !== VIVI ? `<span class="tl-sp"></span><span class="small muted">${esc(areaName(z.agent))}</span>` : ''}</button>`;
    const today = all.filter(z => isToday(z.at)), older = all.filter(z => !isToday(z.at));
    return `<b class="tl-pt">Cuộc trò chuyện</b>${today.length ? `<div class="tl-ps">Hôm nay</div>${today.map(row).join('')}` : ''}${older.length ? `<div class="tl-ps">Trước đó</div>${older.map(row).join('')}` : ''}${all.length ? '' : '<div class="small muted tl-ps">Chưa có cuộc trò chuyện nào trong phiên này.</div>'}`;
  }
  function moreHtml() {
    const q = S.info && S.info.quotaPct != null ? `<div class="small muted tl-ps" data-quota>Đã dùng ${U.num(S.info.quotaPct, 1)} % hạn mức tháng${S.info.quotaLevel === 'FAST' ? ' – chỉ còn model cơ bản' : S.info.quotaLevel === 'BLOCK' ? ' – câu hỏi AI tạm dừng' : ''}</div>` : '';
    // AI-28.8 (D-215 h): người có quyền Báo cáo sử dụng trợ lý (mặc định CEO) mở báo cáo ngày từ đây; số = câu cần xem của hôm qua.
    const rep = S.info && S.info.canReport ? `<a class="tl-li" data-report href="${APP.href('ai-agents')}?tab=day">${IC.hist}Báo cáo sử dụng ngày${S.info.reportFlags ? `<span class="tl-sp"></span><span class="badge orange">${U.num(S.info.reportFlags)}</span>` : ''}</a>` : '';
    const spk = APP.voiceSpeakBtn ? APP.voiceSpeakBtn('tlSpk') : '';
    return `<button type="button" class="tl-li" data-nw>${IC.plus}Cuộc trò chuyện mới</button><button type="button" class="tl-li" data-ph>${IC.hist}Các cuộc trò chuyện</button>
      ${AF() && AF().can(S.info) ? `<button type="button" class="tl-li tl-mob" data-afpick>${AF().clip}Đính tệp Excel, CSV</button>` : ''}
      ${spk ? `<div class="tl-li tl-spk"><span>Đọc to câu trả lời</span><span class="tl-sp"></span>${spk}</div>` : ''}${q}${rep}${Store.perm('ai-agents').access !== false ? `<a class="tl-li" href="${APP.href('ai-agents')}">${IC.bot}Vận hành trợ lý</a>` : ''}`;
  }
  const TYPING = '<div class="aa-ans as-typing" aria-label="Trợ lý đang trả lời"><span></span><span></span><span></span></div>';
  function viewHtml(mode) {
    const c = curConv(), off = APP.aiOff(S.hermes, VIVI), ctx = APP.assistContext();
    const msgs = (c.msgs || []).map((m, i) => m.role === 'user' ? APP.agentMe(m, 'tl-q') : m.role === 'assistant' ? APP.agentAnswer(m, { deep: !off }) : m.role === 'quick' && APP.agentQuickCard ? APP.agentQuickCard(m, i, !!off) : m.role === 'file' && AF() ? AF().card(m, i, !!off) : '').join('');
    const three = screenQuick();
    const empty = mode === 'full' ? `<div class="tl-em">${quickGrid(S.quick || [])}</div>`
      : `<div class="tl-em3"><div class="small muted">Hỏi về màn đang xem – trợ lý trả lời theo đúng quyền của anh / chị, có nguồn số liệu.</div>${three.map(q => `<button type="button" class="tl-li" data-qk="${esc(q.id)}">${IC.bolt}<span>${esc(q.hoi)}</span></button>`).join('')}</div>`;
    const old = c.agent !== VIVI && (c.msgs || []).length ? `<div class="notice info small tl-old">Cuộc trò chuyện cũ với ${esc(areaName(c.agent))} – hỏi tiếp sẽ mở cuộc trò chuyện mới với Trợ lý.</div>` : '';
    const askF = S.ask ? `<form class="tl-qin" id="tlQin"><b class="small">${esc(S.ask.hoi)}</b>${Object.entries(S.ask.nhap || {}).map(([k, l]) => `<input class="input" name="${esc(k)}" placeholder="${esc(l)}" aria-label="${esc(l)}" maxlength="100" required>`).join('')}<button class="btn primary sm" type="submit">Xem</button><button class="btn sm" type="button" id="tlQx">Bỏ</button></form>` : '';
    const ib = (id, ic, t, cls) => `<button type="button" class="tl-ib ${cls || ''}" id="${id}" title="${t}" aria-label="${t}">${ic}</button>`;
    return `${mode === 'panel' ? `<div class="tl-hd"><b>Trợ lý</b><span class="small muted ell">Đang xem: ${esc(ctx.shown || '')}</span><span class="tl-sp"></span>${ib('tlFull', IC.full, 'Mở toàn màn hình')}${ib('tlX', IC.x, 'Đóng (Esc) – giữ cuộc trò chuyện')}</div>` : ''}
      <div class="tl-ms" id="tlMs">${old}${msgs || empty}${S.waiting ? TYPING : ''}</div>
      ${off ? `<div class="notice warn tl-off">${esc(off)}.</div>` : ''}
      <div class="tl-in">${askF}${AF() ? AF().bar(S.info, S.waiting) : ''}<form class="tl-box" id="tlF">${ib('tlN', IC.plus, 'Cuộc trò chuyện mới', 'tl-h2')}${ib('tlH', IC.hist, 'Các cuộc trò chuyện', 'tl-h2')}${ib('tlQ', IC.bolt, 'Câu hỏi nhanh, không dùng AI')}${AF() ? AF().btn(S.info) : ''}
        <textarea id="tlT" rows="1" maxlength="2000" ${off ? 'disabled' : ''} placeholder="${off ? 'Trợ lý AI chưa sẵn sàng – dùng câu hỏi nhanh' : 'Hỏi trợ lý…'}" aria-label="Câu hỏi"></textarea>${ib('tlM', IC.more, 'Thêm')}<button class="tl-send" type="submit" title="Gửi" aria-label="Gửi" ${S.waiting || off ? 'disabled' : ''}>${IC.send}</button></form>
        <div class="tl-nt">Trợ lý có thể nhầm, hãy kiểm lại số quan trọng. Câu hỏi được lưu theo quy định công ty.</div></div>
      <div class="tl-pop tl-hist ${S.pop === 'hist' ? 'on' : ''}">${S.pop === 'hist' ? histHtml() : ''}</div><div class="tl-pop tl-more ${S.pop === 'more' ? 'on' : ''}">${S.pop === 'more' ? moreHtml() : ''}</div><div class="tl-pop tl-qk ${S.pop === 'qk' ? 'on' : ''}">${S.pop === 'qk' ? quickGrid(S.quick || []) : ''}</div>`;
  }
  /** Vẽ + gắn sự kiện vào host (.tl). mode = full | panel. */
  function render(host, mode) {
    S.mode = mode;
    const c = curConv(), msgsOf = () => (C().get(S.conv) || { msgs: [] }).msgs, off = APP.aiOff(S.hermes, VIVI);
    const keep = host.querySelector('#tlT'), draft = keep ? keep.value : '';
    host.querySelectorAll('.tl-hd, .tl-ms, .tl-off, .tl-in, .tl-pop').forEach(x => x.remove());
    host.insertAdjacentHTML('beforeend', viewHtml(mode));
    const $ = s => host.querySelector(s), ms = $('#tlMs'), ta = $('#tlT'), fm = $('#tlF');
    ms.scrollTop = (c.msgs || []).length || S.waiting ? ms.scrollHeight : 0; // cuộc trống: giữ tiêu đề + chip câu hỏi nhanh ở đầu
    if (draft) ta.value = draft;
    const pop = k => { S.pop = S.pop === k ? '' : k; if (k === 'qk' || S.pop === 'qk') loadQuick().then(redraw); redraw(); };
    $('#tlN').onclick = () => { newConv(); redraw(); };
    $('#tlH').onclick = () => pop('hist'); $('#tlQ').onclick = () => pop('qk'); $('#tlM').onclick = () => pop('more');
    if ($('#tlX')) $('#tlX').onclick = close;
    if ($('#tlFull')) $('#tlFull').onclick = () => { const id = S.conv; S.open = false; S.pop = ''; draw(); location.hash = APP.href(SCREEN + '?conv=') + encodeURIComponent(id); };
    host.querySelectorAll('[data-cv]').forEach(x => x.onclick = () => { S.conv = x.dataset.cv; ssSet(CUR_KEY, S.conv); S.pop = ''; S.ask = null; redraw(); });
    host.querySelectorAll('[data-nw]').forEach(x => x.onclick = () => { newConv(); redraw(); });
    host.querySelectorAll('[data-ph]').forEach(x => x.onclick = () => { S.pop = 'hist'; redraw(); });
    host.querySelectorAll('[data-ar]').forEach(x => x.onclick = () => { S.area = x.dataset.ar; redraw(); });
    host.querySelectorAll('[data-qk]').forEach(x => x.onclick = () => runQuick((S.quick || []).find(q => q.id === x.dataset.qk)));
    const qin = $('#tlQin');
    if (qin) { qin.onsubmit = e => { e.preventDefault(); runQuick(S.ask, Object.fromEntries([...qin.querySelectorAll('input')].map(i => [i.name, i.value.trim()]))); }; $('#tlQx').onclick = () => { S.ask = null; redraw(); }; }
    host.querySelectorAll('[data-askai]').forEach(x => x.onclick = () => { const m = msgsOf()[+x.dataset.askai]; if (m && m.askAi && !off) ask(m.askAi, { forceAi: true, shown: 'Hỏi AI: ' + m.askAi }); });
    host.querySelectorAll('[data-more]').forEach(x => { if (off) { x.disabled = true; x.title = 'Cần Trợ lý AI – chưa sẵn sàng'; return; } x.onclick = () => { const m = msgsOf()[+x.dataset.more]; if (m && m.data) ask(`${m.data.phanTich}\n\n${quickText(m.data)}`, { shown: 'Phân tích thêm: ' + (m.data.tieuDe || m.hoi) }); }; });
    const grow = () => { ta.style.height = 'auto'; ta.style.height = Math.min(120, Math.max(36, ta.scrollHeight)) + 'px'; };
    ta.oninput = grow; grow();
    ta.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); fm.requestSubmit(); } };
    const vc = APP.voiceBind ? APP.voiceBind({ key: 'assist-' + mode, form: fm, ta, onAuto: () => fm.requestSubmit() }) : null;
    const mic = fm.querySelector('.vc-mic'); if (mic) fm.insertBefore(mic, $('#tlM'));
    // AI-29.6: đang đính tệp → câu hỏi tự do đi kèm tệp (máy chủ ghép ngữ cảnh tệp; công cụ tep_*).
    fm.onsubmit = e => { e.preventDefault(); const t = ta.value.trim(); if (!t || S.waiting || off) return; ta.value = ''; const f = AF() && AF().can(S.info) ? AF().current() : null; ask(t, { mode: vc && vc.take() ? 'VOICE' : null, fileId: f ? f.id : null, fileName: f ? f.name : null }); };
    if (AF()) AF().wire(host, { info: S.info, off: !!off, conv: () => curConv().id, msgs: msgsOf, isWaiting: () => S.waiting, setWaiting: b => { S.waiting = b; redraw(); }, redraw, ask: (t, o) => ask(t, o) });
    if (APP.voiceSpeakWire) APP.voiceSpeakWire(host, 'tlSpk', redraw);
    if (APP.voiceDecorate) APP.voiceDecorate(ms);
    APP.agentWire(ms, {
      onFollow: t => ask(t), find: corr => msgsOf().find(m => m.corr === corr), onVote: (corr, vote) => { C().patch(S.conv, corr, { vote }); redraw(); },
      onDeep: corr => { const list = msgsOf(), i = list.findIndex(m => m.corr === corr); const u = i > 0 ? list.slice(0, i).reverse().find(m => m.role === 'user') : null; if (u) { const t = String(u.content).replace(/^(Hỏi AI|Phân tích kỹ|Phân tích thêm): /, ''); ask(t, { tier: 'deep', shown: 'Phân tích kỹ: ' + t }); } },
    });
    if (mode === 'full') fit(host);
    if (!('ontouchstart' in window) && !S.waiting && !S.ask && !S.pop && !off) ta.focus();
    return c;
  }
  /** Màn toàn trang: cao vừa khung nhìn (trừ thanh trên của ứng dụng). */
  const fit = host => { const top = host.getBoundingClientRect().top + window.scrollY; host.style.height = Math.max(360, window.innerHeight - Math.max(0, top) - 12) + 'px'; };

  // ---------- Khung nổi ----------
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
    window.addEventListener('resize', () => { const p = root.querySelector('.tl-fl'); if (p) p.style.width = clampW(lsGet(W_KEY)) + 'px'; const f = document.querySelector('.tl-full'); if (f) fit(f); });
    return root;
  }
  // Esc: đóng menu nổi trước, rồi khung nổi; bấm ra ngoài menu nổi → đóng menu.
  document.addEventListener('keydown', e => {
    if (e.key !== 'Escape' || document.querySelector('.modal.overlay, .drawer-wrap')) return;
    if (S.pop) { S.pop = ''; redraw(); e.stopPropagation(); return; }
    if (S.open && S.mode === 'panel') { e.stopPropagation(); close(); }
  });
  document.addEventListener('click', e => { if (S.pop && !e.target.closest('.tl-pop, #tlH, #tlQ, #tlM')) { S.pop = ''; redraw(); } });
  const FAB_SVG = '<svg width="34" height="34" viewBox="0 0 40 40" aria-hidden="true"><line x1="20" y1="3" x2="20" y2="9" style="stroke:var(--net-fill,#4F6B1F)" stroke-width="2"/><circle cx="20" cy="3" r="2.5" style="fill:var(--net-fill,#4F6B1F)"/><rect x="7" y="9" width="26" height="22" rx="9" fill="#fff" style="stroke:var(--net-fill,#4F6B1F)" stroke-width="2"/><rect x="11" y="14" width="18" height="10" rx="5" fill="#1F2A1A"/><path class="as-eye" d="M14 19.5q2-2.5 4 0M22 19.5q2-2.5 4 0" stroke="#9AA391" stroke-width="2" fill="none" stroke-linecap="round"/></svg>';
  const fabHtml = () => { const n = (S.info && S.info.attention) || 0; return `<button type="button" class="as-fab" id="asFab" aria-label="Hỏi trợ lý${n ? ' – ' + n + ' việc cần chú ý' : ''}">${FAB_SVG}${n ? `<span class="as-badge">${n > 99 ? '99+' : n}</span>` : ''}<span class="as-tip">Hỏi trợ lý${n ? ' · ' + n + ' việc cần chú ý' : ''}</span></button>`; };
  function close() { S.open = false; S.pop = ''; S.ask = null; if (APP.voiceStop) APP.voiceStop(); draw(); }
  function draw() {
    if (!S.info || !S.info.canUse || !mount()) return;
    if (APP.current === SCREEN) { root.innerHTML = ''; return; } // màn Trợ lý toàn trang: không nút nổi
    if (!S.open) { root.innerHTML = fabHtml(); root.querySelector('#asFab').onclick = () => { S.open = true; S.hermes = undefined; draw(); }; S.redraw = null; return; }
    loadHermes(); loadQuick().then(() => { if (S.open && S.mode === 'panel') redraw(); });
    const w = clampW(lsGet(W_KEY));
    root.innerHTML = `${fabHtml()}<section class="tl tl-fl" role="dialog" aria-label="Trợ lý" style="width:${w}px"><div class="as-grip" id="asGrip" title="Kéo để đổi độ rộng (420 px – 50 % màn hình)"></div></section>`;
    const panel = root.querySelector('.tl-fl');
    S.redraw = () => { if (S.open && panel.isConnected) render(panel, 'panel'); };
    render(panel, 'panel');
    root.querySelector('#asFab').onclick = close;
    const grip = root.querySelector('#asGrip');
    grip.onpointerdown = e => {
      e.preventDefault(); grip.classList.add('drag'); grip.setPointerCapture && grip.setPointerCapture(e.pointerId);
      const mv = ev => { const v = clampW(window.innerWidth - 20 - ev.clientX); panel.style.width = v + 'px'; lsSet(W_KEY, v); };
      const up = () => { grip.classList.remove('drag'); grip.removeEventListener('pointermove', mv); grip.removeEventListener('pointerup', up); };
      grip.addEventListener('pointermove', mv); grip.addEventListener('pointerup', up);
    };
  }
  /** Mở khung nổi (nút "?" Hỏi trợ lý…); q = câu điền sẵn. agent (cũ) bỏ qua – một trợ lý. */
  APP.assistOpen = (agent, q) => { if (!S.info || !S.info.canUse) return false; if (APP.current === SCREEN) { const t = document.querySelector('#tlT'); if (t && q) t.value = q; return true; } S.open = true; draw(); const t = root.querySelector('#tlT'); if (t && q) t.value = q; return true; };

  // ---------- Màn toàn trang #/ai-bot-tro-ly?conv=&q=&quick= ----------
  APP.assistScreen = (el, p) => {
    p = p || {};
    S.open = false; S.pop = ''; if (root) root.innerHTML = '';
    el.innerHTML = '<section class="tl tl-full" aria-label="Trợ lý"><div class="muted small" style="padding:16px">Đang tải…</div></section>';
    const host = el.querySelector('.tl-full');
    (S.info ? Promise.resolve() : refreshInfo()).then(() => {
      if (!host.isConnected) return;
      if (!S.info || !S.info.canUse) { host.innerHTML = '<div class="notice warn" style="margin:16px">Anh / chị chưa được cấp quyền dùng Trợ lý. Liên hệ quản trị hệ thống.</div>'; return; }
      host.innerHTML = '';
      if (p.conv) { if (C().get(p.conv)) { S.conv = p.conv; ssSet(CUR_KEY, p.conv); } else UI.toast('Cuộc trò chuyện đã hết trong phiên trình duyệt này – mở cuộc mới', 'warn'); }
      S.hermes = undefined; loadHermes();
      S.redraw = () => { if (host.isConnected) render(host, 'full'); };
      render(host, 'full');
      if (p.q) { const t = host.querySelector('#tlT'); if (t) t.value = p.q; }
      loadQuick().then(list => { if (!host.isConnected) return; const q = p.quick && list.find(z => z.id === p.quick); p.quick = ''; if (q) runQuick(q); else redraw(); });
    });
  };

  function refreshInfo() {
    if (!Store.isLive) return Promise.resolve();
    return S.loading || (S.loading = Store.query('Agent/GetAssistantPanel').then(x => { S.info = x.ok ? x.data : { canUse: false }; S.loading = null; S.at = Date.now(); }));
  }
  // Mỗi lần vẽ xong 1 màn: cập nhật "Đang xem", làm mới số việc cần chú ý mỗi 5 phút.
  const prev = APP.afterRender;
  APP.afterRender = (el, id) => {
    if (prev) prev(el, id);
    if (S.screen !== id) { S.screen = id; S.pop = ''; }
    const stale = !S.info || Date.now() - (S.at || 0) > 300000;
    (stale ? refreshInfo() : Promise.resolve()).then(() => draw());
  };
})();
