/* AI-29 (D-216; mockup mot-tro-ly bản 5): TRỢ LÝ PHÂN TÍCH TỆP – đính tệp Excel / CSV ở màn Trợ lý + khung nổi (dùng chung ai-assist.js).
 * Chỉ người có quyền "Trợ lý phân tích tệp" (ai-phan-tich-tep – Agent/GetAssistantPanel → canFile) thấy nút đính tệp; máy chủ kiểm lại mọi lệnh.
 * - Nút ghim / kéo thả tệp (.xlsx, .csv ≤ FileMaxMb MB) → Agent/UploadFile (máy chủ kiểm loại tệp thật, macro, mật khẩu, bom nén) → thẻ tệp "N sheet, M dòng" + ✕.
 * - Dòng báo: cột bị che (số điện thoại, CCCD, tài khoản…) + "chỉ mình bạn xem được, tự xóa sau N ngày". Cột lương / thu nhập → hộp hỏi (Agent/ConfirmFile).
 * - 3 nút: Kiểm lỗi trong tệp · Đối soát doanh thu · Tìm nguyên nhân lãi giảm → Agent/AnalyzeFile: MÁY CHỦ TÍNH SỐ (0 token), giao diện vẽ thẻ kết quả:
 *   tiêu đề, dòng dẫn, lưu ý, bảng có nhãn mức (Chắc chắn / Nghi vấn / Cần hỏi thêm), dòng tổng, Nên làm, "Tải Excel đã đánh dấu",
 *   "Tạo N việc" (mở lần lượt form Giao việc điền sẵn – người dùng bấm mới lưu), "Phân tích thêm" (hỏi AI kèm tệp – công cụ tep_*), dòng nguồn.
 * - Câu hỏi tự do khi đang đính tệp → Agent/Chat kèm fileId (máy chủ ghép ngữ cảnh tệp, model mạnh). */
(function () {
  const U = UTIL, esc = U.esc;
  const KEY = 'dc-assist-file';
  const SC = [
    ['loi', 'Kiểm lỗi trong tệp', 'Kiểm tra tệp này xem sai ở đâu'],
    ['doi-soat', 'Đối soát doanh thu', 'Đối soát doanh thu trong tệp với hệ thống, vì sao lệch?'],
    ['lai', 'Tìm nguyên nhân lãi giảm', 'Vì sao lãi tháng này giảm so với tháng trước?'],
  ];
  const LV = { 'Chắc chắn': 't-bad', 'Nghi vấn': 't-warn', 'Cần hỏi thêm': 't-off' };
  const SVG = d => `<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${d}"/></svg>`;
  const IC = {
    clip: SVG('M20 11.5l-7.6 7.6a5 5 0 0 1-7.1-7.1l8.1-8.1a3.3 3.3 0 0 1 4.7 4.7l-8.1 8.1a1.7 1.7 0 0 1-2.4-2.4l7.4-7.4'),
    x: SVG('M6 6l12 12M18 6L6 18'), dl: SVG('M12 4v11M7 11l5 5 5-5M5 20h14'), task: SVG('M5 5h14v14H5zM9 12l2 2 4-4'),
    more: SVG('M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM16 16l4 4M11 8v6M8 11h6'), file: SVG('M7 3h7l5 5v13H7zM14 3v5h5M10 13h6M10 17h6'),
  };
  const ss = { get: () => { try { return JSON.parse(sessionStorage.getItem(KEY) || 'null'); } catch (e) { return null; } }, set: v => { try { if (v) sessionStorage.setItem(KEY, JSON.stringify(v)); else sessionStorage.removeItem(KEY); } catch (e) { /* bỏ qua */ } } };
  const F = { file: ss.get(), busy: '' };
  const setFile = f => { F.file = f || null; ss.set(F.file); };
  const nowIso = () => { const d = new Date(); return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 19); };

  /** Tiền: ≥ 1 triệu → "−42 triệu" (1 số lẻ), còn lại "−18.000 đ"; dấu trừ chuẩn. */
  const money = v => {
    if (v === null || v === undefined || v === '') return '';
    const n = Number(v); if (isNaN(n)) return esc(v);
    const a = Math.abs(n), s = n < 0 ? '−' : n > 0 ? '+' : '';
    return s + (a >= 1e6 ? U.num(a / 1e6, a >= 1e8 ? 0 : 1) + ' triệu' : U.num(a, 0) + ' đ');
  };
  const sizeText = b => b >= 1048576 ? U.num(b / 1048576, 1) + ' MB' : U.num(Math.max(1, Math.round(b / 1024)), 0) + ' KB';
  const lvTag = l => l ? `<span class="aa-tag ${LV[l] || 't-off'}">${esc(l)}</span>` : '';

  const can = info => !!(info && info.canUse && info.canFile);
  /** Nút ghim trong hộp hỏi (+ ô chọn tệp ẩn). */
  const btn = info => can(info) ? `<button type="button" class="tl-ib" id="afPick" title="Đính tệp Excel, CSV (tối đa ${esc(info.fileMaxMb || 20)} MB)" aria-label="Đính tệp">${IC.clip}</button><input type="file" id="afIn" accept=".xlsx,.csv" hidden>` : '';
  /** Vùng trên hộp hỏi: đang đọc tệp · thẻ tệp + 3 nút + dòng báo. */
  function bar(info, waiting) {
    if (!can(info)) return '';
    if (F.busy) return `<div class="af-att"><div class="af-chip af-busy" role="status"><span class="af-spin" aria-hidden="true"></span><span class="ell">${esc(F.busy)}</span></div></div>`;
    const f = F.file; if (!f) return '';
    const masked = (f.maskedColumns || []), hidden = f.sensitiveOk ? [] : (f.sensitiveColumns || []);
    const cols = list => list.slice(0, 3).map(c => '"' + esc(String(c).split(' › ').pop()) + '"').join(', ') + (list.length > 3 ? ` và ${list.length - 3} cột khác` : '');
    const warn = [masked.length ? `Tệp có cột ${cols(masked)}: trợ lý sẽ che ${masked.length > 1 ? 'các cột này' : 'cột này'}.` : '',
      hidden.length ? `Cột ${cols(hidden)} chưa được dùng – <button type="button" class="af-lnk" id="afSens">cho phép dùng</button>.` : '',
      `Tệp chỉ mình bạn xem được, tự xóa sau ${esc(info.fileDays || 7)} ngày.`].filter(Boolean).join(' ');
    return `<div class="af-att"><div class="af-chip">${IC.file}<b class="ell" title="${esc(f.name)}">${esc(f.name)}</b><span class="small muted af-h">${U.num(f.sheets || 0, 0)} sheet, ${U.num(f.rows || 0, 0)} dòng · ${sizeText(f.size || 0)}</span><span class="tl-sp"></span><button type="button" class="tl-ib" id="afDel" title="Bỏ tệp" aria-label="Bỏ tệp">${IC.x}</button></div>
      <div class="af-sc" role="group" aria-label="Việc với tệp">${SC.map(([k, n]) => `<button type="button" class="btn sm" data-afsc="${k}" ${waiting ? 'disabled' : ''}>${esc(n)}</button>`).join('')}</div>
      <div class="af-warn small">${warn}</div>${(f.notes || []).length ? `<div class="af-warn small muted">${f.notes.slice(0, 2).map(esc).join(' · ')}</div>` : ''}</div>`;
  }

  /** Thẻ kết quả 1 kịch bản (role 'file' trong cuộc trò chuyện). i = vị trí tin; off = AI chưa sẵn sàng (khóa "Phân tích thêm"). */
  function card(m, i, off) {
    const a = m.data || {}, loi = a.layout === 'loi';
    const head = loi ? [['Vấn đề'], ['Đang ghi', 'num af-h'], ['Đề xuất', 'num'], ['Mức']] : [['Nguyên nhân'], [a.layout === 'lai' ? 'Ảnh hưởng' : 'Lệch', 'num'], ['Căn cứ', 'af-h'], ['Mức']];
    const cell = r => r.cell ? `<span class="af-cell">Ô ${esc(r.cell)}</span>` : '';
    const row = r => loi ? [esc(r.issue) + cell(r), esc(r.current || ''), esc(r.proposed || ''), lvTag(r.level)]
      : [esc(r.issue) + cell(r), money(r.amount), esc(r.basis || ''), lvTag(r.level)];
    const rows = (a.rows || []), tot = a.total ? (loi ? null : [`<b>${esc(a.total.issue || 'Tổng')}</b>`, `<b>${money(a.total.amount)}</b>`, '', '']) : null;
    const table = rows.length ? `<div class="table-wrap af-tw"><table class="dc-table af-t"><thead><tr>${head.map(h => `<th class="${h[1] || ''}">${h[0]}</th>`).join('')}</tr></thead><tbody>${rows.map(r => `<tr>${row(r).map((c, k) => `<td class="${head[k][1] || ''}">${c}</td>`).join('')}</tr>`).join('')}${tot ? `<tr class="af-tot">${tot.map((c, k) => `<td class="${head[k][1] || ''}">${c}</td>`).join('')}</tr>` : ''}</tbody></table></div>` : '';
    const asks = (a.asks || []).length ? `<div class="af-asks small"><b>Cần anh / chị xác nhận tên khách:</b>${a.asks.slice(0, 5).map((q, k) => `<div class="af-ask"><span class="ell">«${esc(q.fileName)}» (${money(q.fileAmount)})${q.suggestName ? ` – có phải <b>${esc(q.suggestName)}</b>?` : ' – chưa khớp khách nào'}</span>${q.suggestCode ? `<button type="button" class="btn sm" data-afmap="${i}:${k}">Đúng, ghép</button>` : ''}</div>`).join('')}</div>` : '';
    const notes = (a.notes || []).length ? `<div class="aa-call c-warn">⚠ <span>${a.notes.slice(0, 4).map(esc).join(' · ')}</span></div>` : '';
    const open = a.openLink && (APP.FN || {})[a.openLink] && Store.perm(a.openLink).access !== false ? `<a class="btn sm aa-open" href="${esc(APP.href(a.openLink))}">${esc(a.openLabel || 'Mở màn')} ↗</a>` : '';
    const tasks = (a.tasks || []).length;
    const t = m.at ? String(m.at).slice(11, 16) : '';
    return `<div class="aa-ans af-ans" data-afi="${i}"><h5 class="aa-h">${esc(a.title || 'Kết quả')}</h5>${a.lead ? `<p>${esc(a.lead)}</p>` : ''}${notes}${table}${asks}
      ${a.nextStep ? `<p><b>Nên làm:</b> ${esc(a.nextStep)}</p>` : ''}
      <div class="af-act">${a.marked && a.fileId ? `<button type="button" class="btn sm" data-afdl="${esc(a.fileId)}">${IC.dl} Tải Excel đã đánh dấu</button>` : ''}${tasks ? `<button type="button" class="btn sm" data-aftask="${i}">${IC.task} Tạo ${U.num(tasks, 0)} việc</button>` : ''}<button type="button" class="btn sm" data-afmore="${i}" ${off ? 'disabled title="Cần Trợ lý AI – chưa sẵn sàng"' : ''}>${IC.more} Phân tích thêm</button></div>
      <div class="aa-foot"><span class="aa-src ell">${esc(a.source || 'Tệp của bạn')}${t ? ' · ' + esc(t) : ''}${a.ms != null ? ' · máy tính, không dùng AI' : ''}</span><span style="flex:1"></span>${open}</div></div>`;
  }

  /** Câu tóm tắt kết quả máy tính đưa cho AI khi bấm "Phân tích thêm" (AI chỉ nhận định trên số đã tính – D-216 c). */
  const brief = a => [a.title, a.lead, ...(a.rows || []).slice(0, 12).map(r => `- ${r.issue}${r.cell ? ' (' + r.cell + ')' : ''}: ${r.amount != null ? money(r.amount) : (r.current || '') + (r.proposed ? ' → ' + r.proposed : '')} [${r.level || ''}]`)].filter(Boolean).join('\n');

  function upload(file, ctx) {
    const info = ctx.info, max = (info.fileMaxMb || 20) * 1048576, ext = String(file.name || '').toLowerCase().split('.').pop();
    if (!['xlsx', 'csv'].includes(ext)) { UI.toast('Chỉ nhận tệp Excel (.xlsx) hoặc CSV – tệp .xls cũ: mở bằng Excel, lưu thành .xlsx', 'warn'); return; }
    if (file.size > max) { UI.toast(`Tệp lớn hơn ${info.fileMaxMb || 20} MB – tách bớt sheet / dòng rồi tải lại`, 'warn'); return; }
    F.busy = `Đang đọc ${file.name}…`; ctx.redraw();
    const fd = new FormData(); fd.append('file', file);
    Store.act('Agent/UploadFile', { json: fd, quiet: true }).then(r => {
      F.busy = '';
      if (!r.ok) { UI.toast(esc(r.message || 'Không đọc được tệp'), 'err'); ctx.redraw(); return; }
      setFile(r.data); ctx.redraw();
      if ((r.data.sensitiveColumns || []).length && !r.data.sensitiveOk) askSensitive(ctx);
    });
  }
  function askSensitive(ctx) {
    const f = F.file; if (!f) return;
    const list = (f.sensitiveColumns || []).slice(0, 6).map(c => `<li>${esc(c)}</li>`).join('');
    UI.confirm(`Tệp có cột lương / thu nhập hoặc thông tin cá nhân:<ul>${list}</ul>Trợ lý <b>chưa dùng</b> các cột này. Cho phép dùng khi kiểm tệp? (Số vẫn chỉ hiện cho chính anh / chị, tệp tự xóa sau ${esc(ctx.info.fileDays || 7)} ngày.)`,
      () => Store.act('Agent/ConfirmFile', { form: { id: f.id }, quiet: true }).then(r => { if (!r.ok) { UI.toast(esc(r.message || 'Chưa ghi được'), 'err'); return; } setFile(r.data); UI.toast('Đã cho phép dùng các cột này', 'ok'); ctx.redraw(); }),
      { title: 'Cột nhạy cảm trong tệp', ok: 'Cho phép dùng' });
  }
  /** Chạy 1 kịch bản: tin người hỏi + thẻ kết quả (hoặc lỗi) vào cuộc hiện tại. */
  function run(sc, ctx, map) {
    const f = F.file, def = SC.find(x => x[0] === sc); if (!f || !def || ctx.isWaiting()) return;
    const conv = ctx.conv();
    APP.agentConv.push(conv, { role: 'user', content: def[2], file: f.name, at: nowIso() });
    ctx.setWaiting(true);
    Store.act('Agent/AnalyzeFile', { json: { fileId: f.id, scenario: sc, map: map || null }, quiet: true }).then(r => {
      if (!r.ok && /Không tìm thấy tệp/.test(r.message || '')) setFile(null);
      APP.agentConv.push(conv, r.ok ? { role: 'file', sc, fileId: f.id, map: map || null, data: r.data, at: nowIso() } : { role: 'assistant', err: true, content: '⚠ ' + (r.message || 'Chưa phân tích được tệp'), at: nowIso() });
      if (r.ok && r.data && r.data.marked) setFile(Object.assign({}, F.file, { hasMarked: true }));
      ctx.setWaiting(false);
    });
  }
  /** Mở lần lượt form Giao việc điền sẵn (người dùng bấm Lưu từng việc; Hủy = dừng). */
  function tasks(list) {
    if (!APP.workTaskAssign) { UI.toast('Tính năng chưa được nâng cấp. Vui lòng liên hệ quản trị viên.', 'warn'); return; }
    const next = k => { if (k >= list.length) { if (list.length > 1) UI.toast(`Đã mở đủ ${list.length} việc`, 'ok'); return; } APP.workTaskAssign(() => next(k + 1), { title: list[k].title, description: list[k].description }); };
    next(0);
  }

  /** Gắn sự kiện. ctx = { info, conv(): id, msgs(): [], isWaiting(), setWaiting(b), redraw(), ask(text, o), off } */
  function wire(host, ctx) {
    if (!can(ctx.info)) return;
    const $ = s => host.querySelector(s), inp = $('#afIn');
    if ($('#afPick') && inp) { $('#afPick').onclick = () => { if (!F.busy) inp.click(); }; inp.onchange = () => { const fl = inp.files && inp.files[0]; inp.value = ''; if (fl) upload(fl, ctx); }; }
    host.querySelectorAll('[data-afpick]').forEach(x => x.onclick = () => { if (!F.busy && inp) inp.click(); }); // điện thoại: nút ghim nằm trong menu ⋯
    if ($('#afDel')) $('#afDel').onclick = () => { const f = F.file; setFile(null); ctx.redraw(); if (f) Store.act('Agent/DeleteFile?id=' + encodeURIComponent(f.id), { method: 'DELETE', quiet: true }); };
    if ($('#afSens')) $('#afSens').onclick = () => askSensitive(ctx);
    host.querySelectorAll('[data-afsc]').forEach(b => b.onclick = () => run(b.dataset.afsc, ctx));
    const msgOf = i => ctx.msgs()[+i];
    host.querySelectorAll('[data-afdl]').forEach(b => b.onclick = () => Store.download('Agent/DownloadMarkedFile', { id: b.dataset.afdl }));
    host.querySelectorAll('[data-aftask]').forEach(b => b.onclick = () => { const m = msgOf(b.dataset.aftask); if (m && m.data) tasks(m.data.tasks || []); });
    host.querySelectorAll('[data-afmore]').forEach(b => b.onclick = () => {
      const m = msgOf(b.dataset.afmore); if (!m || !m.data || ctx.off) return;
      const fid = F.file && F.file.id === m.fileId ? m.fileId : null;
      ctx.ask(`Phân tích thêm kết quả máy tính đã tính dưới đây (không tính lại số, chỉ nhận định và gợi ý việc nên làm):\n${brief(m.data)}`, { fileId: fid, tier: 'deep', shown: 'Phân tích thêm: ' + (m.data.title || '') });
    });
    host.querySelectorAll('[data-afmap]').forEach(b => b.onclick = () => {
      const [i, k] = b.dataset.afmap.split(':'), m = msgOf(i), q = m && m.data && (m.data.asks || [])[+k]; if (!q || !q.suggestCode) return;
      const map = Object.assign({}, m.map || {}, { [q.fileName]: q.suggestCode });
      if (F.file && F.file.id === m.fileId) run(m.sc, ctx, map); else UI.toast('Tệp đã bỏ – đính lại tệp rồi đối soát', 'warn');
    });
    // Kéo thả tệp vào khung trợ lý.
    host.ondragover = e => { if (e.dataTransfer && [...(e.dataTransfer.types || [])].includes('Files')) { e.preventDefault(); host.classList.add('af-drag'); } };
    host.ondragleave = e => { if (!host.contains(e.relatedTarget)) host.classList.remove('af-drag'); };
    host.ondrop = e => { host.classList.remove('af-drag'); const fl = e.dataTransfer && e.dataTransfer.files && e.dataTransfer.files[0]; if (!fl) return; e.preventDefault(); if (!F.busy) upload(fl, ctx); };
  }

  APP.assistFile = { can, btn, bar, card, wire, current: () => F.file, icon: IC.file, clip: IC.clip };
})();
