/* PORTAL-BV-1 (D-234, anh duyệt 30/12/2026) – Nội dung trang khách › Bài viết. Mockup: docs/frontend-handoff/assets/bai-viet-trang-khach (5, 6, 7).
 * - Danh sách: tìm, lọc chuyên mục / trạng thái, Viết bài mới, Quản lý chuyên mục, Ẩn / Hiện (người duyệt). Bài đang hiện có bản sửa → hai nhãn.
 * - Viết bài (#/sal-portal-content?bai=<id | moi>): Tiptap qua DC_HOST.articleEditor (tải khi mở), tự lưu nháp, tệp kèm quyền xem / tải, xem trước, gửi duyệt.
 * - Duyệt bài (?duyet=<id>): đúng bài khách sẽ thấy + quyền từng tệp + phần thay đổi so với bản đang hiện.
 * API: PortalArticle/* · DocumentFile/Upload · ApprovalRequest/Decide. Ảnh và tệp của bản nháp đọc kèm đăng nhập (trang công khai trả 404) → đổi sang đường dẫn tạm khi hiện. */
(function () {
  const U = UTIL, I = U.icon, esc = U.esc;
  const HOST = () => window.DC_HOST;
  const PAGE = 'sal-portal-content', RES = 'PortalArticle';
  const IMG = /ArticleImage\?id=([0-9a-f-]{36})/i;
  const VIEW = 'VIEW', DOWN = 'DOWNLOAD';
  const ST = { DRAFT: ['Nháp', ''], PENDING: ['Chờ duyệt', 'orange'], RETURNED: ['Trả lại', 'red'], PUBLISHED: ['Đang hiện', 'green'], HIDDEN: ['Đã ẩn', ''] };
  const MODE = { VIEW: 'Chỉ cho xem', DOWNLOAD: 'Cho xem và tải về' };
  const tag = s => (ST[s] ? UI.tag(ST[s][0], ST[s][1]) : '');
  const pad = n => String(n).padStart(2, '0');
  const isoDay = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`;
  const dmy = v => { const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(String(v || '')); return m ? `${m[3]}/${m[2]}/${m[1]}` : ''; };
  const when = v => { const m = /T(\d{2}:\d{2})/.exec(String(v || '')); return (m ? m[1] + ', ' : '') + dmy(v); };
  const clock = () => { const d = new Date(); return pad(d.getHours()) + ':' + pad(d.getMinutes()); };
  const size = n => (n == null ? '' : n >= 1048576 ? (n / 1048576).toFixed(1).replace('.', ',') + ' MB' : Math.max(1, Math.round(n / 1024)) + ' KB');
  const person = s => String(s || '').replace(/\s*\([\w.@-]+\)$/, ''); // bỏ tên đăng nhập sau họ tên
  const go = q => APP.go(PAGE + (q ? '?' + q : '?tab=article'));
  const clean = m => {
    const s = String(m || '');
    if (/\(401\)/.test(s)) return 'Phiên đăng nhập đã hết. Vui lòng đăng nhập lại.';
    if (/\(403\)/.test(s)) return 'Tài khoản chưa được cấp quyền thao tác này.';
    if (/\(413\)/.test(s)) return 'Tệp quá lớn.';
    if (/\(5\d\d\)/.test(s) || !s) return 'Máy chủ đang bận. Vui lòng thử lại sau ít phút.';
    if (/Không kết nối/.test(s)) return 'Không kết nối được máy chủ. Kiểm tra mạng rồi thử lại.';
    return s.replace(/\s*\(\d{3}\)$/, '');
  };
  const act = (path, opt) => Store.act(path, Object.assign({ quiet: true }, opt)).then(r => Object.assign({}, r, { code: r.res && r.res.responseCode, message: r.ok ? r.message : clean(r.message) }));
  const err = m => UI.toast(esc(m), 'err');
  const kindOf = f => (f.kind === 'Ảnh' ? ['Ảnh', 'img'] : f.kind === 'PDF' ? ['PDF', ''] : [f.kind || 'Tệp', 'doc']);
  const fileSub = f => [f.kind || String(f.extension || '').replace('.', '').toUpperCase(), f.kind === 'PDF' && f.pageCount > 1 ? f.pageCount + ' trang' : '', size(f.fileSize)].filter(Boolean).join(' · ');

  // ---------- đường dẫn tạm của ảnh / trang tệp (giải phóng khi rời màn) ----------
  let blobs = new Map();
  const blobUrl = path => {
    if (!blobs.has(path)) blobs.set(path, Store.blob(path).then(b => { if (!b) { blobs.delete(path); return null; } return URL.createObjectURL(b); }));
    return blobs.get(path);
  };
  const freeBlobs = () => { blobs.forEach(p => p.then(u => u && URL.revokeObjectURL(u))); blobs = new Map(); };
  const imageUrl = (id, fileId) => blobUrl(`PortalArticle/GetImage?id=${id}&fileId=${fileId}`);
  const pageUrl = (id, f, n) => blobUrl(`PortalArticle/GetFilePage?id=${id}&fileId=${f.fileId}&mode=${f.mode}&page=${n}`);

  /** Đổ nội dung bài vào khung: dựng trong tài liệu rời (không tải ảnh), đổi ảnh sang đường dẫn tạm, bọc bảng vào khung cuộn. HTML đã qua bộ lọc của máy chủ hoặc khuôn trình soạn. */
  function fillBody(box, id, html) {
    const doc = new DOMParser().parseFromString(html || '', 'text/html');
    doc.body.querySelectorAll('img').forEach(i => { const m = IMG.exec(i.getAttribute('src') || ''); i.removeAttribute('src'); if (m) i.dataset.f = m[1]; else i.remove(); });
    doc.body.querySelectorAll('table').forEach(t => { const w = doc.createElement('div'); w.className = 'dc-scroll'; w.tabIndex = 0; t.replaceWith(w); w.append(t); });
    doc.body.querySelectorAll('a').forEach(a => { a.target = '_blank'; a.rel = 'noopener'; });
    box.replaceChildren(...[...doc.body.childNodes].map(n => document.importNode(n, true)));
    box.querySelectorAll('img[data-f]').forEach(i => imageUrl(id, i.dataset.f).then(u => { if (u) i.src = u; else i.alt = 'Không mở được ảnh'; }));
  }

  /** Bài đúng kiểu trang khách. opt.modes: hiện quyền của từng tệp (màn duyệt). */
  function renderArticle(box, id, v, opt = {}) {
    const files = v.listFile || [];
    const meta = `<p class="dc-art-meta">${esc(v.categoryName || 'Chưa chọn chuyên mục')} · ${opt.modes ? 'ngày đăng ' : ''}${esc(dmy(v.publishDate) || dmy(isoDay(new Date())))}</p>`, title = `<h1 class="dc-art-title">${esc(v.title || 'Chưa có tiêu đề')}</h1>`;
    box.innerHTML = `<div class="dc-art">${opt.modes ? meta + title : title + meta}<div class="dc-article"></div>
      ${files.length ? `<section class="dc-files"><h2>Tệp đính kèm (${files.length})</h2><ul>${files.map((f, n) => { const [k, c] = kindOf(f); return `<li class="dc-file"><span class="dc-file-kind ${c}">${esc(k)}</span>
        <span class="dc-file-main"><span class="dc-file-name">${esc(f.displayName || '')}</span><span class="dc-file-sub">${esc(fileSub(f))}</span>${f.error ? `<span class="dc-file-sub pa-err">${esc(f.error)}</span>` : ''}</span>
        <span class="dc-file-act">${f.pageCount > 0 ? `<button type="button" class="dc-fbtn" data-fv="${n}">Xem</button>` : ''}${opt.modes ? UI.tag(MODE[f.mode], f.mode === DOWN ? 'green' : '') : f.mode === DOWN ? '<span class="dc-fbtn main" aria-disabled="true">Tải về</span>' : '<span class="dc-only">Chỉ xem</span>'}</span></li>`; }).join('')}</ul></section>` : ''}</div>`;
    fillBody(box.querySelector('.dc-article'), id, v.bodyHtml);
    box.querySelectorAll('[data-fv]').forEach(b => b.onclick = () => viewFile(id, files[+b.dataset.fv]));
  }

  /** Xem tệp như khách thấy (tệp chỉ xem có chữ mờ trong ảnh trang). */
  function viewFile(id, f) {
    let n = 1, z = 1; const from = document.activeElement;
    const o = document.createElement('div'); o.className = 'dc-view dc-view-over'; o.setAttribute('role', 'dialog'); o.setAttribute('aria-modal', 'true'); o.setAttribute('aria-label', 'Xem tệp');
    o.innerHTML = `<div class="dc-view-head"><button type="button" class="dc-view-back">‹ Quay lại bài</button><div class="dc-view-name"><h1>${esc(f.displayName || '')}</h1><p>${f.mode === DOWN ? 'Khách xem và tải về được' : 'Tài liệu chỉ cho xem, không tải về'}</p></div>
      <div class="dc-view-ctl"><button type="button" data-p="-1" aria-label="Trang trước">‹</button><span data-n></span><button type="button" data-p="1" aria-label="Trang sau">›</button><button type="button" data-z="-1" aria-label="Thu nhỏ">−</button><span data-zt></span><button type="button" data-z="1" aria-label="Phóng to">+</button></div></div>
      <div class="dc-view-page" tabindex="0"></div>`;
    const box = o.querySelector('.dc-view-page');
    const width = () => Math.round(Math.min(700, box.clientWidth - (innerWidth <= 640 ? 16 : 32)) * z);
    const paint = () => {
      o.querySelector('[data-n]').textContent = `Trang ${n} / ${f.pageCount}`; o.querySelector('[data-zt]').textContent = Math.round(z * 100) + '%';
      o.querySelector('[data-p="-1"]').disabled = n <= 1; o.querySelector('[data-p="1"]').disabled = n >= f.pageCount;
      o.querySelector('[data-z="-1"]').disabled = z <= .5; o.querySelector('[data-z="1"]').disabled = z >= 3;
      const img = box.querySelector('img'); if (img) img.style.width = width() + 'px';
    };
    const load = () => {
      const want = n; box.innerHTML = '<div class="dc-view-msg">Đang tải…</div>'; box.scrollTop = 0; paint();
      pageUrl(id, f, n).then(u => { if (want !== n || !o.isConnected) return; box.innerHTML = u ? '' : '<div class="dc-view-msg">Không mở được trang này. Vui lòng thử lại.</div>'; if (u) { const i = new Image(); i.alt = `${f.displayName || ''}, trang ${n}`; i.src = u; box.append(i); paint(); } });
    };
    const step = d => { const t = Math.min(f.pageCount, Math.max(1, n + d)); if (t !== n) { n = t; load(); } };
    const zoom = d => { z = Math.min(3, Math.max(.5, z + d * .25)); paint(); };
    const close = () => { document.removeEventListener('keydown', key, true); o.remove(); if (from && from.isConnected) from.focus(); };
    const key = e => {
      const k = { ArrowRight: () => step(1), PageDown: () => step(1), ArrowLeft: () => step(-1), PageUp: () => step(-1), '+': () => zoom(1), '=': () => zoom(1), '-': () => zoom(-1), Escape: close }[e.key];
      if (k && !e.ctrlKey && !e.metaKey) { e.preventDefault(); e.stopPropagation(); k(); }
    };
    o.querySelectorAll('[data-p]').forEach(b => b.onclick = () => step(+b.dataset.p)); o.querySelectorAll('[data-z]').forEach(b => b.onclick = () => zoom(+b.dataset.z));
    o.querySelector('.dc-view-back').onclick = close; document.addEventListener('keydown', key, true);
    document.body.append(o); load(); o.querySelector('.dc-view-back').focus();
  }

  // ================= Danh sách =================
  const L = { q: '', cat: '', st: '', page: 1, size: 20, seq: 0 };
  const listOf = x => x.list || (x.data && x.data.listData) || [];
  const loadCats = () => Store.query('PortalArticle/GetCategories', {}).then(x => (x.ok ? listOf(x) : []));

  function list(box, head) {
    const perm = Store.perm('sal-portal-article');
    if (perm.add && head && !head.querySelector('.pa-new')) {
      const b = document.createElement('button'); b.type = 'button'; b.className = 'btn primary pa-new'; b.innerHTML = I('plus') + ' Viết bài mới'; b.onclick = () => go('bai=moi'); head.append(b);
    }
    box.innerHTML = `<div class="toolbar dl-tool"><div class="dl-search">${I('search')}<input class="input" type="search" data-q placeholder="Tìm tiêu đề" aria-label="Tìm tiêu đề" value="${esc(L.q)}"></div>
      <select class="select" data-c aria-label="Chuyên mục"><option value="">Mọi chuyên mục</option></select>
      <select class="select" data-s aria-label="Trạng thái"><option value="">Mọi trạng thái</option>${Object.entries(ST).map(([k, v]) => `<option value="${k}" ${L.st === k ? 'selected' : ''}>${v[0]}</option>`).join('')}</select>
      ${perm.del ? '<button type="button" class="btn" data-cats>Quản lý chuyên mục</button>' : ''}</div><div data-rows><div class="empty">Đang tải…</div></div>`;
    const cs = box.querySelector('[data-c]');
    loadCats().then(c => { cs.insertAdjacentHTML('beforeend', c.map(x => `<option value="${esc(x.id)}" ${L.cat === x.id ? 'selected' : ''}>${esc(x.name)}</option>`).join('')); });
    const re = first => { if (first) L.page = 1; rows(box.querySelector('[data-rows]'), () => re()); };
    let t; const q = box.querySelector('[data-q]');
    q.oninput = () => { clearTimeout(t); t = setTimeout(() => { L.q = q.value.trim(); re(true); }, 300); };
    cs.onchange = () => { L.cat = cs.value; re(true); };
    const ss = box.querySelector('[data-s]'); ss.onchange = () => { L.st = ss.value; re(true); };
    const cb = box.querySelector('[data-cats]'); if (cb) cb.onclick = () => categories(() => list(box, head));
    re();
  }

  function rows(box, re) {
    const seq = ++L.seq, perm = Store.perm('sal-portal-article'), can = Store.canApprove('sal-portal-article');
    Store.query('PortalArticle/GetAll', { searchText: L.q, categoryId: L.cat, status: L.st, page: L.page, pageSize: L.size }).then(x => {
      if (!box.isConnected || seq !== L.seq) return;
      if (!x.ok) { box.innerHTML = `<div class="empty">${esc(clean(x.message))}<div class="mt"><button type="button" class="btn" data-re>Tải lại</button></div></div>`; box.querySelector('[data-re]').onclick = re; return; }
      const data = listOf(x), total = (x.res && x.res.totalRecords) || data.length;
      if (!data.length) { box.innerHTML = `<div class="empty">${L.q || L.cat || L.st ? 'Không có bài nào khớp bộ lọc.' : 'Chưa có bài viết nào.'}</div>`; return; }
      const editable = r => perm.edit && r.workStatus !== 'PENDING';
      box.innerHTML = `<div class="table-wrap"><table class="table dt pa-list"><thead><tr><th>Tiêu đề</th><th>Chuyên mục</th><th>Trạng thái</th><th class="num">Tệp</th><th>Ngày đăng</th><th>Thao tác</th></tr></thead><tbody>${data.map((r, n) => `<tr>
        <td class="pa-ti"><a href="${APP.href(`${PAGE}?${editable(r) ? 'bai' : 'duyet'}=${r.id}`)}">${esc(r.title || 'Chưa có tiêu đề')}</a></td><td>${esc(r.categoryName || 'Chưa chọn')}</td>
        <td><span class="pa-tags">${tag(r.liveStatus)}${tag(r.workStatus)}</span></td><td class="num">${U.num(r.fileCount || 0)}</td><td>${r.liveStatus ? esc(dmy(r.publishDate)) : '<span class="muted">Chưa đăng</span>'}</td>
        <td class="actions">${editable(r) ? `<button type="button" class="btn sm" data-ed="${n}">Sửa</button>` : ''}<button type="button" class="btn sm" data-vw="${n}">Xem</button>${can && r.liveStatus ? `<button type="button" class="btn sm" data-hd="${n}">${r.liveStatus === 'HIDDEN' ? 'Hiện' : 'Ẩn'}</button>` : ''}</td></tr>`).join('')}</tbody></table></div>${pager(total)}`;
      box.querySelectorAll('[data-ed]').forEach(b => b.onclick = () => go('bai=' + data[+b.dataset.ed].id));
      box.querySelectorAll('[data-vw]').forEach(b => b.onclick = () => go('duyet=' + data[+b.dataset.vw].id));
      box.querySelectorAll('[data-hd]').forEach(b => b.onclick = () => setHidden(data[+b.dataset.hd], re));
      box.querySelectorAll('[data-pg]').forEach(b => b.onclick = () => { L.page = +b.dataset.pg; re(); });
      const z = box.querySelector('[data-size]'); if (z) z.onchange = () => { L.size = +z.value; L.page = 1; re(); };
    });
  }
  function pager(total) {
    const pages = Math.max(1, Math.ceil(total / L.size)), a = (L.page - 1) * L.size + 1, b = Math.min(L.page * L.size, total);
    const cnt = `<span class="dl-cnt"><b>${U.num(a)}–${U.num(b)}</b> / ${U.num(total)} bài</span>`;
    if (total <= 10) return `<div class="pager dl-pager">${cnt}</div>`;
    const nums = Array.from({ length: pages }, (_, i) => i + 1).filter(p => p === 1 || p === pages || Math.abs(p - L.page) <= 1).map((p, i, s) => (i && p - s[i - 1] > 1 ? '<span>…</span>' : '') + `<button type="button" data-pg="${p}" class="${p === L.page ? 'active' : ''}">${p}</button>`).join('');
    return `<div class="pager dl-pager"><span class="dl-left">${cnt}<span class="dl-sep">·</span><select class="select" data-size aria-label="Số bài mỗi trang">${[20, 50, 100].map(s => `<option ${s === L.size ? 'selected' : ''}>${s}</option>`).join('')}</select> bài/trang</span>
      <span class="pages"><button type="button" data-pg="${L.page - 1}" ${L.page <= 1 ? 'disabled' : ''} aria-label="Trang trước">‹</button>${nums}<button type="button" data-pg="${L.page + 1}" ${L.page >= pages ? 'disabled' : ''} aria-label="Trang sau">›</button></span></div>`;
  }
  function setHidden(r, done) {
    const hide = r.liveStatus !== 'HIDDEN';
    UI.confirm(hide ? `Ẩn bài <b>${esc(r.title)}</b>? Khách sẽ không mở được bài và tệp đính kèm.` : `Hiện lại bài <b>${esc(r.title)}</b> trên trang khách?`,
      () => act('PortalArticle/SetHidden', { form: { Id: r.id, Hidden: hide } }).then(y => { if (!y.ok) return err(y.message); UI.toast(hide ? 'Đã ẩn bài' : 'Bài đã hiện lại', 'ok'); done(); }), { ok: hide ? 'Ẩn bài' : 'Hiện bài', danger: hide });
  }

  // ---------- Quản lý chuyên mục ----------
  function categories(done) {
    let changed = false;
    const line = c => `<div class="pa-cat" data-id="${esc(c.id || '')}"><input class="input" data-n maxlength="100" placeholder="Tên chuyên mục" aria-label="Tên chuyên mục" value="${esc(c.name || '')}"><input class="input" data-o type="number" min="0" max="999" aria-label="Thứ tự" title="Thứ tự" value="${c.sortOrder || 0}">
      <select class="select" data-t aria-label="Trạng thái"><option value="Active">Đang hoạt động</option><option value="Inactive" ${c.status === 'Inactive' ? 'selected' : ''}>Ngừng hoạt động</option></select><button type="button" class="btn" data-sv>${c.id ? 'Lưu' : 'Thêm'}</button>${c.id ? `<span class="small muted">${U.num(c.articleCount || 0)} bài</span>` : ''}</div>`;
    UI.modal({ title: 'Quản lý chuyên mục', body: '<div data-cl>Đang tải…</div>', foot: '<button class="btn primary" data-close>Xong</button>', onMount: m => {
      const box = m.querySelector('[data-cl]');
      const draw = () => loadCats().then(cs => {
        const next = cs.reduce((a, c) => Math.max(a, c.sortOrder || 0), 0) + 1;
        box.innerHTML = cs.map(line).join('') + '<h4 class="mt">Thêm chuyên mục</h4>' + line({ sortOrder: next }) + '<p class="small muted mt">Ngừng hoạt động: không chọn được cho bài mới và không hiện ở bộ lọc trang khách. Bài đã đăng vẫn hiện.</p>';
        box.querySelectorAll('.pa-cat').forEach(r => r.querySelector('[data-sv]').onclick = () => {
          const name = r.querySelector('[data-n]').value.trim(); if (!name) return err('Nhập tên chuyên mục');
          act('PortalArticle/SaveCategory', { form: { Id: r.dataset.id, Name: name, SortOrder: Math.max(0, parseInt(r.querySelector('[data-o]').value, 10) || 0), Status: r.querySelector('[data-t]').value } })
            .then(y => { if (!y.ok) return err(y.message); changed = true; UI.toast('Đã lưu chuyên mục', 'ok'); draw(); });
        });
      });
      draw();
      const wait = setInterval(() => { if (!m.isConnected) { clearInterval(wait); if (changed) done(); } }, 200);
    } });
  }

  // ---------- đầu trang của trang con: đường dẫn có liên kết về danh sách ----------
  function head(el, f, title, status, actions) {
    el.innerHTML = APP.header(f, actions, { noNote: true, noSub: true, title });
    const last = el.querySelector('.breadcrumb strong');
    if (last) last.outerHTML = `<a href="${APP.href(PAGE + '?tab=article')}">${esc(f.name)}</a><span>›</span><strong>${esc(title)}</strong>`;
    el.querySelector('.page-heading h1').insertAdjacentHTML('beforeend', `<span class="pa-st">${status}</span>`);
  }

  // ================= Viết bài =================
  let E = null; // bài đang mở – sống qua lần khung vẽ lại màn (dữ liệu nền tải xong), không mất chữ, con trỏ hoàn tác
  const backupKey = id => `dc_bai_viet_${(HOST().user && (HOST().user.userId || HOST().user.id)) || ''}_${id || 'moi'}`;
  const readBackup = id => { try { return JSON.parse(localStorage.getItem(backupKey(id)) || 'null'); } catch (e) { return null; } };
  const dropBackup = id => { try { localStorage.removeItem(backupKey(id)); } catch (e) { /* bộ nhớ trình duyệt tắt */ } };

  function closeEditor() {
    if (!E) return;
    clearTimeout(E.timer); clearTimeout(E.bk); if (E.ed) E.ed.destroy(); E = null; APP.leaveGuard = null; APP.leaveDiscard = null; freeBlobs();
  }

  function edit(el, f, id) {
    if (E && E.root && (E.id || 'moi') === id) { mount(el, f); return; }
    closeEditor();
    const s = E = { id: id === 'moi' ? null : id, stamp: '', rev: 0, saved: 0, files: [], ups: [], cats: [], cover: null, status: 'DRAFT', live: null, saving: null, conflict: false };
    head(el, f, 'Viết bài', '', ''); el.insertAdjacentHTML('beforeend', '<div class="card panel muted" data-load>Đang tải…</div>');
    const fresh = { title: '', summary: '', bodyHtml: '', publishDate: isoDay(new Date()), listFile: [] };
    Promise.all([s.id ? Store.query('PortalArticle/GetDetail', { id: s.id }) : { ok: true, data: null }, loadCats()]).then(([x, cats]) => {
      if (E !== s || !el.isConnected) return;
      if (!x.ok) { el.querySelector('[data-load]').innerHTML = esc(clean(x.message)); return; }
      const d = x.data;
      if (d && (d.current.status === 'PENDING' || !d.canEdit)) { E = null; location.replace(APP.href(`${PAGE}?duyet=${s.id}`)); return; }
      s.cats = cats; apply(s, d); build(s, d ? d.current : fresh); mount(el, f);
      const b = readBackup(s.id);
      if (b && (b.title || b.body)) offerBackup(s, b);
    });
  }

  const apply = (s, d) => { if (!d) return; s.id = d.id; s.stamp = d.stamp; s.live = d.liveStatus; s.slug = d.slug; s.note = d.current.returnNote; s.status = d.current.status; };

  function build(s, v) {
    s.files = (v.listFile || []).map(x => Object.assign({}, x)); s.cover = v.coverFileId || null;
    const root = s.root = document.createElement('div'); root.className = 'pa-edit';
    const cats = s.cats.filter(c => c.status !== 'Inactive' || c.id === v.categoryId);
    const day = String(v.publishDate || isoDay(new Date())).slice(0, 10), max = new Date(); max.setDate(max.getDate() + 1);
    const b = (cmd, label, html, cls) => `<button type="button" data-cmd="${cmd}" class="${cls || ''}" title="${label}" aria-label="${label}">${html}</button>`;
    const ic = p => `<svg class="i" viewBox="0 0 24 24" aria-hidden="true">${p}</svg>`;
    root.innerHTML = `<div data-notice></div><div class="pa-grid"><section class="card pa-main">
        <div class="pa-title"><label for="paTitle">Tiêu đề</label><textarea id="paTitle" rows="1" maxlength="200" placeholder="Nhập tiêu đề bài viết">${esc(v.title || '')}</textarea></div>
        <div class="pa-bar" role="toolbar" aria-label="Định dạng">
          <select data-block aria-label="Kiểu chữ"><option value="p">Đoạn văn</option><option value="h2">Tiêu đề lớn</option><option value="h3">Tiêu đề nhỏ</option><option value="quote">Trích dẫn</option></select><i></i>
          ${b('bold', 'Đậm', '<b>B</b>')}${b('italic', 'Nghiêng', '<em>I</em>')}${b('underline', 'Gạch chân', '<u>U</u>')}<i></i>
          ${b('bullet', 'Danh sách dấu chấm', ic('<path d="M9 6h11M9 12h11M9 18h11M4 6h.01M4 12h.01M4 18h.01"/>'))}${b('ordered', 'Danh sách đánh số', ic('<path d="M10 6h10M10 12h10M10 18h10M4 4h1v4M4 8h2M4 13h2l-2 3h2"/>'))}<i></i>
          ${b('left', 'Căn trái', ic('<path d="M4 6h16M4 10h10M4 14h16M4 18h10"/>'))}${b('center', 'Căn giữa', ic('<path d="M4 6h16M7 10h10M4 14h16M7 18h10"/>'))}${b('right', 'Căn phải', ic('<path d="M4 6h16M10 10h10M4 14h16M10 18h10"/>'))}<i></i>
          ${b('link', 'Liên kết', 'Liên kết', 'tx')}${b('table', 'Bảng', 'Bảng', 'tx')}${b('image', 'Ảnh', 'Ảnh', 'tx')}<i></i>
          ${b('undo', 'Hoàn tác', ic('<path d="M9 14 4 9l5-5M4 9h10a6 6 0 0 1 0 12h-3"/>'))}${b('redo', 'Làm lại', ic('<path d="m15 14 5-5-5-5M20 9H10a6 6 0 0 0 0 12h3"/>'))}
        </div>
        <div class="pa-bar pa-tbar" data-tbar hidden role="toolbar" aria-label="Bảng">${b('rowAfter', 'Thêm hàng', 'Thêm hàng', 'tx')}${b('colAfter', 'Thêm cột', 'Thêm cột', 'tx')}${b('delRow', 'Bớt hàng', 'Bớt hàng', 'tx')}${b('delCol', 'Bớt cột', 'Bớt cột', 'tx')}${b('delTable', 'Xóa bảng', 'Xóa bảng', 'tx')}</div>
        <div class="pa-bar pa-tbar" data-ibar hidden role="toolbar" aria-label="Ảnh">${b('alt', 'Mô tả ảnh', 'Mô tả ảnh', 'tx')}</div>
        <div class="pa-body" data-body><div class="muted">Đang mở trình soạn…</div></div></section>
      <aside class="pa-side"><section class="card pa-box"><h3>Tệp đính kèm</h3><div data-files></div>
          <button type="button" class="pa-drop" data-pick><b>Thêm tệp</b><span>PDF, Word, Excel, ảnh</span></button><input type="file" multiple hidden data-file accept=".pdf,.doc,.docx,.xls,.xlsx,.png,.jpg,.jpeg,.webp">
          <p class="small muted">Chỉ cho xem không chặn được chụp màn hình.</p></section>
        <section class="card pa-box"><h3>Thông tin bài</h3>
          <div class="field"><label for="paCat">Chuyên mục</label><select class="select" id="paCat"><option value="">Chọn chuyên mục</option>${cats.map(c => `<option value="${esc(c.id)}" ${c.id === v.categoryId ? 'selected' : ''}>${esc(c.name)}</option>`).join('')}</select></div>
          <div class="field"><label for="paDay">Ngày đăng</label><input class="input" id="paDay" type="date" value="${esc(day)}" max="${isoDay(max)}"></div>
          <div class="field"><label for="paSum">Tóm tắt (không bắt buộc)</label><textarea class="input" id="paSum" rows="3" maxlength="500">${esc(v.summary || '')}</textarea></div>
          <div class="field"><label>Ảnh đại diện (không bắt buộc)</label><div data-cover></div><input type="file" hidden data-coverfile accept=".png,.jpg,.jpeg,.webp"></div></section></aside></div>`;
    const title = root.querySelector('#paTitle'), grow = () => { title.style.height = 'auto'; title.style.height = title.scrollHeight + 'px'; };
    s.grow = grow;
    title.oninput = () => { grow(); touch(s); }; title.onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); if (s.ed) s.ed.focus(); } };
    ['#paCat', '#paDay', '#paSum'].forEach(q => root.querySelector(q).addEventListener('input', () => touch(s)));
    root.querySelector('[data-block]').onchange = e => s.ed && s.ed.run(e.target.value);
    root.querySelectorAll('[data-cmd]').forEach(x => { x.onmousedown = e => e.preventDefault(); x.onclick = () => command(s, x.dataset.cmd); });
    const input = root.querySelector('[data-file]'), drop = root.querySelector('[data-pick]');
    drop.onclick = () => input.click(); input.onchange = () => { addFiles(s, [...input.files]); input.value = ''; };
    drop.ondragover = e => { e.preventDefault(); drop.classList.add('on'); }; drop.ondragleave = () => drop.classList.remove('on');
    drop.ondrop = e => { e.preventDefault(); drop.classList.remove('on'); addFiles(s, [...e.dataTransfer.files]); };
    const ci = root.querySelector('[data-coverfile]');
    ci.onchange = async () => { const file = ci.files[0]; ci.value = ''; if (!file) return; const fid = await uploadPhoto(s, file); if (fid) { s.cover = fid; drawCover(s); touch(s); } };
    drawFiles(s); drawCover(s); notice(s);
    const holder = document.createElement('div');
    HOST().articleEditor({ element: holder, html: v.bodyHtml || '', label: 'Nội dung bài viết', onChange: () => touch(s), onState: () => state(s), notify: m => UI.toast(esc(m), 'warn'),
      loadImage: fid => imageUrl(s.id, fid), uploadImage: file => uploadPhoto(s, file) }).then(ed => {
      if (E !== s) { ed.destroy(); return; }
      s.ed = ed; root.querySelector('[data-body]').replaceChildren(holder); if (s.restore) { ed.setHtml(s.restore); s.restore = null; } state(s);
    }).catch(() => { root.querySelector('[data-body]').innerHTML = '<div class="notice warn">Không mở được trình soạn. Kiểm tra mạng rồi tải lại trang.</div>'; });
  }

  function mount(el, f) {
    const s = E; if (!s.root) return;
    head(el, f, 'Viết bài', '<span data-stt></span><span class="pa-save small muted" data-save role="status"></span>',
      `<button type="button" class="btn" data-a="pv">Xem trước</button><button type="button" class="btn" data-a="sv">Lưu nháp</button>${s.id ? `<button type="button" class="btn" data-a="rm">${s.live ? 'Bỏ bản sửa' : 'Xóa nháp'}</button>` : ''}<button type="button" class="btn primary" data-a="go">Gửi duyệt</button>`);
    s.el = el; s.f = f; el.append(s.root); s.grow(); requestAnimationFrame(s.grow);
    const on = (a, fn) => { const b = el.querySelector(`[data-a="${a}"]`); if (b) b.onclick = fn; };
    on('pv', () => preview(s)); on('sv', () => save(s).then(ok => ok && UI.toast('Đã lưu nháp', 'ok'))); on('go', () => submit(s)); on('rm', () => remove(s));
    const g = APP.leaveGuard = () => (E === s && (s.rev !== s.saved || s.ups.some(u => !u.error)) ? 'Bài còn thay đổi chưa lưu. Rời trang sẽ bỏ các thay đổi này?' : null);
    g.same = true; g.hash = APP.href(`${PAGE}?bai=${s.id || 'moi'}`);
    APP.leaveDiscard = () => { dropBackup(s.id); closeEditor(); };
    label(s);
  }

  /** Nhãn trạng thái và dòng "đã lưu lúc" cạnh tiêu đề. */
  function label(s, text, bad) {
    if (!s.el || !s.el.isConnected) return;
    const t = s.el.querySelector('[data-stt]'), v = s.el.querySelector('[data-save]'); if (!t) return;
    t.innerHTML = tag(s.live) + tag(s.status === 'PUBLISHED' ? null : s.status);
    v.textContent = text !== undefined ? text : s.rev !== s.saved ? 'Chưa lưu' : s.at ? 'Đã lưu lúc ' + s.at : ''; v.classList.toggle('pa-err', !!bad);
  }
  function notice(s, html) {
    const box = s.root.querySelector('[data-notice]');
    if (html) { box.innerHTML = html; return; }
    box.innerHTML = (s.status === 'RETURNED' ? `<div class="notice warn">${I('alert')}<div><b>Bài bị trả lại</b>${esc(s.note || '')}</div></div>` : '')
      + (s.live === 'PUBLISHED' ? `<div class="notice info">${I('help')}<div>Bài đang hiện trên trang khách. Khách vẫn thấy bản cũ tới khi bản sửa được duyệt.</div></div>`
        : s.live === 'HIDDEN' ? `<div class="notice info">${I('help')}<div>Bài đang ẩn. Bản sửa duyệt xong vẫn ẩn tới khi người duyệt bấm Hiện.</div></div>` : '');
  }
  function state(s) {
    const ed = s.ed; if (!ed) return; const r = s.root;
    r.querySelector('[data-block]').value = ed.block();
    ['bold', 'italic', 'underline', 'bullet', 'ordered', 'left', 'center', 'right', 'link'].forEach(k => { const b = r.querySelector(`[data-cmd="${k}"]`), on = ed.is(k); b.classList.toggle('on', on); b.setAttribute('aria-pressed', on); });
    ['undo', 'redo'].forEach(k => { r.querySelector(`[data-cmd="${k}"]`).disabled = !ed.can(k); });
    r.querySelector('[data-tbar]').hidden = !ed.is('table'); r.querySelector('[data-ibar]').hidden = !ed.is('image');
  }
  function command(s, k) {
    if (!s.ed) return;
    if (k === 'image') { const i = document.createElement('input'); i.type = 'file'; i.accept = '.png,.jpg,.jpeg,.webp'; i.multiple = true; i.onchange = async () => { for (const file of i.files) { const id = await uploadPhoto(s, file); if (id && s.ed) s.ed.insertImage(id, ''); } }; i.click(); return; }
    if (k === 'alt') { ask('Mô tả ảnh', 'Mô tả ngắn, đọc thay khi ảnh không hiện', '', v => s.ed.run('alt', v)); return; }
    if (k === 'link') {
      ask('Liên kết', 'Địa chỉ trang, email hoặc số điện thoại', s.ed.link().replace(/^(mailto:|tel:)/, ''), v => {
        let h = v.trim();
        if (h && !/^(https?:|mailto:|tel:)/i.test(h)) h = /^[^\s@/]+@[^\s@]+\.[^\s@]+$/.test(h) ? 'mailto:' + h : /^\+?[\d .]{8,15}$/.test(h) ? 'tel:' + h.replace(/[ .]/g, '') : /^[a-z][a-z0-9+.-]*:/i.test(h) ? '!' : 'https://' + h;
        if (h === '!' || /\s/.test(h)) return err('Địa chỉ không hợp lệ');
        s.ed.run('link', h);
      }, 'Để trống rồi bấm Lưu để bỏ liên kết.'); return;
    }
    s.ed.run(k);
  }
  function ask(title, lab, value, ok, help) {
    UI.modal({ title, size: 'sm', body: `<div class="field"><label for="paAsk">${esc(lab)}</label><input class="input" id="paAsk" maxlength="500" value="${esc(value)}">${help ? `<span class="small muted">${esc(help)}</span>` : ''}</div>`,
      foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="paAskOk">Lưu</button>',
      onMount: (m, close) => { const i = m.querySelector('#paAsk'), done = () => { const v = i.value; close(); ok(v); }; m.querySelector('#paAskOk').onclick = done; i.onkeydown = e => { if (e.key === 'Enter') done(); }; setTimeout(() => i.focus(), 30); } });
  }

  // ---------- lưu ----------
  const form = s => ({ title: s.root.querySelector('#paTitle').value.trim(), body: s.ed ? s.ed.html() : '', cat: s.root.querySelector('#paCat').value, day: s.root.querySelector('#paDay').value, sum: s.root.querySelector('#paSum').value.trim() });
  function touch(s) {
    s.rev++; label(s);
    clearTimeout(s.bk); s.bk = setTimeout(() => { if (E !== s || !s.ed || s.rev === s.saved) return; try { localStorage.setItem(backupKey(s.id), JSON.stringify(Object.assign({ at: clock() + ' ' + dmy(isoDay(new Date())) }, form(s)))); } catch (e) { /* đầy bộ nhớ: vẫn còn bản trong ô soạn */ } }, 800);
    clearTimeout(s.timer); if (!s.conflict) s.timer = setTimeout(() => { if (E === s && s.rev !== s.saved) save(s, true); }, 3000);
  }
  /** Lưu nháp. Lần lượt từng lượt; lỗi thì giữ nguyên chữ đang gõ và tự thử lại. */
  async function save(s, auto) {
    if (s.saving) await s.saving;
    if (E !== s || !s.ed) return false;
    if (s.id && s.rev === s.saved) return true;
    clearTimeout(s.timer);
    const rev = s.rev, v = form(s), oldId = s.id;
    label(s, 'Đang lưu…');
    s.saving = act(s.id ? 'PortalArticle/Update' : 'PortalArticle/Insert', { method: s.id ? 'PUT' : 'POST', form: { Id: s.id || '', Stamp: s.stamp, Title: v.title, BodyHtml: v.body, CategoryId: v.cat, PublishDate: v.day, Summary: v.sum, CoverFileId: s.cover || '',
      FilesJson: JSON.stringify(s.files.map(x => ({ fileId: x.fileId, displayName: (x.displayName || '').trim(), mode: x.mode }))) } });
    const r = await s.saving; s.saving = null;
    if (E !== s) return false;
    if (!r.ok) {
      label(s, 'Chưa lưu được', true);
      if (r.code === 409) { conflict(s, r.message); return false; }
      if (!auto) err(r.message); else if (s.lastErr !== r.message) err(r.message + ' Nội dung đang gõ vẫn còn.');
      s.lastErr = r.message; s.timer = setTimeout(() => { if (E === s && s.rev !== s.saved) save(s, true); }, 15000);
      return false;
    }
    s.lastErr = null; s.saved = rev; s.at = clock(); apply(s, r.data);
    if (s.rev === s.saved) { clearTimeout(s.bk); dropBackup(oldId); dropBackup(s.id); }
    if (!oldId) {
      history.replaceState(history.state, '', APP.href(`${PAGE}?bai=${s.id}`)); APP.params = { bai: s.id };
      if (s.el.isConnected) { s.root.remove(); s.el.innerHTML = ''; const a = document.activeElement; mount(s.el, s.f); if (a && a.isConnected) a.focus(); }
    }
    notice(s); label(s); return true;
  }
  const ensureId = async s => s.id || ((await save(s)) && s.id);
  function conflict(s, msg) {
    s.conflict = true; clearTimeout(s.timer);
    notice(s, `<div class="notice warn">${I('alert')}<div><b>${esc(msg)}</b><div class="mt"><button type="button" class="btn sm" data-cp>Chép nội dung đang gõ</button> <button type="button" class="btn sm" data-nw>Mở bản mới</button></div></div></div>`);
    s.root.querySelector('[data-cp]').onclick = async () => {
      const h = s.ed.html();
      try { await navigator.clipboard.write([new ClipboardItem({ 'text/html': new Blob([h], { type: 'text/html' }), 'text/plain': new Blob([new DOMParser().parseFromString(h, 'text/html').body.innerText || ''], { type: 'text/plain' }) })]); UI.toast('Đã chép nội dung', 'ok'); }
      catch (e) { err('Trình duyệt không cho chép. Bôi đen nội dung rồi bấm Ctrl + C.'); }
    };
    s.root.querySelector('[data-nw]').onclick = () => { const { el, f, id } = s; dropBackup(id); closeEditor(); edit(el, f, id); };
    scrollTo({ top: 0, behavior: 'smooth' });
  }
  function offerBackup(s, b) {
    notice(s, `<div class="notice info">${I('history')}<div><b>Có nội dung chưa lưu lúc ${esc(b.at || '')}</b>${esc(b.title || 'Chưa có tiêu đề')}<div class="mt"><button type="button" class="btn sm" data-y>Khôi phục</button> <button type="button" class="btn sm" data-n>Bỏ</button></div></div></div>`);
    s.root.querySelector('[data-n]').onclick = () => { dropBackup(s.id); notice(s); };
    s.root.querySelector('[data-y]').onclick = () => {
      const r = s.root; r.querySelector('#paTitle').value = b.title || ''; r.querySelector('#paSum').value = b.sum || ''; if (b.cat) r.querySelector('#paCat').value = b.cat; if (b.day) r.querySelector('#paDay').value = b.day;
      if (s.ed) s.ed.setHtml(b.body || ''); else s.restore = b.body || ''; s.grow(); notice(s); touch(s);
    };
  }
  function remove(s) {
    UI.confirm(s.live ? 'Bỏ bản sửa? Bài đang hiện giữ nguyên như khách đang thấy.' : 'Xóa bài nháp này?', () => {
      clearTimeout(s.timer);
      act('PortalArticle/DeleteDraft?id=' + s.id, { method: 'DELETE' }).then(r => { if (!r.ok) return err(r.message); dropBackup(s.id); closeEditor(); UI.toast(s.live ? 'Đã bỏ bản sửa' : 'Đã xóa bài nháp', 'ok'); go(); });
    }, { ok: s.live ? 'Bỏ bản sửa' : 'Xóa nháp', danger: true });
  }
  async function submit(s) {
    if (s.busy) return;
    if (s.ups.some(u => !u.error)) return err('Đợi tải tệp lên xong rồi gửi');
    if (s.ups.length) return err('Còn tệp tải lên bị lỗi. Bấm Thử lại hoặc Bỏ');
    const v = form(s), miss = [!v.title && 'tiêu đề', !v.cat && 'chuyên mục', s.ed && s.ed.isEmpty() && 'nội dung', s.files.some(x => !(x.displayName || '').trim()) && 'tên tệp'].filter(Boolean);
    if (miss.length) return err('Bài còn thiếu ' + miss.join(', '));
    const bad = s.files.find(x => x.error); if (bad) return err(`${bad.displayName}: ${bad.error}`);
    s.busy = true; const b = s.el.querySelector('[data-a="go"]'); if (b) b.disabled = true;
    try {
      if (!(await save(s))) return;
      const r = await act('PortalArticle/Submit', { form: { Id: s.id, Stamp: s.stamp } });
      if (!r.ok) { if (r.code === 409) conflict(s, r.message); else err(r.message); return; }
      closeEditor(); UI.toast('Đã gửi duyệt', 'ok'); go();
    } finally { s.busy = false; if (b) b.disabled = false; }
  }

  // ---------- tệp ----------
  async function upload(s, file, category, onProgress) {
    const id = await ensureId(s); if (!id) return { error: 'Chưa lưu được bài nên chưa tải tệp lên' };
    const fd = new FormData(); fd.append('File', file); fd.append('Resource', RES); fd.append('RecordId', id); fd.append('Category', category);
    try { const r = await HOST().upload('DocumentFile/Upload', fd, onProgress || (() => { })); if (typeof r === 'string') return { error: clean(r) }; return r && r.responseCode === 200 ? { id: r.data.id } : { error: (r && r.responseMessage) || 'Không tải lên được' }; }
    catch (e) { return { error: clean(HOST().errorText(e)) }; }
  }
  async function uploadPhoto(s, file) {
    const u = { photo: true, name: file.name, pct: 0 }; s.ups.push(u); drawFiles(s);
    const r = await upload(s, file, 'photo', p => { u.pct = p; drawFiles(s); }); s.ups = s.ups.filter(x => x !== u); drawFiles(s);
    if (r.error) { err(`${file.name}: ${r.error}`); return null; }
    return r.id;
  }
  function addFiles(s, files) {
    const add = files.map(file => ({ file, name: file.name, pct: 0 })); if (!add.length) return;
    s.ups.push(...add); drawFiles(s);
    s.chain = (s.chain || Promise.resolve()).then(async () => { for (const u of add) await one(s, u); });
  }
  async function one(s, u) {
    if (E !== s || !s.ups.includes(u)) return;
    u.error = null; u.pct = 0; drawFiles(s);
    const r = await upload(s, u.file, 'other', p => { u.pct = p; const b = s.root.querySelector(`[data-up="${s.ups.indexOf(u)}"] progress`); if (b) b.value = p; });
    if (E !== s) return;
    if (r.error) { u.error = r.error; drawFiles(s); return; }
    s.ups = s.ups.filter(x => x !== u);
    if (s.files.some(x => x.fileId === r.id)) UI.toast(esc(`${u.name}: tệp này đã có trong bài`), 'warn');
    else { const f = { fileId: r.id, displayName: u.name.replace(/\.[^.]+$/, ''), mode: VIEW, fileSize: u.file.size }; s.files.push(f); await info(s, f); touch(s); }
    drawFiles(s);
  }
  const info = (s, f) => Store.query('PortalArticle/GetFileInfo', { id: s.id, fileId: f.fileId, mode: f.mode }).then(x => { if (x.ok && x.data) Object.assign(f, { kind: x.data.kind, extension: x.data.extension, fileSize: x.data.fileSize, pageCount: x.data.pageCount, error: x.data.error }); });
  function drawFiles(s) {
    const box = s.root.querySelector('[data-files]'), a = document.activeElement;
    if (a && box.contains(a) && a.matches('input')) { s.redraw = true; a.addEventListener('blur', () => { if (s.redraw) { s.redraw = false; setTimeout(() => drawFiles(s), 150); } }, { once: true }); return; }
    box.innerHTML = s.files.map((f, n) => `<div class="pa-file ${f.error ? 'bad' : ''}"><input class="input" data-nm="${n}" maxlength="200" aria-label="Tên hiển thị" value="${esc(f.displayName || '')}">
        <select class="select" data-md="${n}" aria-label="Quyền của khách">${[DOWN, VIEW].map(m => `<option value="${m}" ${f.mode === m ? 'selected' : ''}>${MODE[m]}</option>`).join('')}</select>
        <div class="pa-frow"><span class="small muted">${esc(fileSub(f))}</span><span class="pa-fact"><button type="button" class="btn sm" data-lt="${n}" ${n ? '' : 'disabled'}>Lên</button><button type="button" class="btn sm" data-dl="${n}">Xóa</button></span></div>${f.error ? `<div class="small pa-err">${esc(f.error)}</div>` : ''}</div>`).join('')
      + s.ups.map((u, n) => `<div class="pa-file ${u.error ? 'bad' : ''}" data-up="${n}"><div class="pa-un">${esc(u.name)}</div>${u.error ? `<div class="small pa-err">${esc(u.error)}</div><div class="pa-fact"><button type="button" class="btn sm" data-ry="${n}">Thử lại</button><button type="button" class="btn sm" data-ux="${n}">Bỏ</button></div>` : `<progress max="100" value="${u.pct}" aria-label="Đang tải lên"></progress>`}</div>`).join('');
    box.querySelectorAll('[data-nm]').forEach(i => i.oninput = () => { s.files[+i.dataset.nm].displayName = i.value; touch(s); });
    box.querySelectorAll('[data-md]').forEach(i => i.onchange = () => { const f = s.files[+i.dataset.md]; f.mode = i.value; f.error = null; touch(s); info(s, f).then(() => drawFiles(s)); });
    box.querySelectorAll('[data-lt]').forEach(b => b.onclick = () => { const n = +b.dataset.lt; s.files.splice(n - 1, 0, s.files.splice(n, 1)[0]); touch(s); drawFiles(s); });
    box.querySelectorAll('[data-dl]').forEach(b => b.onclick = () => { s.files.splice(+b.dataset.dl, 1); touch(s); drawFiles(s); });
    box.querySelectorAll('[data-ry]').forEach(b => b.onclick = () => one(s, s.ups[+b.dataset.ry])); box.querySelectorAll('[data-ux]').forEach(b => b.onclick = () => { s.ups.splice(+b.dataset.ux, 1); drawFiles(s); });
  }
  function drawCover(s) {
    const box = s.root.querySelector('[data-cover]');
    box.innerHTML = s.cover ? '<img class="pa-cover" alt="Ảnh đại diện"><div class="pa-fact"><button type="button" class="btn sm" data-cc>Đổi ảnh</button><button type="button" class="btn sm" data-cx>Bỏ ảnh</button></div>' : '<button type="button" class="btn" data-cc>Chọn ảnh</button>';
    if (s.cover) imageUrl(s.id, s.cover).then(u => { const i = box.querySelector('img'); if (i && u) i.src = u; });
    box.querySelector('[data-cc]').onclick = () => s.root.querySelector('[data-coverfile]').click();
    const x = box.querySelector('[data-cx]'); if (x) x.onclick = () => { s.cover = null; drawCover(s); touch(s); };
  }

  function preview(s) {
    if (!s.ed) return; const v = form(s), cat = s.cats.find(c => c.id === v.cat);
    const doc = { title: v.title, bodyHtml: v.body, categoryName: cat && cat.name, publishDate: v.day, listFile: s.files };
    UI.modal({ title: 'Xem trước', size: 'lg', body: '<div class="pa-pvbar" role="group" aria-label="Cỡ màn hình"><button type="button" class="btn sm on" data-w="pc" aria-pressed="true">Máy tính</button><button type="button" class="btn sm" data-w="dt" aria-pressed="false">Điện thoại</button></div><div class="pa-pv"><div class="pa-pvin"></div></div>', foot: '<button class="btn" data-close>Đóng</button>',
      onMount: m => {
        const box = m.querySelector('.pa-pvin'); m.closest('.overlay').classList.add('pa-pvov');
        m.querySelectorAll('[data-w]').forEach(b => b.onclick = () => { m.querySelectorAll('[data-w]').forEach(x => { x.classList.toggle('on', x === b); x.setAttribute('aria-pressed', x === b); }); box.classList.toggle('phone', b.dataset.w === 'dt'); });
        setTimeout(() => renderArticle(box, s.id, doc), 0);
      } });
  }

  // ================= Xem / duyệt bài =================
  function review(el, f, id) {
    closeEditor();
    head(el, f, 'Xem bài', '', ''); el.insertAdjacentHTML('beforeend', '<div class="card panel muted" data-load>Đang tải…</div>');
    Store.query('PortalArticle/GetDetail', { id }).then(x => {
      if (!el.isConnected || APP.params.duyet !== id) return;
      if (!x.ok) { el.querySelector('[data-load]').innerHTML = esc(clean(x.message)); return; }
      const d = x.data, v = d.current, pending = v.status === 'PENDING', reload = () => review(el, f, id);
      const recall = pending && d.canEdit && !d.canDecide;
      head(el, f, pending ? 'Duyệt bài' : 'Xem bài', tag(d.liveStatus) + tag(v.status === 'PUBLISHED' || v.status === 'SUPERSEDED' ? null : v.status),
        (d.liveStatus === 'PUBLISHED' && d.slug ? '<button type="button" class="btn" data-a="web">Xem trên trang khách</button>' : '') + (d.canHide && d.liveStatus ? `<button type="button" class="btn" data-a="hide">${d.liveStatus === 'HIDDEN' ? 'Hiện bài' : 'Ẩn bài'}</button>` : '')
        + (recall ? '<button type="button" class="btn" data-a="recall">Rút lại</button>' : '') + (d.canEdit && !pending ? '<button type="button" class="btn primary" data-a="edit">Sửa</button>' : ''));
      const changes = d.live ? `<section class="card pa-box"><h3>Phần thay đổi</h3>${(d.listChange || []).length ? `<ul class="pa-chg">${d.listChange.map(c => `<li>${esc(c)}</li>`).join('')}</ul>` : '<p class="muted">Không có thay đổi so với bản đang hiện.</p>'}<button type="button" class="btn sm" data-a="old">Xem bản khách đang thấy</button></section>` : '';
      const box = pending ? `<section class="card pa-box"><h3>Duyệt</h3><p>${esc(person(v.submittedByName) || 'Nhân viên')} gửi ${esc(when(v.submittedAt))}. Trưởng phòng Kinh doanh hoặc COO duyệt, chỉ cần một người.</p>${d.canDecide ? `<div class="field"><label for="paNote">Lý do trả lại</label><textarea class="input" id="paNote" rows="3" maxlength="1000"></textarea></div>
          <div class="pa-dec"><button type="button" class="btn primary" data-a="ok">Duyệt và đăng</button><button type="button" class="btn" data-a="no">Trả lại</button></div>` : d.decideBlockReason ? `<p class="muted">${esc(d.decideBlockReason)}</p>` : ''}</section>`
        : v.status === 'RETURNED' ? `<section class="card pa-box"><h3>Lý do trả lại</h3><p>${esc(v.returnNote || '')}</p></section>`
          : v.approvedAt ? `<section class="card pa-box"><h3>Đã duyệt</h3><p>${esc(person(v.approvedByName))} duyệt ${esc(when(v.approvedAt))}.</p></section>` : '';
      el.insertAdjacentHTML('beforeend', `<div class="pa-grid pa-rev"><section class="card pa-main pa-read" data-art></section>${box || changes ? `<aside class="pa-side">${box}${changes}</aside>` : ''}</div>`);
      const art = el.querySelector('[data-art]'); renderArticle(art, id, v, { modes: true });
      const on = (a, fn) => { const b = el.querySelector(`[data-a="${a}"]`); if (b) b.onclick = () => fn(b); };
      on('web', () => APP.openPortal('tin-tuc/' + d.slug)); on('edit', () => go('bai=' + id));
      on('hide', () => setHidden({ id, title: v.title, liveStatus: d.liveStatus }, reload));
      on('recall', () => UI.confirm('Rút bài về nháp để sửa tiếp?', () => act('PortalArticle/Recall', { form: { Id: id } }).then(r => { if (!r.ok) return err(r.message); UI.toast('Đã rút về nháp', 'ok'); go('bai=' + id); }), { ok: 'Rút lại' }));
      let old = false; on('old', b => { old = !old; b.textContent = old ? 'Xem bản gửi duyệt' : 'Xem bản khách đang thấy'; if (!pending && !old) b.textContent = 'Xem bản khách đang thấy'; renderArticle(art, id, old ? d.live : v, { modes: true }); });
      const decide = (ok, b) => {
        const note = el.querySelector('#paNote').value.trim(); if (!ok && !note) { err('Nhập lý do trả lại'); el.querySelector('#paNote').focus(); return; }
        el.querySelectorAll('.pa-dec .btn').forEach(x => { x.disabled = true; });
        act('ApprovalRequest/Decide', { form: { Id: d.approvalRequestId, Approve: ok, Note: note } }).then(r => { if (!r.ok) { err(r.message); reload(); return; } UI.toast(ok ? (d.liveStatus === 'HIDDEN' ? 'Đã duyệt, bài vẫn đang ẩn' : 'Đã duyệt, bài đã hiện trên trang khách') : 'Đã trả lại bài', 'ok'); go(); });
      };
      on('ok', b => decide(true, b)); on('no', b => decide(false, b));
    });
  }

  // Rời màn thật (khung đã chuyển trang) thì đóng trình soạn. Còn đang hỏi "Rời trang?" thì khung chưa chuyển – phải giữ nguyên chữ đang gõ.
  window.addEventListener('hashchange', () => setTimeout(() => {
    const here = APP.current === PAGE, p = APP.params || {};
    if (E && !(here && p.bai)) closeEditor(); else if (!E && !here) freeBlobs();
  }, 0));
  window.addEventListener('resize', () => { if (E && E.grow) E.grow(); });
  APP.portalArticle = { list, edit, review };
})();
