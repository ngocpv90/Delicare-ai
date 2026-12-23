/* AI-27 (D-160): hỏi trợ lý bằng giọng nói + đọc to câu trả lời – dùng nhận / đọc giọng nói CÓ SẴN của trình duyệt (Web Speech API), không thư viện, không máy chủ riêng.
 * - window.DCVOICE: hàm thuần (không đụng DOM – test: node --test tools/ui-check/voice-text.test.mjs)
 *     speechText(markdown) → chữ để đọc to (bỏ khối ``` kpi / callout / sources / followups, bảng, link, ký hiệu Markdown, emoji; mỗi dòng thành 1 câu)
 *     sentences(text, max) → chia câu ≤ max ký tự để đọc mượt (Chrome cắt câu đọc dài ~15 giây)
 *     merge(base, final, interim) → chữ trong ô khi đang nghe: chữ đã gõ trước + chữ chốt + chữ tạm (cách 1 dấu cách)
 * - APP.voiceBind({ key, form, ta, onAuto }) → { take() }: gắn nút 🎤 (tròn 44 px, trước nút Gửi) + dòng gợi ý dưới ô (Đang nghe… m:ss / Đã chuyển… / chưa cấp quyền micro).
 *     Chữ chốt ghép vào ô (giữ chữ đã gõ), chữ tạm hiện nghiêng mờ; tự dừng khi im ~2 giây hoặc 60 giây; Ctrl + Space bật / tắt; KHÔNG tự gửi (trừ khi bật "Tự gửi khi nói xong").
 *     Giữ chữ đang soạn khi khung vẽ lại (câu trả lời về). take() lúc gửi → true nếu câu có phần nói (gửi kèm inputMode = VOICE) và xóa bản nháp.
 * - APP.voiceSpeakBtn(id) / APP.voiceSpeakWire(root, redraw) – nút 🔈 Đọc to đầu khung (mặc định tắt, nhớ trên máy); máy không có giọng vi-VN → thay bằng chú thích.
 * - APP.voiceSpeakAnswer(corr, markdown) – đọc câu trả lời mới khi Đọc to đang bật; APP.voiceDecorate(root) – nút "⏸ Đang đọc… bấm để dừng" trong thẻ trả lời.
 * - APP.voiceStop() – dừng nghe + dừng đọc (đóng khung, bấm 🎤, gửi câu mới).
 * Riêng tư (D-160 f): Chrome / Edge gửi âm thanh lên dịch vụ nhận giọng nói của trình duyệt; hệ thống không ghi âm, không lưu âm thanh. */
(function (root) {
  const EMOJI = /[\u{1F000}-\u{1FAFF}\u{2600}-\u{27BF}\u{2B00}-\u{2BFF}\u{2190}-\u{21FF}\u{2300}-\u{23FF}\u{25A0}-\u{25FF}\u{FE0F}\u{200D}\u{20E3}]/gu;
  function speechText(md) {
    let s = String(md || '').replace(/\r/g, '');
    s = s.replace(/```[\s\S]*?```/g, '\n').replace(/```[\s\S]*$/, '\n');             // khối kpi / callout / nguồn / gợi ý / mã (cả khối chưa đóng)
    s = s.split('\n').filter(l => !/^\s*\|/.test(l) && !/^\s*[-=*_]{3,}\s*$/.test(l)).join('\n'); // bảng, đường kẻ
    s = s.replace(/!\[[^\]]*\]\([^)]*\)/g, '').replace(/\[([^\]]+)\]\([^)]*\)/g, '$1').replace(/<[^>]+>/g, ' ');
    s = s.replace(/https?:\/\/\S+/g, '').replace(/`([^`]*)`/g, '$1');
    s = s.replace(/^\s{0,3}#{1,6}\s*/gm, '').replace(/^\s*>\s?/gm, '').replace(/^\s*(?:[-*+•]|\d+[.)])\s+/gm, '');
    s = s.replace(/(\*\*|__|~~)(\S(?:[\s\S]*?\S)?)\1/g, '$2').replace(/(^|[\s(])[*_](\S(?:[^*_\n]*?\S)?)[*_](?=[\s).,;:!?]|$)/g, '$1$2');
    s = s.replace(/[*_~#`|]+/g, ' ').replace(EMOJI, '');
    return s.split('\n').map(l => l.replace(/\s+/g, ' ').trim()).filter(l => /[\p{L}\p{N}]/u.test(l))
      .map(l => (/[.!?…:;,]$/.test(l) ? l : l + '.')).join(' ').replace(/\s+([.,;:!?])/g, '$1').trim();
  }
  function sentences(text, max = 180) {
    const out = [];
    String(text || '').split(/(?<=[.!?…;])\s+/).forEach(p => {
      p = p.trim(); if (!p) return;
      while (p.length > max) { let i = p.lastIndexOf(', ', max); if (i < max / 3) i = p.lastIndexOf(' ', max); if (i < 1) i = max; out.push(p.slice(0, i + 1).trim()); p = p.slice(i + 1).trim(); }
      const last = out[out.length - 1];
      if (last && last.length + p.length + 1 <= max && last.length < 40) out[out.length - 1] = last + ' ' + p; else if (p) out.push(p);
    });
    return out;
  }
  const merge = (base, fin, interim) => {
    const b = String(base || ''), add = (String(fin || '') + String(interim || '')).trim();
    return add ? b + (b && !/\s$/.test(b) ? ' ' : '') + add : b;
  };
  root.DCVOICE = { speechText, sentences, merge };

  if (typeof APP === 'undefined' || typeof UI === 'undefined') return; // node test chỉ cần DCVOICE
  const esc = UI.esc || (s => String(s == null ? '' : s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]));
  const lsGet = k => { try { return localStorage.getItem(k); } catch (e) { return null; } };
  const lsSet = (k, v) => { try { localStorage.setItem(k, v); } catch (e) { /* chế độ riêng tư – bỏ qua */ } };
  const AUTO_KEY = 'dc-voice-auto', READ_KEY = 'dc-voice-read', SILENCE = 2000, MAX_MS = 60000;
  const Rec = root.SpeechRecognition || root.webkitSpeechRecognition;
  const canListen = () => !!Rec;
  const secure = () => root.isSecureContext !== false;

  // ---------- Nhận giọng nói ----------
  const ST = { key: null, rec: null, t0: 0, tick: null, quiet: null, cap: null, base: '', fin: '', interim: '', state: {}, err: {} };
  const BOUND = {}, DRAFT = {};
  const cur = k => BOUND[k] && BOUND[k].ta && BOUND[k].ta.isConnected ? BOUND[k] : null;
  const fmt = ms => { const s = Math.floor(ms / 1000); return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0'); };
  function paintText(k) {
    const b = cur(k); if (!b) return;
    b.ta.value = merge(ST.base, ST.fin, ST.interim);
    b.ta.classList.toggle('vc-int', !!ST.interim.trim());
    DRAFT[k] = { value: merge(ST.base, ST.fin, ''), voice: !!ST.fin.trim() || (DRAFT[k] && DRAFT[k].voice) };
    b.ta.style.height = 'auto'; b.ta.style.height = Math.min(b.ta.scrollHeight, 160) + 'px';
  }
  function paint(k) {
    const b = cur(k); if (!b) return;
    const st = ST.state[k] || 'idle', listening = ST.key === k && !!ST.rec;
    const mic = b.form.querySelector('.vc-mic');
    if (mic) {
      mic.classList.toggle('rec', listening); mic.disabled = st === 'deny';
      mic.innerHTML = listening ? '■' : (APP.assistIcon ? APP.assistIcon('mic') : '🎤'); mic.setAttribute('aria-pressed', listening ? 'true' : 'false');
      mic.setAttribute('aria-label', listening ? 'Dừng nghe' : 'Nói để nhập câu hỏi'); mic.title = listening ? 'Dừng nghe (Ctrl + Space)' : 'Nói để nhập câu hỏi (Ctrl + Space)';
    }
    b.form.classList.toggle('vc-on', listening);
    const h = b.hint; if (!h) return;
    h.classList.toggle('vc-idle', !listening && st === 'idle'); // AI-28.6: hộp hỏi của Trợ lý ẩn dòng gợi ý lúc chưa nói (mockup bản 5)
    const auto = lsGet(AUTO_KEY) === '1';
    const autoBox = `<label class="vc-auto"><input type="checkbox" data-vc-auto ${auto ? 'checked' : ''}> Tự gửi khi nói xong</label>`;
    if (listening) h.innerHTML = `<span class="vc-l"><span class="vc-wave" aria-hidden="true"><i></i><i></i><i></i><i></i><i></i></span><b class="vc-red">Đang nghe… <span data-vc-time>${fmt(Date.now() - ST.t0)}</span></b></span><span class="vc-r">Nói xong tự dừng · bấm ■ để dừng</span>`;
    else if (st === 'done') h.innerHTML = `<span class="vc-l vc-ok">✓ Đã chuyển giọng nói thành chữ – sửa nếu cần rồi Gửi</span>${autoBox}`;
    else if (st === 'deny') h.innerHTML = `<div class="vc-warn">${esc(ST.err[k] || '')}</div><span class="vc-l">Vẫn gõ chữ được bình thường</span>`;
    else if (st === 'msg') h.innerHTML = `<span class="vc-l vc-warnt">${esc(ST.err[k] || '')}</span>${autoBox}`;
    else h.innerHTML = `<span class="vc-l">🎤 Bấm micro để nói · Enter để gửi</span>${autoBox}`;
    const a = h.querySelector('[data-vc-auto]'); if (a) a.onchange = () => lsSet(AUTO_KEY, a.checked ? '1' : '0');
  }
  function clearTimers() { clearInterval(ST.tick); clearTimeout(ST.quiet); clearTimeout(ST.cap); ST.tick = ST.quiet = ST.cap = null; }
  function stopListen(abort) {
    const r = ST.rec; if (!r) return;
    clearTimers();
    try { abort ? r.abort() : r.stop(); } catch (e) { /* đã dừng */ }
  }
  function start(k) {
    const b = cur(k); if (!b) return;
    if (ST.rec) { const same = ST.key === k; stopListen(); if (same) return; }
    speakStop();
    if (!secure()) { ST.state[k] = 'deny'; ST.err[k] = 'Micro chỉ dùng được khi mở hệ thống bằng địa chỉ https (hoặc localhost). Mở bằng https rồi thử lại.'; paint(k); return; }
    let r; try { r = new Rec(); } catch (e) { ST.state[k] = 'msg'; ST.err[k] = 'Trình duyệt không mở được nhận giọng nói – gõ chữ bình thường.'; paint(k); return; }
    r.lang = 'vi-VN'; r.interimResults = true; r.continuous = false; r.maxAlternatives = 1;
    Object.assign(ST, { key: k, rec: r, t0: Date.now(), base: b.ta.value, fin: '', interim: '' });
    ST.state[k] = 'rec'; ST.err[k] = '';
    const quiet = () => { clearTimeout(ST.quiet); ST.quiet = setTimeout(() => stopListen(), SILENCE); };
    r.onresult = e => {
      let fin = '', interim = '';
      for (let i = 0; i < e.results.length; i++) { const t = e.results[i][0] ? e.results[i][0].transcript : ''; if (e.results[i].isFinal) fin += t; else interim += t; }
      ST.fin = fin; ST.interim = interim; paintText(k); quiet();
    };
    r.onerror = e => {
      const c = e && e.error;
      if (c === 'not-allowed' || c === 'service-not-allowed') { ST.state[k] = 'deny'; ST.err[k] = 'Chưa được dùng micro. Bấm biểu tượng 🔒 cạnh địa chỉ trang → Micro → Cho phép, rồi thử lại.'; }
      else if (c === 'audio-capture') { ST.state[k] = 'deny'; ST.err[k] = 'Không tìm thấy micro trên máy – cắm / bật micro rồi tải lại trang.'; }
      else if (c === 'network') { ST.state[k] = 'msg'; ST.err[k] = 'Mất kết nối dịch vụ nhận giọng nói – đã giữ chữ nhận được, thử lại sau.'; }
      else if (c === 'no-speech') { ST.state[k] = 'msg'; ST.err[k] = 'Chưa nghe thấy tiếng – bấm 🎤 rồi nói gần micro hơn.'; }
      else if (c === 'language-not-supported') { ST.state[k] = 'msg'; ST.err[k] = 'Trình duyệt chưa nhận được tiếng Việt – gõ chữ bình thường.'; }
    };
    r.onend = () => {
      clearTimers();
      const got = !!ST.fin.trim() || !!ST.interim.trim();
      if (ST.interim.trim()) { ST.fin = (ST.fin + ' ' + ST.interim).trim(); } // trình duyệt dừng trước khi chốt → giữ chữ tạm
      ST.interim = ''; paintText(k);
      ST.rec = null; ST.key = null;
      if (ST.state[k] === 'rec') ST.state[k] = got ? 'done' : 'idle';
      paint(k);
      const bb = cur(k);
      if (got && ST.state[k] === 'done' && lsGet(AUTO_KEY) === '1' && bb && bb.onAuto && bb.ta.value.trim()) bb.onAuto();
      else if (bb && !('ontouchstart' in root)) bb.ta.focus();
    };
    ST.tick = setInterval(() => { const t = cur(k) && cur(k).hint && cur(k).hint.querySelector('[data-vc-time]'); if (t) t.textContent = fmt(Date.now() - ST.t0); }, 500);
    ST.cap = setTimeout(() => stopListen(), MAX_MS);
    try { r.start(); } catch (e) { ST.rec = null; ST.key = null; clearTimers(); ST.state[k] = 'msg'; ST.err[k] = 'Không bật được micro – thử lại.'; }
    paint(k);
  }
  APP.voiceBind = ({ key, form, ta, onAuto }) => {
    const api = { take: () => { const d = DRAFT[key]; const v = !!(d && d.voice); if (ST.key === key) stopListen(true); delete DRAFT[key]; ST.state[key] = 'idle'; speakStop(); return v; } };
    if (!form || !ta) return api;
    if (!ta.value && DRAFT[key] && DRAFT[key].value) ta.value = DRAFT[key].value; // khung vẽ lại (câu trả lời về) – giữ chữ đang soạn
    ta.addEventListener('input', () => { const d = DRAFT[key] || { voice: false }; DRAFT[key] = { value: ta.value, voice: d.voice && !!ta.value.trim() }; });
    BOUND[key] = { form, ta, onAuto, hint: null };
    if (!canListen()) return api; // Firefox… → không có nút 🎤
    const sub = form.querySelector('[type="submit"]');
    const mic = document.createElement('button'); mic.type = 'button'; mic.className = 'vc-mic';
    form.insertBefore(mic, sub || null);
    const hint = document.createElement('div'); hint.className = 'vc-hint'; hint.setAttribute('aria-live', 'polite');
    form.insertAdjacentElement('afterend', hint); BOUND[key].hint = hint;
    mic.onclick = () => start(key);
    ta.addEventListener('keydown', e => { if (e.ctrlKey && (e.code === 'Space' || e.key === ' ')) { e.preventDefault(); start(key); } });
    if (ST.key === key && ST.rec) paintText(key);
    paint(key);
    return api;
  };

  // ---------- Đọc to ----------
  const TTS = root.speechSynthesis || null, SP = { corr: null, voice: null, ready: [] };
  const pickVoice = () => {
    if (!TTS) return null;
    const vs = TTS.getVoices() || [];
    return vs.find(v => /^vi[-_]VN$/i.test(v.lang) && /google|natural|online/i.test(v.name)) || vs.find(v => /^vi([-_]|$)/i.test(v.lang)) || null;
  };
  if (TTS) {
    SP.voice = pickVoice();
    const on = () => { const had = !!SP.voice; SP.voice = pickVoice(); if (!had && SP.voice) SP.ready.forEach(f => { try { f(); } catch (e) { /* khung đã đóng */ } }); };
    if (TTS.addEventListener) TTS.addEventListener('voiceschanged', on); else TTS.onvoiceschanged = on;
  }
  const readOn = () => lsGet(READ_KEY) === '1';
  function speakStop() {
    if (!TTS) return;
    const had = SP.corr; SP.corr = null;
    try { TTS.cancel(); } catch (e) { /* bỏ qua */ }
    if (had) document.querySelectorAll('.vc-play').forEach(x => x.remove());
  }
  APP.voiceStop = () => { stopListen(true); speakStop(); };
  APP.voiceSpeakBtn = id => {
    if (!TTS) return '';
    if (!SP.voice) return `<span class="vc-spk-na small muted" title="Máy / trình duyệt này chưa có giọng đọc tiếng Việt – không đọc to được. Cài giọng tiếng Việt (Cài đặt › Thời gian & ngôn ngữ › Giọng nói) hoặc dùng Chrome / Edge." tabindex="0">🔇<span class="vc-spk-t"> Chưa có giọng Việt</span></span>`;
    const on = readOn();
    return `<button type="button" class="btn sm vc-spk ${on ? 'on' : ''}" id="${id}" aria-pressed="${on}" title="Đọc to câu trả lời bằng giọng tiếng Việt của máy">${on ? '🔊' : '🔈'}<span class="vc-spk-t"> Đọc to</span></button>`;
  };
  APP.voiceSpeakWire = (box, id, redraw) => {
    if (TTS && !SP.voice && redraw && !SP.ready.includes(redraw)) { SP.ready.length = 0; SP.ready.push(redraw); }
    const b = box && box.querySelector('#' + id); if (!b) return;
    b.onclick = () => {
      const on = !readOn(); lsSet(READ_KEY, on ? '1' : '0');
      if (!on) speakStop();
      else { try { const u = new SpeechSynthesisUtterance(' '); u.volume = 0; TTS.speak(u); } catch (e) { /* mở khóa đọc trên iPhone – bỏ qua */ } }
      b.classList.toggle('on', on); b.setAttribute('aria-pressed', on); b.innerHTML = (on ? '🔊' : '🔈') + '<span class="vc-spk-t"> Đọc to</span>';
      UI.toast && UI.toast(on ? 'Đọc to đang bật – câu trả lời mới sẽ được đọc thành tiếng' : 'Đã tắt đọc to', 'ok');
    };
  };
  APP.voiceSpeakAnswer = (corr, md) => {
    if (!TTS || !SP.voice || !readOn() || !corr) return;
    const parts = sentences(speechText(md)); if (!parts.length) return;
    speakStop(); SP.corr = corr;
    parts.forEach((p, i) => {
      const u = new SpeechSynthesisUtterance(p); u.lang = SP.voice.lang || 'vi-VN'; u.voice = SP.voice; u.rate = 1;
      if (i === parts.length - 1) u.onend = u.onerror = () => { if (SP.corr === corr) { SP.corr = null; document.querySelectorAll('.vc-play').forEach(x => x.remove()); } };
      TTS.speak(u);
    });
    APP.voiceDecorate(document);
  };
  APP.voiceDecorate = box => {
    if (!SP.corr || !box) return;
    box.querySelectorAll('.aa-ans').forEach(a => {
      if (a.dataset.corr !== SP.corr || a.querySelector('.vc-play')) return;
      const b = document.createElement('button'); b.type = 'button'; b.className = 'vc-play'; b.textContent = '⏸ Đang đọc… bấm để dừng';
      b.onclick = () => speakStop();
      const ft = a.querySelector('.aa-foot'); if (ft) ft.insertAdjacentElement('beforebegin', b); else a.appendChild(b);
    });
  };
})(typeof window !== 'undefined' ? window : globalThis);
