/* KD-1.5 (D-165 b, c, k – mockup docs/frontend-handoff/assets/viec-cua-toi-kd): phần việc ở đầu "Việc của tôi" (#/hr-my).
 * Nguồn: MyTask/GetMine (thẻ việc theo quyền + thanh tiến độ KD + Đã xong) · Order/GetNotice?Mine=true (khách của tôi, tin báo suất) ·
 * MyTask/GetTeamProgress (Trưởng KD – tiến độ đội) · Customer/GetOverview (bảng nhanh khách) · Order/GetDetail + UpdateLines / RequestChange (ngăn Đổi số – KD-1.1).
 * Mỗi thẻ một nút chính, làm tại chỗ; xong thì tải lại. Thẻ việc dùng chung APP.taskCard (modules/kho-today.js – Kho hôm nay dùng cùng).
 * Phần cá nhân hiện có (chấm công, ca, đơn nghỉ, chuyến giao) do hr-my dựng – thu gọn dưới mục "Của riêng tôi". */
(function () {
  if (!window.APP || !window.Store) return;
  const U = UTIL, I = U.icon, esc = U.esc;
  const DOW = ['Chủ nhật', 'Thứ Hai', 'Thứ Ba', 'Thứ Tư', 'Thứ Năm', 'Thứ Sáu', 'Thứ Bảy'];
  const d0 = v => new Date(v);
  const hm = v => (v ? d0(v).toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' }) : '');
  const dm = v => { const d = d0(v); return String(d.getDate()).padStart(2, '0') + '/' + String(d.getMonth() + 1).padStart(2, '0'); };
  const dayText = v => DOW[d0(v).getDay()] + ' ' + dm(v);
  const REASONS = [['KHACH_BAO_MUON', 'Khách báo muộn'], ['KD_QUEN_NHAP', 'KD quên nhập'], ['SU_CO_KHACH', 'Sự cố phía khách'], ['KHAC', 'Khác']];
  const ORDER_T = ['Order', 'OrderLine', 'ApprovalRequest'];

  // ---------- DNG-1 (D-170 a) + KD-1.5: NGĂN "ĐỔI SỐ SUẤT" DÙNG CHUNG ----------
  // Việc của tôi (ô "Khách vừa gọi") và Đơn hàng theo ngày (nút Đổi số / Nhập số tại dòng) mở cùng ngăn này. Hệ thống tự chọn đường theo hàm mốc KD-1.1
  // (Order/GetDetail.changeWindow – máy chủ kiểm lại): FREE → lưu ngay (UpdateLines) · AFTER_CUTOFF → lý do bắt buộc + Gửi duyệt (RequestChange) · CLOSED → khóa.
  // Điểm chưa có đơn (orderIds rỗng + customerId / locationId): Nhập số tổng ngày qua Order/SaveWeekTotals (cùng đường màn Đăng ký suất tuần); sau giờ chốt → đơn phát sinh.
  const OC_WIN = {
    FREE: ['ok', 'Trước giờ chốt', 'lưu là có hiệu lực ngay; kế hoạch sản xuất và mua hàng tự tính lại.'],
    AFTER_CUTOFF: ['warn', 'Đã qua giờ chốt', 'cần <b>Trưởng phòng Kinh doanh hoặc COO</b> duyệt trước <b>23:59</b> hôm trước ngày ăn. Quá hạn → giao theo số đã chốt.'],
    CLOSED: ['err', 'Đã quá thời gian thay đổi', 'từ 00:00 ngày ăn không sửa được nữa. Khách cần thêm suất → tạo đơn phát sinh nếu bếp còn nhận.'],
  };
  const ocWinOf = mealDate => { const now = new Date(), d = new Date(String(mealDate).slice(0, 10) + 'T00:00'); const cut = new Date(d); cut.setHours(cut.getHours() - 4); return now >= d ? 'CLOSED' : now >= cut ? 'AFTER_CUTOFF' : 'FREE'; };
  const ocMonday = day => { const d = new Date(String(day).slice(0, 10) + 'T00:00'); d.setDate(d.getDate() - ((d.getDay() + 6) % 7)); return d.getFullYear() + '-' + String(d.getMonth() + 1).padStart(2, '0') + '-' + String(d.getDate()).padStart(2, '0'); };
  const ocBanner = w => { const x = OC_WIN[w]; return `<div class="notice ${x[0] === 'ok' ? 'info' : x[0] === 'warn' ? 'warn' : 'err'} mb">${I(x[0] === 'ok' ? 'check' : 'alert')}<div><b>${x[1]}</b><div>${x[2].charAt(0).toUpperCase() + x[2].slice(1)}</div></div></div>`; };
  const ocStep = (attrs, v, off) => `<div class="mt-step"><button type="button" data-st="-" aria-label="Giảm" ${off ? 'disabled' : ''}>−</button><input type="number" inputmode="numeric" min="0" class="input" ${attrs} value="${v}" aria-label="Số suất" ${off ? 'disabled' : ''}><button type="button" data-st="+" aria-label="Tăng" ${off ? 'disabled' : ''}>+</button></div>`;
  const ocReason = () => `<div class="field mt"><label>Lý do <span class="req">*</span></label><select class="select" id="ocRc"><option value="">– Chọn lý do –</option>${REASONS.map(([k, l]) => `<option value="${k}">${l}</option>`).join('')}</select></div><div class="field"><label>Chi tiết (bắt buộc khi chọn Khác)</label><textarea class="input" id="ocR" rows="2"></textarea></div>`;
  function ocOpen({ title, sub, body, okText, okOff, onMount }) {
    UI.drawer({ title: 'Đổi số suất', width: 460, tabs: [{ label: 'Số suất', html: `<div class="small muted mb">${esc(title || '')}${sub ? ' · ' + esc(sub) : ''}</div>` + body }],
      foot: `<button class="btn" data-close>Hủy</button><button class="btn primary" id="ocSave" ${okOff ? 'disabled' : ''}>${okText}</button>`,
      onMount: (m, close) => {
        const wrap = m.closest('.drawer-wrap'); if (wrap) wrap.classList.add('oc-drw');
        m.addEventListener('click', e => { const b = e.target.closest('[data-st]'); if (!b || b.disabled) return; const inp = b.parentElement.querySelector('input'); const step = Number(inp.dataset.q || inp.value) >= 200 ? 10 : 1; inp.value = Math.max(0, (Number(inp.value) || 0) + (b.dataset.st === '+' ? step : -step)); inp.dispatchEvent(new Event('input', { bubbles: true })); });
        onMount(m, close);
      } });
  }
  const ocReasonRead = m => {
    const reasonCode = m.querySelector('#ocRc').value, reason = m.querySelector('#ocR').value.trim();
    if (!reasonCode) { UI.toast('Chọn lý do', 'err'); return null; }
    if (reasonCode === 'KHAC' && reason.length < 3) { UI.toast('Ghi chi tiết lý do', 'err'); return null; }
    return { reasonCode, reason: reason || null };
  };
  APP.orderChange = ({ title, mealDate, orderIds, customerId, locationId, suggestion, changeWindow, onDone, onExtra }) => {
    const sub = 'Ngày ăn ' + dayText(mealDate);
    const ids = (orderIds || []).filter(Boolean);
    if (!ids.length) {
      // Nhập số cho điểm chưa có đơn.
      const win = changeWindow || ocWinOf(mealDate);
      if (win !== 'FREE') {
        return ocOpen({ title, sub, okText: win === 'CLOSED' ? 'Không thể lưu' : 'Thêm đơn phát sinh', okOff: win === 'CLOSED' || !onExtra,
          body: ocBanner(win) + (win === 'AFTER_CUTOFF' ? '<div class="small">Điểm này chưa có đơn – sau giờ chốt thêm suất bằng <b>đơn phát sinh</b> (hệ thống tự gửi duyệt và báo bếp).</div>' : ''),
          onMount: (m, close) => { const b = m.querySelector('#ocSave'); b.onclick = () => { close(); onExtra && onExtra(); }; } });
      }
      const v = Number(suggestion) || 0;
      return ocOpen({ title, sub, okText: 'Lưu', body: ocBanner('FREE') + `<div class="mt-sub"><div class="nm">Tổng suất ngày<small>${v ? 'Gợi ý tuần gần nhất ' + U.num(v) + ' – sửa nếu khách báo khác' : 'Chưa có số gợi ý'}</small></div>${ocStep('data-tot data-q="' + v + '"', v)}</div><div class="small muted mt">Hệ thống chia số theo buổi / lựa chọn như màn Đăng ký suất tuần.</div>`,
        onMount: (m, close) => { m.querySelector('#ocSave').onclick = () => {
          const q = Number(m.querySelector('[data-tot]').value);
          if (!(q > 0)) return UI.toast('Nhập số suất lớn hơn 0', 'err');
          Store.act('Order/SaveWeekTotals', { json: { customerId, deliveryLocationId: locationId, weekStart: ocMonday(mealDate), listDay: [{ mealDate: String(mealDate).slice(0, 10), quantity: q }] }, tables: ORDER_T }).then(r => {
            // DKT-3.1b (D-211 l): điểm nhiều bữa – máy chủ không chia tổng ngày → mở chi tiết điểm giao ở Đăng ký suất tuần để nhập theo bữa.
            if (!r.ok) { if (/nhiều bữa/.test(r.message || "")) { close(); location.hash = APP.href("crm-order-week?week=" + ocMonday(mealDate) + "&loc=" + locationId); } return; }
            close();
            const w = (r.data && r.data.listWarning) || [];
            UI.toast(w.length ? w.join(' · ') : 'Đã nhập ' + U.num(q) + ' suất – đơn đã tạo, chờ khách xác nhận', w.length ? 'warn' : 'ok');
            onDone && onDone();
          });
        }; } });
    }
    Promise.all(ids.map(id => Store.query('Order/GetDetail', { id }))).then(rs => {
      const ds = rs.filter(r => r.ok && r.data).map(r => r.data);
      if (!ds.length) return UI.toast('Không đọc được đơn của khách', 'err');
      const win = ds.some(d => d.changeWindow === 'AFTER_CUTOFF') ? 'AFTER_CUTOFF' : ds.every(d => d.changeWindow === 'CLOSED') ? 'CLOSED' : 'FREE';
      const late = win === 'AFTER_CUTOFF', off = win === 'CLOSED';
      const rows = ds.flatMap(d => (d.listLine || []).map(l => ({ d, l })));
      const old = rows.reduce((a, { l }) => a + (Number(l.quantity) || 0), 0);
      const lineHtml = ({ d, l }) => `<div class="mt-sub"><div class="nm">${esc(l.mealName || l.mealType || '')}${l.menuOptionNo ? ' · Lựa chọn ' + esc(l.menuOptionNo) : ''}<small>${esc(d.locationName || '')}${l.shiftName ? ' · ' + esc(l.shiftName) : ''}${ds.length > 1 && d.order.orderNumber ? ' · đơn ' + esc(d.order.orderNumber) : ''} · hiện ${U.num(Number(l.quantity) || 0)}</small></div>${ocStep(`data-o="${esc(d.order.id)}" data-l="${esc(l.id)}" data-q="${Number(l.quantity) || 0}"`, Number(l.quantity) || 0, off)}</div>`;
      ocOpen({ title, sub, okText: off ? 'Không thể lưu' : late ? 'Gửi duyệt' : 'Lưu', okOff: off,
        body: ocBanner(win) + rows.map(lineHtml).join('') + `<div class="spread mt"><span class="muted">Tổng</span><span><b id="ocTot">${U.num(old)} → ${U.num(old)}</b> <span class="tag" id="ocPct">0%</span></span></div>` + (late ? ocReason() : ''),
        onMount: (m, close) => {
          const sum = () => { let n = 0; m.querySelectorAll('input[data-l]').forEach(i => { n += Math.max(0, Number(i.value) || 0); }); const p = old ? Math.round((n - old) / old * 1000) / 10 : 0; m.querySelector('#ocTot').textContent = U.num(old) + ' → ' + U.num(n); const t = m.querySelector('#ocPct'); t.textContent = (p > 0 ? '+' : '') + U.num(p, 1) + '%'; t.className = 'tag ' + (Math.abs(p) > 30 ? 'orange' : ''); };
          m.addEventListener('input', e => { if (e.target.matches('input[data-l]')) sum(); });
          m.querySelector('#ocSave').onclick = () => {
            if (off) return;
            const by = {};
            m.querySelectorAll('input[data-l]').forEach(i => { const v = Number(i.value); if (!(v >= 0)) return; if (v !== Number(i.dataset.q)) (by[i.dataset.o] = by[i.dataset.o] || []).push({ id: i.dataset.l, quantity: v }); });
            const orders = Object.keys(by);
            if (!orders.length) return UI.toast('Chưa đổi số nào', 'warn');
            let rs0 = null;
            if (late) { rs0 = ocReasonRead(m); if (!rs0) return; }
            const save = id => late ? Store.act('Order/RequestChange', { json: { id, reasonCode: rs0.reasonCode, reason: rs0.reason, listLine: by[id], listNewLine: [] }, tables: ORDER_T })
              : Store.act('Order/UpdateLines', { method: 'PUT', json: { id, listLine: by[id] }, tables: ORDER_T });
            orders.reduce((pr, id) => pr.then(acc => save(id).then(r => acc.concat([r]))), Promise.resolve([])).then(rs => {
              if (!rs.every(r => r.ok)) return;
              close();
              const asked = rs.some(r => r.data && r.data.approvalRequested);
              UI.toast(late ? 'Đã gửi yêu cầu sửa sau chốt – chờ duyệt' : asked ? 'Số suất lệch nhiều – đã gửi duyệt, chưa ghi số mới' : 'Đã lưu số mới – kế hoạch sản xuất và mua hàng tự tính lại', late || asked ? 'warn' : 'ok');
              onDone && onDone();
            });
          };
        } });
    });
  };

  if (!document.getElementById('mtStyle')) {
    const s = document.createElement('style'); s.id = 'mtStyle';
    s.textContent = `.mt-hello{font-size:14px;color:#6b7a70;margin-bottom:6px}
.mt-hero{display:flex;align-items:center;gap:20px;flex-wrap:wrap;margin-bottom:16px}.mt-hero .txt{flex:1;min-width:240px}
.mt-hero h2{font-size:26px;line-height:1.15;margin:0 0 6px;font-weight:700}.mt-hero p{margin:0;color:#6b7a70;font-size:14px}
.mt-ring{width:96px;height:96px;flex:none;position:relative}.mt-ring svg{width:100%;height:100%;transform:rotate(-90deg)}
.mt-ring b{position:absolute;inset:0;display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center;font-size:17px;font-weight:700;line-height:1.1}.mt-ring b small{display:block;font-size:11px;font-weight:600;color:#6b7a70}
.mt-meter{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:18px;margin-bottom:16px}.mt-meter div{font-size:13px;color:#6b7a70}.mt-meter b{color:var(--net-ink,#263238);font-size:15px}
.mt-meter i{display:block;height:6px;border-radius:6px;background:#E3E8DD;margin-top:6px;overflow:hidden}.mt-meter i s{display:block;height:100%;background:#91AF42;text-decoration:none}
.mt-find{position:relative;margin-bottom:18px}.mt-find input{width:100%;height:48px;padding-left:42px;font-size:15px}.mt-find>svg{position:absolute;left:14px;top:14px;color:#6b7a70}
.mt-res{position:absolute;left:0;right:0;top:52px;background:#fff;border:1px solid #E8ECE5;border-radius:12px;box-shadow:0 12px 30px rgba(30,50,20,.12);z-index:5;overflow:hidden}
.mt-res button{display:flex;width:100%;justify-content:space-between;align-items:center;gap:10px;border:0;background:#fff;padding:12px 16px;min-height:44px;cursor:pointer;text-align:left;border-bottom:1px solid #F1F3EE;font-size:14px}
.oc-drw .drawer-body>.tabs{display:none}.oc-drw .mt-step button{min-width:44px;min-height:44px}
.mt-frame{padding:0;margin-top:12px}.mt-frame .tabs{padding:0 12px}.mt-frame .tab .badge{margin-left:4px}.mt-tool{display:flex;gap:10px;align-items:center;padding:10px 12px;flex-wrap:wrap}.mt-tool .select{max-width:280px}.mt-tb{width:100%;margin:0;color:#4C584F}.mt-tb thead th{font-size:12px;font-weight:700;color:var(--net-muted,#7E887F);background:#FBFCFA;border-bottom:1px solid #EDF0EA;padding:10px 12px;white-space:nowrap}.mt-tb tbody td{font-size:13px;padding:10px 12px;border-top:1px solid #F0F2ED;vertical-align:middle}.mt-tb td:nth-child(n+2){white-space:nowrap}.mt-tb td .sub{display:block;font-size:12px;color:var(--muted,#6b7a72);margin-top:2px;white-space:normal}
    @media (max-width:767px){.mt-tb,.mt-tb tbody{display:block;width:100%}.mt-tb thead{display:none}.mt-tb tr{display:block;border-top:1px solid #F0F2ED;padding:8px 0}.mt-tb tbody td{display:block;border:0;padding:2px 12px;white-space:normal;overflow-wrap:anywhere;height:auto !important;min-height:0;max-width:none;width:auto}.mt-tb tbody td *{white-space:normal}.mt-tb tbody tr{height:auto !important}.mt-tb td[data-lb="Từ"]:empty{display:none}.mt-tb td[data-lb="Từ"]::before,.mt-tb td[data-lb="Hạn"]::before,.mt-tb td[data-lb="Lúc"]::before,.mt-tb td[data-lb="Gửi lúc"]::before,.mt-tb td[data-lb="Đang chờ"]::before{content:attr(data-lb) ": ";color:var(--net-muted,#7E887F)}.mt-tb td.mt-act{text-align:left !important;padding-top:6px}.mt-tb tr.mt-hot td:first-child{box-shadow:none}.mt-tb tr.mt-hot{box-shadow:inset 3px 0 0 #E5484D}.mt-frame .tabs{overflow-x:auto;white-space:nowrap}}.mt-tb .mt-src{display:inline-block;font-size:11px;background:#EFF5E5;color:var(--net-green-t,#6F9131);border-radius:10px;padding:1px 8px;margin-top:4px}.mt-tb tr.mt-hot td:first-child{box-shadow:inset 3px 0 0 #E5484D}.mt-tb .mt-late{color:#C62828;font-weight:600}.mt-tb td.mt-act{white-space:nowrap;text-align:right}.mt-ok{color:var(--net-green-t,#6F9131);font-weight:700}.mt-frame .mt-empty{margin:12px}
    .mt-h{font-size:13px;font-weight:700;color:#6b7a70;margin:18px 0 8px;text-transform:none}
.mt-hs{font-size:13px;font-weight:600;color:var(--net-green-t,#6F9131);margin:12px 0 6px;padding-left:8px;border-left:3px solid #91AF42}
.mt-dn{display:flex;align-items:center;gap:10px;padding:8px 4px;color:#6b7a70;font-size:14px;border-bottom:1px solid #E8ECE5}.mt-dn b{color:var(--net-ink,#263238);font-weight:600}
.mt-dn .ok{width:22px;height:22px;border-radius:50%;background:#EFF5E5;color:var(--net-green-t,#6F9131);display:grid;place-items:center;font-size:12px;font-weight:700;flex:none}
.mt-empty{text-align:center;padding:20px 10px;color:#6b7a70}.mt-empty b{display:block;color:var(--net-ink,#263238);font-size:16px;margin-bottom:4px}
.mt-facts{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px;margin:12px 0}.mt-facts div{background:#FAFBF8;border:1px solid #E8ECE5;border-radius:10px;padding:10px 12px;font-size:13px;color:var(--net-muted,#6b7a70)}.mt-facts b{display:block;color:var(--net-ink,#263238);font-size:15px}
.mt-acts{display:grid;gap:8px}.mt-acts .btn{min-height:44px}
.mt-sub{display:flex;align-items:center;gap:10px;padding:8px 0;border-bottom:1px solid #F1F3EE}.mt-sub:last-child{border:0}.mt-sub .nm{flex:1;min-width:0}.mt-sub .nm small{display:block;color:#6b7a70;font-size:12.5px}
.mt-step{display:flex;align-items:center;gap:6px}.mt-step button{width:40px;height:40px;border-radius:9px;border:1px solid #E8ECE5;background:#fff;cursor:pointer;font-size:18px;line-height:1}
.mt-step input{width:84px;height:40px;text-align:center;font-weight:700;font-size:16px}
pre.mt-msg{white-space:pre-wrap;background:#FAFBF8;border:1px solid #E8ECE5;border-radius:10px;padding:12px;font:14px/1.6 inherit;margin:0;max-height:50vh;overflow:auto}
.mt-more{border:1px solid #E8ECE5;border-top:0;border-radius:0 0 12px 12px;margin:-8px 0 8px;padding:6px 14px 10px;background:#fff}
details.mt-me>summary{cursor:pointer;font-size:13px;font-weight:700;color:#6b7a70;margin:18px 0 8px;min-height:32px;list-style:none}details.mt-me>summary::before{content:'▸ ';}details.mt-me[open]>summary::before{content:'▾ ';}
@media(max-width:820px){.mt-meter{grid-template-columns:1fr;gap:8px}.mt-ring{width:76px;height:76px}.mt-hero h2{font-size:22px}.mt-facts{grid-template-columns:1fr 1fr}.mt-sub{flex-wrap:wrap}}`;
    document.head.appendChild(s);
  }

  const ring = (frac, big, small, col) => `<div class="mt-ring" aria-hidden="true"><svg viewBox="0 0 40 40"><circle cx="20" cy="20" r="17" fill="none" stroke="#E3E8DD" stroke-width="4"/><circle cx="20" cy="20" r="17" fill="none" stroke="${col}" stroke-width="4" stroke-linecap="round" stroke-dasharray="106.8" stroke-dashoffset="${(106.8 * (1 - Math.max(0, Math.min(1, frac)))).toFixed(1)}"/></svg><b>${esc(big)}<small>${esc(small)}</small></b></div>`;
  const copyText = t => new Promise(res => { try { if (navigator.clipboard && navigator.clipboard.writeText) return navigator.clipboard.writeText(t).then(() => res(true), () => res(fallbackCopy(t))); } catch (_) { /* dùng cách dự phòng */ } res(fallbackCopy(t)); });
  function fallbackCopy(t) { const a = document.createElement('textarea'); a.value = t; a.style.position = 'fixed'; a.style.opacity = '0'; document.body.appendChild(a); a.select(); let ok = false; try { ok = document.execCommand('copy'); } catch (_) { ok = false; } a.remove(); return ok; }
  const fold = s => String(s || '').toLowerCase().normalize('NFD').replace(/[̀-ͯ]/g, '').replace(/đ/g, 'd');
  // Có nguồn Kinh doanh VÀ có khách phụ trách (Trưởng KD có quyền sửa đơn nhưng không phụ trách khách → xem như người duyệt).
  const isSales = b => (b.listSource || []).includes('SALES') && !!b.sales && b.sales.customerCount > 0;
  const userName = () => { const u = (window.DC_HOST && window.DC_HOST.user) || {}; return u.fullName || u.displayName || u.userName || Store.user.label || ''; };

  /** host = khung đầu trang hr-my; me = <details> phần cá nhân (mở sẵn khi tài khoản không có nguồn việc).
   *  HOME-1.4 (D-200 c): opt.compact = khối ② "Việc tôi cần làm" của Trang chủ – 5 con số + 4 việc gấp nhất, cùng nút làm tại chỗ (actsOf / act). */
  APP.myTasks = (host, me, opt) => {
    const st = { board: null, notice: [], team: null, openNotice: false, tab: ['todo', 'wait', 'news', 'done'].includes((opt || {}).tab) ? opt.tab : 'todo', src: '', more: false };
    const reload = () => load();
    function load() {
      return Store.query('MyTask/GetMine').then(x => {
        if (!host.isConnected) return;
        const b = x.ok ? x.data : null; st.board = b;
        const src = (b && b.listSource) || [];
        // HOME-1.1: Tin báo / Chờ người khác có cả khi tài khoản không có nguồn việc (việc được giao – D-200 h) → vẫn dựng khung.
        if (opt && opt.compact) { if (!b) { host.innerHTML = '<div class="muted small">Không tải được việc cần làm</div>'; if (opt.onCount) opt.onCount(null); return; } render(); return; }
        if (!src.length && !(b && ((b.listNews || []).length || (b.listWait || []).length))) { host.innerHTML = ''; if (me) me.open = true; return; }
        const jobs = [];
        if (src.includes('SALES')) jobs.push(Store.query('Order/GetNotice', { MealDate: U.day(b.mealDate), Mine: true }).then(n => { st.notice = (n.ok && n.data && n.data.listCustomer) || []; }));
        if (src.includes('SALES_HEAD')) jobs.push(Store.query('MyTask/GetTeamProgress', { mealDate: U.day(b.mealDate) }).then(t => { st.team = t.ok ? t.data : null; }));
        return Promise.all(jobs).then(() => { if (host.isConnected) render(); });
      });
    }

    function hero(b, tasks) {
      const src = b.listSource, now = d0(b.now), cut = d0(b.cutoffAt), meal = d0(b.mealDate), n = tasks.length;
      const before = now < cut, closed = now >= meal;
      const left = Math.max(0, Math.round((cut - now) / 60000)), leftTxt = Math.floor(left / 60) + ':' + String(left % 60).padStart(2, '0');
      const cutRing = before ? ring(left / 480, leftTxt, 'còn lại', '#F07825') : ring(1, hm(cut), 'đã chốt', '#C9D2BC');
      let h, p, r = '';
      if (isSales(b)) {
        const s = b.sales || {};
        h = closed ? 'Suất ngày ' + dm(b.mealDate) + ' đã khóa' : before ? (n ? `Còn ${n} việc trước ${hm(cut)}` : 'Xong việc trước giờ chốt') : (n ? `Đã chốt ${hm(cut)} · ${n} việc theo dõi` : `Đã chốt ${hm(cut)}`);
        p = `Suất ngày mai, ${dayText(meal)}: ${U.num(s.total || 0)} suất · ${U.num(s.customerCount || 0)} khách của tôi`;
        r = closed ? ring(1, 'Khóa', 'từ 00:00', '#C9D2BC') : cutRing;
      } else if (src.includes('SALES_HEAD')) {
        const apr = tasks.filter(t => t.source === 'SALES_HEAD').length;
        h = apr ? `${apr} yêu cầu chờ bạn duyệt` : before ? `Đội kinh doanh: theo dõi trước ${hm(cut)}` : 'Không còn yêu cầu chờ duyệt';
        p = before ? `Suất ngày mai, ${dayText(meal)} · sửa số sau ${hm(cut)} phải qua bạn duyệt` : 'Sửa số sau giờ chốt · hạn duyệt 23:59 hôm trước ngày ăn – quá hạn giao theo số đã chốt';
        r = before ? cutRing : '';
      } else if (src.includes('PURCHASE')) {
        // ROLE-MULTI-1.4: kiêm nhiệm (Mua hàng + Kho…) → chỉ đếm việc mua hàng ở câu NCC, phần còn lại nêu riêng.
        const pur = tasks.filter(t => t.source === 'PURCHASE').length, rest = n - pur;
        h = pur ? `Còn ${pur} việc với nhà cung cấp` + (rest ? ` · ${rest} việc khác` : '') : rest ? `Còn ${rest} việc cần làm` : 'Đơn mua đã gửi và theo dõi đủ';
        p = `Hàng giao ${dayText(meal)}`;
      } else {
        h = n ? `Còn ${n} việc cần làm` : 'Không còn việc cần làm';
        p = dayText(now) + ' · ' + hm(now);
      }
      return `<div class="mt-hello">Chào ${esc(userName())} · ${esc(dayText(now))} · ${esc(hm(now))}</div><div class="mt-hero"><div class="txt"><h2>${esc(h)}</h2><p>${esc(p)}</p></div>${r}</div>`;
    }

    function meter(b) {
      const s = b.sales; if (!isSales(b) || d0(b.now) >= d0(b.mealDate)) return '';
      const bar = (l, a, z) => `<div>${l} · <b>${U.num(a)}/${U.num(z)}</b><i><s style="width:${z ? Math.round(a / z * 100) : 0}%"></s></i></div>`;
      return `<div class="mt-meter">${bar('Điểm giao có số', s.pointsWithNumber, s.pointCount)}${bar('Đã báo khách', s.noticedCount, s.customerCount)}${bar('Đã xác nhận', s.confirmedCount, s.customerCount)}</div>`
        + `<div class="mt-find">${I('search')}<input class="input" id="mtQ" placeholder="Khách vừa gọi / nhắn? Gõ tên khách…" autocomplete="off" aria-label="Tìm khách"><div class="mt-res" id="mtRes" hidden></div></div>`;
    }

    // Thẻ việc → nút: APPROVE (Từ chối / Duyệt) · CONFIRM · NOTICE (sao chép cả loạt + từng khách) · INPUT / OPEN / SEND (mở màn) · BOT_REFUSED (gửi duyệt sửa sau chốt).
    // VCT-1: nút của một việc (dùng cho dòng bảng). TAKE = nhận xử lý phản ánh tại chỗ.
    function actsOf(t, i) {
      const acts = [];
      if (t.actionCode === 'TAKE' && t.canAct) { acts.push({ label: 'Xem', key: 'go:' + i }, { label: t.actionLabel || 'Nhận xử lý', key: 'take:' + i, primary: true }); return acts; }
      if (t.actionCode === 'APPROVE' && t.canAct) acts.push({ label: 'Từ chối', key: 'no:' + i }, { label: 'Duyệt', key: 'yes:' + i, primary: true });
      else if (t.actionCode === 'SEND' && t.canAct && t.objectType === 'PURCHASE_ORDER' && APP.poCopySend) acts.push({ label: 'Mở khối NCC', key: 'go:' + i }, { label: t.actionLabel || 'Sao chép & gửi', key: 'posend:' + i, primary: true });
      else if (t.actionCode === 'DECREASE' && t.canAct) acts.push({ label: 'Xem đơn', key: 'go:' + i }, { label: t.actionLabel || 'Giảm & báo NCC', key: 'decrease:' + i, primary: true });
      else if (t.actionCode === 'FIX' && t.canAct) acts.push({ label: 'Xem', key: 'go:' + i }, { label: t.actionLabel || 'Đã khắc phục', key: 'fix:' + i, primary: true }); // QA-1.3: việc khắc phục QA giao
      else if (t.actionCode === 'CONFIRM' && t.canAct) acts.push({ label: t.actionLabel || 'Khách xác nhận', key: 'confirm:' + i, primary: true });
      else if (t.actionCode === 'NOTICE' && t.canAct) acts.push({ label: st.openNotice ? 'Thu gọn' : 'Từng khách', key: 'each:' + i }, { label: t.actionLabel || 'Sao chép', key: 'copyall:' + i, primary: true });
      else if (t.kind === 'BOT_REFUSED' && t.customerId) acts.push({ label: 'Gửi duyệt', key: 'change:' + i, primary: true });
      else if (t.link && t.canAct) acts.push({ label: t.actionLabel || 'Mở', key: 'go:' + i, primary: true });
      return acts;
    }

    // VCT-1 (D-194 gói 5 – mockup viec-cua-toi-ban-giao): khung 4 tab (Cần làm / Chờ người khác / Tin báo / Đã xong), bảng dòng sắp theo hạn,
    // lọc nhóm việc; dòng NOTICE của Kinh doanh giữ phần mở từng khách (KD-1.5).
    function row(t, i) {
      const acts = actsOf(t, i).map(a => `<button class="btn sm ${a.primary ? 'primary' : ''}" data-kt="${a.key}">${esc(a.label)}</button>`).join(' ');
      const late = t.dueAt && d0(t.dueAt) < d0(st.board.now);
      // KHT-FIX-1.3 (D-228 u): hạn cả ngày (23:59 – hạn bước 1 Kế hoạch tuần) hiện ngày, không giờ – khớp Kế hoạch tuần.
      const due = t.dueAt ? (hm(t.dueAt) === '23:59' ? dm(t.dueAt) : U.day(t.dueAt) === U.day(st.board.now) ? hm(t.dueAt) : dm(t.dueAt) + (hm(t.dueAt) !== '00:00' ? ' ' + hm(t.dueAt) : '')) : '–';
      let html = `<tr class="${t.urgency === 'HIGH' ? 'mt-hot' : ''}"><td data-lb="Việc"><b>${esc(t.title)}</b>${t.description ? `<span class="sub">${esc(t.description)}</span>` : ''}<span class="mt-src">${esc(t.sourceName || '')}</span></td>`
        + `<td data-lb="Từ">${esc(t.from || t.customerName || '')}</td><td data-lb="Hạn" class="${late || t.urgency === 'HIGH' ? 'mt-late' : ''}">${esc(due)}</td><td class="mt-act">${acts}</td></tr>`;
      if (t.actionCode === 'NOTICE' && st.openNotice) {
        const ids = String((t.actionParams || {}).ListCustomerId || '').split(',').filter(Boolean);
        const list = st.notice.filter(c => ids.includes(c.customerId));
        html += `<tr><td colspan="4"><div class="mt-more">${list.map(c => `<div class="mt-sub"><div class="nm">${esc(c.customerName)}<small>${U.num(c.total)} suất</small></div><button class="btn sm" data-mt="view:${esc(c.customerId)}">Xem tin</button><button class="btn sm primary" data-mt="copy1:${esc(c.customerId)}">Sao chép</button></div>`).join('')}</div></td></tr>`;
      }
      return html;
    }
    const MAX_ROWS = 20;
    const simple = (rows, heads, empty) => rows.length ? `<div class="table-wrap"><table class="table mt-tb"><thead><tr>${heads.map(h => `<th>${h}</th>`).join('')}</tr></thead><tbody>${rows.join('')}</tbody></table></div>` : `<div class="mt-empty">${empty}</div>`;

    // HOME-2 (D-210 e – mockup trang-chu-v9): khối Việc tôi cần làm của Trang chủ – tab Tất cả · Quá hạn · Trong 2 giờ (số trong viên tròn);
    // dòng: vạch màu theo độ gấp · tên việc · nhãn (Quá hạn đỏ · Trong 2 giờ cam · Hôm nay xanh dương) · hạn · MỘT nút làm tại chỗ (nút chính khi quá hạn).
    // opt.onCount({ total, late, soon }) → thẻ chỉ số Trang chủ. Danh sách đủ (#/home?tab=todo) không đổi.
    const C_MAX = 6;
    function compact() {
      const b = st.board, tasks = b.listTask || [], now = d0(b.now), today = U.day(b.now);
      const lv = t => (t.dueAt && d0(t.dueAt) < now ? 'late' : t.dueAt && d0(t.dueAt) - now <= 7200000 ? 'soon' : t.dueAt && U.day(t.dueAt) === today ? 'today' : t.urgency === 'HIGH' ? 'soon' : '');
      const all = tasks.map((t, i) => [t, i, lv(t)]);
      const late = all.filter(x => x[2] === 'late'), soon = all.filter(x => x[2] === 'soon');
      if (opt.onCount) opt.onCount({ total: tasks.length, late: late.length, soon: soon.length });
      const tab = ['all', 'late', 'soon'].includes(st.ctab) ? st.ctab : 'all';
      const rank = x => ({ late: 0, soon: 1, today: 2 }[x[2]] ?? 3) * 1e13 + (x[0].dueAt ? d0(x[0].dueAt).getTime() : 9e12);
      const list = (tab === 'late' ? late : tab === 'soon' ? soon : all).slice().sort((x, y) => rank(x) - rank(y));
      const TAG = { late: ['Quá hạn', 'red'], soon: ['Trong 2 giờ', 'orange'], today: ['Hôm nay', 'blue'] };
      const due = t => (t.dueAt ? (hm(t.dueAt) === '23:59' ? 'hạn ' + dm(t.dueAt) : U.day(t.dueAt) === today ? 'hạn ' + hm(t.dueAt) : 'hạn ' + dm(t.dueAt) + (hm(t.dueAt) !== '00:00' ? ' ' + hm(t.dueAt) : '')) : '');
      const one = (t, i, l) => { const a = actsOf(t, i).filter(x => x.primary).pop() || actsOf(t, i)[0]; return a ? `<button class="btn sm ${l === 'late' ? 'primary' : ''}" data-kt="${a.key}">${esc(a.label)}</button>` : ''; };
      const tabs = [['all', 'Tất cả', all.length], ['late', 'Quá hạn', late.length], ['soon', 'Trong 2 giờ', soon.length]];
      host.innerHTML = `<div class="tabs hm-tabs" role="tablist">${tabs.map(([k, l, n]) => `<button type="button" class="tab ${k === tab ? 'active' : ''}" data-ctab="${k}">${l} <span class="badge ${k === 'late' && n ? 'red' : ''}">${U.num(n)}</span></button>`).join('')}</div>`
        + (list.length ? `<div class="hm-tasks">${list.slice(0, C_MAX).map(([t, i, l]) => `<div class="hm-task ${l}"><span class="bar"></span><div class="hm-tt"><b title="${esc(t.title)}">${esc(t.title)}</b><div class="hm-mt">${TAG[l] ? UI.tag(TAG[l][0], TAG[l][1]) : ''}<span>${esc(due(t) || t.sourceName || '')}</span></div></div>${one(t, i, l)}</div>`).join('')}</div>`
            + (list.length > C_MAX ? `<div class="small muted hm-more-n">Còn ${U.num(list.length - C_MAX)} việc</div>` : '')
          : `<div class="hm-empty"><span class="kpi-icon green">${I('ok')}</span><div><b>${tab === 'all' ? 'Bạn đã xong hết việc' : 'Không có việc ' + (tab === 'late' ? 'quá hạn' : 'trong 2 giờ')}</b><div class="small muted">Việc mới sẽ hiện ở đây.</div></div></div>`)
        + `<div class="hm-more"><a class="btn sm" href="${APP.href('home?tab=todo')}">Xem tất cả việc ›</a></div>`;
      host.querySelectorAll('[data-ctab]').forEach(x => x.onclick = () => { st.ctab = x.dataset.ctab; compact(); });
      bind();
    }

    function render() {
      if (opt && opt.compact) return compact();
      const b = st.board, tasks = b.listTask || [], wait = b.listWait || [], news = b.listNews || [], done = b.listDone || [];
      let html = hero(b, tasks) + meter(b);
      const srcs = [...new Set(tasks.map(t => t.source))].map(k => [k, (tasks.find(t => t.source === k) || {}).sourceName || k]);
      if (st.src && !srcs.some(x => x[0] === st.src)) st.src = '';
      const list = tasks.map((t, i) => [t, i]).filter(([t]) => !st.src || t.source === st.src);
      const tabs = [['todo', 'Cần làm', tasks.length], ['wait', 'Chờ người khác', wait.length], ['news', 'Tin báo', news.length], ['done', 'Đã xong hôm nay', done.length]];
      let body;
      if (st.tab === 'todo') {
        body = (srcs.length > 1 ? `<div class="mt-tool"><select class="select" id="mtSrc" aria-label="Nhóm việc"><option value="">Mọi nhóm việc (${tasks.length})</option>${srcs.map(([k, n]) => `<option value="${esc(k)}" ${st.src === k ? 'selected' : ''}>${esc(n)} (${tasks.filter(t => t.source === k).length})</option>`).join('')}</select><span class="small muted">Sắp theo hạn – gấp lên đầu</span></div>` : '')
          + (list.length ? `<div class="table-wrap"><table class="table mt-tb"><thead><tr><th>Việc</th><th>Từ</th><th>Hạn</th><th></th></tr></thead><tbody>${list.slice(0, st.more ? list.length : MAX_ROWS).map(([t, i]) => row(t, i)).join('')}</tbody></table></div>${!st.more && list.length > MAX_ROWS ? `<div class="mt-tool"><button type="button" class="btn sm" data-mtmore>Hiện thêm ${U.num(list.length - MAX_ROWS)} việc</button></div>` : ''}`
            : `<div class="mt-empty"><b>Không còn việc cần làm${st.src ? ' trong nhóm này' : ''}</b>${isSales(b) ? 'Khách gọi điều chỉnh? Gõ tên khách ở ô trên.' : ''}</div>`);
      } else if (st.tab === 'wait') {
        body = simple(wait.map(w => `<tr><td data-lb="Việc bạn đã gửi"><b>${esc(w.title)}</b></td><td data-lb="Đang chờ">${esc(w.holder || '–')}${w.isOverdue ? ' ' + UI.tag('Quá hạn', 'red') : ''}</td><td data-lb="Gửi lúc">${esc(dm(w.at) + ' ' + hm(w.at))}</td></tr>`), ['Việc bạn đã gửi', 'Đang chờ', 'Gửi lúc'], 'Không có việc nào đang chờ người khác.');
      } else if (st.tab === 'news') {
        body = simple(news.map(n => `<tr><td data-lb="Tin">${UI.tag(n.tone === 'ok' ? 'Đã duyệt' : n.tone === 'bad' ? 'Từ chối' : 'Tin', n.tone === 'ok' ? 'green' : n.tone === 'bad' ? 'red' : 'gray')} <b>${esc(n.title)}</b>${n.detail ? `<span class="sub">${esc(n.detail)}</span>` : ''}</td><td data-lb="Lúc">${esc(dm(n.at) + ' ' + hm(n.at))}</td></tr>`), ['Tin', 'Lúc'], 'Không có tin mới trong 24 giờ.');
      } else {
        body = simple(done.map(d => `<tr><td data-lb="Đã làm"><span class="mt-ok">✓</span> ${esc(d.title)}</td><td data-lb="Lúc">${esc(hm(d.at))}</td></tr>`), ['Đã làm', 'Lúc'], 'Chưa có việc xong hôm nay.');
      }
      html += `<div class="card panel mt-frame"><div class="tabs" role="tablist">${tabs.map(([k, l, n]) => `<button type="button" class="tab ${st.tab === k ? 'active' : ''}" data-mtab="${k}">${l} <span class="badge">${U.num(n)}</span></button>`).join('')}</div>${body}</div>`;
      if (st.team && (st.team.listMember || []).length) {
        html += `<div class="mt-h">TIẾN ĐỘ ĐỘI · SUẤT NGÀY ${esc(dm(st.team.mealDate))}</div><div class="table-wrap"><table class="table dc-table dt"><thead><tr><th>Nhân viên</th><th class="num">Khách</th><th class="num">Điểm có số</th><th class="num">Đã báo khách</th><th class="num">Đơn đã xác nhận</th></tr></thead><tbody>`
          + st.team.listMember.map(m => `<tr><td><b>${esc(m.fullName || m.userName || 'Chưa phân công')}</b></td><td class="num">${U.num(m.customerCount)}</td><td class="num">${U.num(m.pointsWithOrder)}/${U.num(m.pointCount)}</td><td class="num">${U.num(m.noticedCount)}/${U.num(m.customerCount)}</td><td class="num">${U.num(m.confirmedCount)}/${U.num(m.orderCount)}</td></tr>`).join('') + '</tbody></table></div>';
      }
      host.innerHTML = html;
      bind();
    }

    function bind() {
      const tasks = st.board.listTask || [];
      host.querySelectorAll('[data-mtab]').forEach(b => b.onclick = () => { st.tab = b.dataset.mtab; render(); });
      const more = host.querySelector('[data-mtmore]'); if (more) more.onclick = () => { st.more = true; render(); };
      const sel = host.querySelector('#mtSrc'); if (sel) sel.onchange = () => { st.src = sel.value; st.more = false; render(); };
      host.querySelectorAll('[data-kt]').forEach(btn => btn.onclick = () => { const [a, i] = btn.dataset.kt.split(':'); act(a, tasks[+i]); });
      host.querySelectorAll('[data-mt]').forEach(btn => btn.onclick = () => { const [a, id] = btn.dataset.mt.split(':'); const c = st.notice.find(x => x.customerId === id); if (a === 'view') return preview(c); if (a === 'copy1') return sendNotice([c]); });
      const q = host.querySelector('#mtQ'), res = host.querySelector('#mtRes');
      if (q) {
        q.oninput = () => {
          const v = fold(q.value.trim()); if (!v) { res.hidden = true; return; }
          const hit = st.notice.filter(c => fold(c.customerName + ' ' + (c.customerCode || '')).includes(v)).slice(0, 8);
          res.innerHTML = hit.length ? hit.map(c => `<button data-res="${esc(c.customerId)}"><span><b>${esc(c.customerName)}</b></span><span class="small muted">${c.hasNumber ? U.num(c.total) + ' suất' : 'chưa có số'}</span></button>`).join('') : '<div class="small muted" style="padding:12px 16px">Không có khách của bạn khớp tên này</div>';
          res.hidden = false;
          res.querySelectorAll('[data-res]').forEach(x => x.onclick = () => { res.hidden = true; q.value = ''; quick(st.notice.find(c => c.customerId === x.dataset.res)); });
        };
        q.onkeydown = e => { if (e.key === 'Escape') { q.value = ''; res.hidden = true; } };
      }
    }

    function act(a, t) {
      if (!t) return;
      const p = t.actionParams || {};
      if (a === 'go') return APP.go(String(t.link).replace(/^#\//, ''));
      // QA-1.3 (D-190): QA hậu kiểm Không đạt → giao việc khắc phục cho nhóm của khu; người trong nhóm ghi đã làm gì (bắt buộc) → QcReview/FixDone, báo QA.
      if (a === 'fix') return UI.confirm(`${esc(t.title)}<div class="small muted mt">${esc(t.description || '')}</div>`, note => Store.act(t.actionApi || 'QcReview/FixDone', { form: { Id: p.Id || t.objectId, Note: note } }).then(r => { if (r.ok) { UI.toast('Đã ghi khắc phục – QA được báo', 'ok'); reload(); } }), { title: 'Ghi đã khắc phục', input: 'Đã làm gì', required: true, placeholder: 'Vd: đã lau lại thớt khu cá, khử trùng, đo lại đạt', ok: 'Ghi đã khắc phục' });
      if (a === 'take') return Store.act(t.actionApi || 'CustomerComplaint/Assign', { form: { Id: p.Id || t.objectId }, tables: ['CustomerComplaint'] }).then(r => { if (r.ok) { UI.toast('Đã nhận xử lý ' + esc(t.objectNo || '') + ' – mở Phản ánh để xử lý', 'ok'); reload(); } });
      if (a === 'yes' || a === 'no') return UI.confirm(`${a === 'yes' ? 'Duyệt' : 'Từ chối'} <b>${esc(t.title)}</b>?`, note => Store.act('ApprovalRequest/Decide', { form: { Id: p.Id || t.objectId, Approve: a === 'yes', Note: note || '' }, tables: ['ApprovalRequest', 'ApprovalDecision', 'Order', 'OrderLine'] })
        .then(r => { if (r.ok) { UI.toast(a === 'yes' ? 'Đã duyệt' : 'Đã từ chối', 'ok'); reload(); } }), a === 'yes' ? { input: 'Ghi chú', ok: 'Duyệt' } : { input: 'Lý do', required: true, danger: true, ok: 'Từ chối' });
      if (a === 'posend') return APP.poCopySend(t.objectId, reload); // KD-1.6
      // KD-1.7 s5: giảm dòng đơn mua đã gửi (số đề xuất, lý do bắt buộc) rồi báo NCC trước giờ chốt.
      if (a === 'decrease') return UI.confirm(`${esc(t.title)}<div class="small muted mt">${esc(t.description || '')}</div>`, note => Store.act('PurchaseOrder/DecreaseLine', { form: { Id: p.Id, Quantity: p.Quantity, Reason: note }, tables: ['PurchaseOrder', 'PurchaseOrderLine'] })
        .then(r => { if (r.ok) { UI.toast(esc((r.res && r.res.responseMessage) || 'Đã giảm'), 'ok'); reload(); } }), { input: 'Lý do (vd. khách giảm suất)', required: true, ok: 'Giảm & báo NCC' });
      if (a === 'confirm' && t.objectType === 'PURCHASE_ORDER') return Store.act('PurchaseOrder/MarkSupplierConfirmed', { form: { Id: t.objectId }, tables: ['PurchaseOrder'] }).then(r => { if (r.ok) { UI.toast('Đã ghi NCC xác nhận', 'ok'); reload(); } });
      if (a === 'confirm') return Store.act('Order/Confirm', { form: { Id: p.Id || t.objectId }, tables: ORDER_T }).then(r => { if (r.ok) { UI.toast('Đơn đã xác nhận', 'ok'); reload(); } });
      if (a === 'each') { st.openNotice = !st.openNotice; return render(); }
      if (a === 'copyall') { const ids = String(p.ListCustomerId || '').split(',').filter(Boolean); return sendNotice(st.notice.filter(c => ids.includes(c.customerId) && c.hasNumber)); }
      if (a === 'change') return change(st.notice.find(c => c.customerId === t.customerId) || { customerId: t.customerId, customerName: t.customerName, listOrderId: t.objectId ? [t.objectId] : [] });
    }

    // Sao chép tin (cả loạt nối bằng dấu ———) rồi ghi "đã báo" (Order/MarkNoticeSent – người, giờ, kênh Zalo).
    function sendNotice(list, sure) {
      list = (list || []).filter(c => c && c.hasNumber && c.text);
      if (!list.length) return UI.toast('Không có khách có số để báo', 'warn');
      // TDM-4 (D-224 m): bữa có suất mà chưa có món → xác nhận trước khi gửi.
      const nd = list.filter(c => (c.listNoDish || []).length);
      if (nd.length && !sure) return UI.confirm(`Bữa có suất nhưng chưa có món: ${nd.map(c => esc(c.customerName || '') + ' (' + c.listNoDish.map(esc).join(', ') + ')').join('; ')}. Vẫn gửi tin báo suất?`, () => sendNotice(list, true), { ok: 'Vẫn gửi', title: 'Bữa chưa có món', danger: true });
      const all = list.map(c => c.text).join('\n\n———\n\n');
      const mark = () => Store.act('Order/MarkNoticeSent', { json: { mealDate: U.day(st.board.mealDate), listCustomerId: list.map(c => c.customerId), channel: 'ZALO' } });
      return copyText(all).then(ok => {
        // Trình duyệt chặn sao chép tự động: hiện tin đã bôi đen để sao chép tay, rồi bấm Ghi đã báo.
        if (!ok) return UI.modal({ title: 'Sao chép tay tin báo suất', size: 'md', body: '<div class="small muted mb">Trình duyệt không cho sao chép tự động – nhấn giữ hoặc Ctrl+C để sao chép, dán vào Zalo rồi bấm Ghi đã báo.</div><textarea class="input" id="mtAll" rows="12" readonly></textarea>',
          foot: '<button class="btn" data-close>Để sau</button><button class="btn primary" id="mtMark">Ghi đã báo</button>',
          onMount: (m, close) => { const t = m.querySelector('#mtAll'); t.value = all; t.focus(); t.select(); m.querySelector('#mtMark').onclick = () => mark().then(r => { if (!r.ok) return; close(); UI.toast('Đã ghi đã báo khách', 'ok'); st.openNotice = false; reload(); }); } });
        return mark().then(r => {
          if (!r.ok) return;
          UI.toast(list.length > 1 ? `Đã sao chép tin ${list.length} khách – dán vào Zalo nhóm của từng khách` : 'Đã sao chép – dán vào Zalo nhóm của khách', 'ok');
          st.openNotice = false; reload();
        });
      });
    }

    function preview(c) {
      if (!c || !c.text) return UI.toast('Khách chưa có số ngày mai – chưa có tin báo suất', 'warn');
      UI.modal({ title: 'Tin báo suất – ' + esc(c.customerName), size: 'md', body: `${(c.listNoDish || []).length ? `<div class="notice danger mb">${I('alert')}<div>Bữa chưa có món: <b>${c.listNoDish.map(esc).join(', ')}</b> – tin báo chưa có tên món của bữa này.</div></div>` : ''}<pre class="mt-msg">${esc(c.text)}</pre>${c.noticeAt ? `<div class="small muted mt">Đã báo ${esc(hm(c.noticeAt))}${c.noticeByName ? ' · ' + esc(c.noticeByName) : ''}${c.noticeChannelName ? ' · ' + esc(c.noticeChannelName) : ''}</div>` : ''}`,
        foot: '<button class="btn" data-close>Đóng</button><button class="btn primary" id="mtCp">Sao chép & ghi đã báo</button>', onMount: (m, close) => { m.querySelector('#mtCp').onclick = () => { close(); sendNotice([c]); }; } });
    }

    // Bảng nhanh khách: số ngày mai, báo khách, phản ánh, hợp đồng (Customer/GetOverview) + Đổi số / Ghi phản ánh / Tin báo suất / Mở hồ sơ.
    function quick(c) {
      if (!c) return;
      Store.query('Customer/GetOverview', { id: c.customerId }).then(x => {
        const o = (x.ok && x.data) || {}, closed = d0(st.board.now) >= d0(st.board.mealDate);
        const canCmp = Store.perm('log-complaint').add === true;
        const facts = [['Suất ngày mai', c.hasNumber ? U.num(c.total) + ' suất' + (c.confirmed ? ' · đã xác nhận' : '') : 'chưa có số'],
          ['Báo khách', c.noticeAt ? 'đã báo ' + hm(c.noticeAt) : 'chưa báo'],
          ['Phản ánh đang mở', o.openComplaintCount ? U.num(o.openComplaintCount) + (o.overdueComplaintCount ? ` (${U.num(o.overdueComplaintCount)} quá hạn)` : '') : 'không'],
          ['Hợp đồng đến', o.nearestContractEndDate ? U.date(o.nearestContractEndDate) + (o.daysToContractEnd != null ? ` · còn ${U.num(o.daysToContractEnd)} ngày` : '') : 'không có hạn'],
          ['Đơn 30 ngày gần nhất', U.num(o.orderCount || 0)], ['Suất bình quân / ngày (7 ngày)', U.num(o.avgMealsPerDay7d || 0)]];
        UI.modal({ title: esc(c.customerName), sub: esc((o.listLocation || []).map(l => l.name).filter(Boolean).join(' · ')), size: 'md',
          body: `<div class="mt-facts">${facts.map(f => `<div>${esc(f[0])}<b>${esc(f[1])}</b></div>`).join('')}</div><div class="mt-acts">`
            + `<button class="btn primary" id="mtAdj" ${closed ? 'disabled' : ''}>${closed ? 'Đã quá thời gian thay đổi' : 'Khách đổi số suất'}</button>`
            + (canCmp ? '<button class="btn" id="mtCmp">Khách phản ánh</button>' : '')
            + (c.text ? '<button class="btn" id="mtTxt">Tin báo suất</button>' : '')
            + '<button class="btn" id="mtOpen">Mở hồ sơ khách đầy đủ</button></div>',
          foot: '<button class="btn" data-close>Đóng</button>',
          onMount: (m, close) => {
            const on = (id, fn) => { const b = m.querySelector(id); if (b) b.onclick = () => { close(); fn(); }; };
            on('#mtAdj', () => change(c)); on('#mtCmp', () => complaint(c)); on('#mtTxt', () => preview(c)); on('#mtOpen', () => APP.go('crm-customer-360?id=' + encodeURIComponent(c.customerId)));
          } });
      });
    }

    // Ngăn Đổi số (KD-1.1) – dùng chung APP.orderChange (DNG-1: Đơn hàng theo ngày gắn cùng ngăn).
    function change(c) {
      const ids = (c.listOrderId || []).filter(Boolean);
      if (!ids.length) return UI.confirm(`<b>${esc(c.customerName)}</b> chưa có số ngày mai. Nhập số ở màn Đăng ký suất tuần?`, () => APP.go('crm-order-week'), { ok: 'Mở Đăng ký suất tuần' });
      APP.orderChange({ title: c.customerName, mealDate: st.board.mealDate, cutoffAt: st.board.cutoffAt, orderIds: ids, onDone: reload });
    }

    // Ghi phản ánh của khách ngay từ bảng nhanh (CustomerComplaint/Create – máy chủ sinh số, tính hạn xử lý; CSKH / QA xử lý tiếp).
    function complaint(c) {
      UI.modal({ title: 'Khách phản ánh – ' + esc(c.customerName), size: 'md',
        body: `<div class="field"><label>Kênh tiếp nhận</label>${UI.refSelect('mtCs', 'ComplaintChannel', { placeholder: '— Chọn kênh —' })}</div><div class="field"><label>Phân loại</label>${UI.refSelect('mtCk', 'ComplaintCategory', { placeholder: '— Chọn phân loại —' })}</div>`
          + `<div class="field"><label>Mức độ</label><select class="select" id="mtCv"><option value="High">Cao</option><option value="Medium" selected>Trung bình</option><option value="Low">Thấp</option></select></div><div class="field"><label>Nội dung phản ánh <span class="req">*</span></label><textarea class="input" rows="3" id="mtCd" maxlength="1800"></textarea></div>`,
        foot: '<button class="btn" data-close>Hủy</button><button class="btn primary" id="mtCOk">Ghi phản ánh</button>',
        onMount: (m, close) => { m.querySelector('#mtCOk').onclick = () => {
          const v = id => (m.querySelector('#' + id) || {}).value || '';
          const desc = v('mtCd').trim(); if (!desc) return UI.toast('Ghi nội dung khách phản ánh', 'err');
          Store.act('CustomerComplaint/Create', { form: { CustomerId: c.customerId, SourceChannel: v('mtCs'), CategoryCode: v('mtCk'), Severity: v('mtCv'), Description: desc }, tables: ['CustomerComplaint', 'ComplaintHistory'] })
            .then(r => { if (!r.ok) return; close(); UI.toast('Đã ghi phản ánh – CSKH nhận việc', 'ok'); });
        }; } });
    }

    load();
  };
})();
