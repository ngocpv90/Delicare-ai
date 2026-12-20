import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { AUTHEN, URL_API } from '../helpers/constant-helper';
import { ThemeService } from '../delicare/theme.service';

/** Kết quả chuẩn của API: { data, responseCode, responseMessage }. */
interface Res<T> { data: T | null; responseCode: number; responseMessage?: string }
interface PublicInfo { stationCode?: string; stationName?: string; areaName?: string; botLink?: string | null }
interface Resolve {
  stationCode?: string; stationName?: string; areaName?: string; stationHasGps?: boolean; radiusMeters?: number;
  stationLatitude?: number | null; stationLongitude?: number | null;
  employeeId?: string | null; employeeName?: string; employeeCode?: string; positionName?: string;
  nextAction?: 'checkIn' | 'checkOut' | null; shiftCode?: string; shiftName?: string; plannedStart?: string; plannedEnd?: string; message?: string;
}
interface CheckResult { eventAt?: string; isValid?: boolean | null; isDuplicate?: boolean; lateMinutes?: number; earlyLeaveMinutes?: number; note?: string; listWarning?: string[]; workstationName?: string }

type View = 'loading' | 'invalid' | 'choose' | 'redirect' | 'check' | 'result';
type Gps = 'wait' | 'ok' | 'fail';

/** Lựa chọn "Nhớ lựa chọn trên máy này" (D-158 c): 'tg' = tự mở bot, 'web' = đăng nhập web. */
const CHOICE_KEY = 'dc-cc-choice';
const store = {
  get: (): string | null => { try { return localStorage.getItem(CHOICE_KEY); } catch { return null; } },
  set: (v: string): void => { try { localStorage.setItem(CHOICE_KEY, v); } catch { /* chế độ riêng tư */ } },
  clear: (): void => { try { localStorage.removeItem(CHOICE_KEY); } catch { /* chế độ riêng tư */ } },
};

/**
 * ATT-QR-1.2 (D-158 c, d, f): trang mở từ tờ QR dán ở trạm – <c>/cc/&lt;mã trạm&gt;.&lt;chữ ký&gt;</c> (index.html đổi sang <c>/#/cc/…</c>).
 * Đã đăng nhập web → màn chấm công 1 nút (Vào ca / Ra ca theo ca hiện có), GPS lấy ngay (chờ ≤ 10 giây, Thử lại), thiếu vị trí vẫn cho chấm (chờ quản lý xác nhận).
 * Chưa đăng nhập → chọn Chấm bằng Telegram (deep link bot Vận hành start=CC_…) / Đăng nhập web, "Nhớ lựa chọn trên máy này" bật sẵn.
 * Mã sai / đã "In lại mã mới" → "Mã QR không hợp lệ hoặc đã được thay – báo quản lý". Kết quả: màn màu lớn nhìn từ xa.
 */
@Component({
  selector: 'app-attendance-qr',
  standalone: true,
  template: `
<div class="cc">
  @switch (view()) {
    @case ('loading') { <div class="cc-center"><div class="cc-spin"></div><p>Đang kiểm tra mã QR…</p></div> }
    @case ('invalid') {
      <div class="cc-res r-bad"><div class="ic">!</div><h2>Không chấm được</h2><p class="big-p">{{ error() }}</p></div>
    }
    @case ('redirect') {
      <div class="cc-center"><div class="cc-spin"></div><p>Đang mở Telegram…</p>
        <a class="cc-btn" [href]="pub()?.botLink">Mở bot Vận hành</a>
        <button class="cc-lnk" (click)="changeChoice()">Đổi cách chấm</button></div>
    }
    @case ('choose') {
      <div class="cc-choose">
        <div class="brand">DELI-CARE</div>
        <h2>Chấm công tại {{ stationName() }}</h2>
        <p>Chọn cách chấm công trên điện thoại này</p>
        <button class="opt" [disabled]="!pub()?.botLink" (click)="useTelegram()">
          <i class="tg">✈</i><div><b>Chấm bằng Telegram</b><span>{{ pub()?.botLink ? 'Mở bot Vận hành – không cần mật khẩu' : 'Chưa cấu hình bot Vận hành – dùng web' }}</span></div>
        </button>
        <button class="opt" (click)="useWeb()">
          <i class="pri">D</i><div><b>{{ logged ? 'Chấm trên web' : 'Đăng nhập web' }}</b><span>{{ logged ? 'Dùng tài khoản đang đăng nhập' : 'Lần sau quét là chấm ngay' }}</span></div>
        </button>
        <label class="rem"><input type="checkbox" [checked]="remember" (change)="remember = $any($event.target).checked" /> Nhớ lựa chọn trên máy này</label>
      </div>
    }
    @case ('check') {
      @if (info(); as r) {
        <div class="cc-scr">
          <div class="who"><div class="av">{{ initials(r.employeeName) }}</div><div><b>{{ r.employeeName || 'Tài khoản chưa gắn nhân viên' }}</b>
            <span>{{ join(r.positionName, r.employeeCode) }}</span></div></div>
          <div class="place">
            <b>{{ r.stationName || r.stationCode }}</b>
            <div class="row"><span>{{ r.shiftName || r.shiftCode || 'Chưa có ca' }}</span><span>{{ hm(r.plannedStart) }}{{ r.plannedEnd ? ' – ' + hm(r.plannedEnd) : '' }}</span></div>
            @switch (gps()) {
              @case ('wait') { <span class="gps g-wait">◌ Đang lấy vị trí…</span> }
              @case ('ok') { <span class="gps" [class.g-ok]="inside()" [class.g-warn]="!inside()">{{ inside() ? '● Trong khu vực' : '⚠ Ngoài khu vực' }}{{ distance() !== null ? ' · ' + distance() + ' m' : '' }}</span> }
              @case ('fail') {
                <span class="gps g-warn">⚠ Chưa lấy được vị trí</span>
                <div class="hint">{{ gpsHint() }} Vẫn chấm được – lần chấm sẽ chờ quản lý xác nhận.</div>
              }
            }
          </div>
          @if (gps() === 'fail') { <button class="cc-btn retry" (click)="locate()">Thử lấy vị trí lại</button> }
          @if (error()) { <div class="err">{{ error() }}</div> }
          @if (r.nextAction) {
            <button class="big" [class.out]="r.nextAction === 'checkOut'" [disabled]="busy() || gps() === 'wait'" (click)="submit()">
              {{ busy() ? 'Đang ghi…' : (r.nextAction === 'checkOut' ? 'Ra ca' : 'Vào ca') + (gps() === 'fail' ? ' (thiếu vị trí)' : '') }}
            </button>
          } @else {
            <div class="err">{{ r.message || 'Hiện không có ca để vào / ra.' }}</div>
            <button class="cc-btn" (click)="go('/quan-tri/home?tab=todo')">Xem lịch ca</button>
          }
          <button class="cc-lnk" (click)="changeChoice()">Chấm bằng Telegram / đổi cách chấm</button>
        </div>
      }
    }
    @case ('result') {
      @if (result(); as x) {
        <div class="cc-res" [class.r-ok]="x.isValid !== false" [class.r-warn]="x.isValid === false">
          <div class="ic">{{ x.isValid === false ? '!' : '✓' }}</div>
          <h2>{{ resultTitle() }}</h2>
          <div class="t">{{ hm(x.eventAt) }}</div>
          <p>{{ join(info()?.shiftName || info()?.shiftCode, x.workstationName || info()?.stationName) }}</p>
          <p><b>{{ resultLine() }}</b></p>
          @if (x.isDuplicate) { <p>Đã chấm trước đó – không ghi trùng</p> }
        </div>
        <button class="cc-lnk" (click)="go('/quan-tri/home?tab=todo')">Xem lịch ca tuần này</button>
      }
    }
  }
</div>`,
  styles: [`
:host{position:fixed;inset:0;z-index:2000;overflow:auto;background:#F6F8F4;--line:#E4E9DC;--ink:#1C2414;--mut:#5E6853;--pri:#4F6B1F;--pri2:#EEF3E4;--org:#B5590F;--orgbg:#FDF1E4;--grn:#3D7A1F;--grnbg:#EAF4E2;--red:#B3261E;--redbg:#FCEDEA;--tg:#2AABEE;color:var(--ink);font:16px/1.5 "Be Vietnam Pro",system-ui,sans-serif}
*{box-sizing:border-box;min-width:0}
.cc{max-width:480px;margin:0 auto;min-height:100%;display:flex;flex-direction:column;padding:18px 18px calc(18px + env(safe-area-inset-bottom))}
button,.cc-btn{font:inherit;cursor:pointer;border:1px solid var(--line);background:#fff;color:var(--ink);border-radius:12px;min-height:48px;padding:0 16px;display:inline-flex;align-items:center;justify-content:center;gap:8px;text-decoration:none}
button:focus-visible,.cc-btn:focus-visible{outline:2px solid var(--pri);outline-offset:2px}
button[disabled]{opacity:.55;cursor:default}
.cc-center{flex:1;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:14px;text-align:center;color:var(--mut)}
.cc-spin{width:44px;height:44px;border-radius:50%;border:4px solid var(--pri2);border-top-color:var(--pri);animation:sp 1s linear infinite}@keyframes sp{to{transform:rotate(360deg)}}
.cc-scr{flex:1;display:flex;flex-direction:column}
.who{display:flex;gap:12px;align-items:center}.av{width:48px;height:48px;border-radius:14px;background:var(--pri2);color:var(--pri);display:grid;place-items:center;font-weight:700;flex:none}
.who b{display:block;font-size:17px}.who span{font-size:14px;color:var(--mut)}
.place{margin-top:16px;padding:14px 16px;border:1px solid var(--line);border-radius:16px;background:#fff}
.place b{font-size:18px}.place .row{display:flex;justify-content:space-between;gap:8px;margin-top:4px;color:var(--mut)}
.gps{display:inline-flex;gap:6px;align-items:center;font-size:14px;font-weight:600;padding:4px 10px;border-radius:20px;margin-top:10px}
.g-ok{background:var(--grnbg);color:var(--grn)}.g-warn{background:var(--orgbg);color:var(--org)}.g-wait{background:var(--pri2);color:var(--mut)}
.hint{font-size:14px;color:var(--mut);margin-top:8px}
.retry{margin-top:12px;width:100%}
.err{margin-top:14px;padding:12px 14px;border-radius:12px;background:var(--redbg);color:var(--red);font-size:15px}
.big{margin-top:auto;min-height:80px;border-radius:20px;font-size:24px;font-weight:800;background:var(--pri);border-color:var(--pri);color:#fff;width:100%}
.big.out{background:#2F5C8A;border-color:#2F5C8A}
.cc-scr .big{margin-top:auto}.cc-scr .err+.cc-btn{margin-top:12px}
.cc-lnk{border:0;background:none;color:var(--pri);font-weight:600;min-height:48px;padding:0;margin-top:8px;font-size:15px;width:100%}
.cc-res{flex:1;border-radius:24px;display:flex;flex-direction:column;align-items:center;justify-content:center;text-align:center;padding:24px}
.cc-res .ic{width:96px;height:96px;border-radius:50%;display:grid;place-items:center;font-size:50px;font-weight:800;color:#fff}
.cc-res h2{font-size:28px;margin:16px 0 2px}.cc-res .t{font-size:48px;font-weight:800;letter-spacing:-1px}.cc-res p{margin:6px 0 0;color:var(--mut)}.cc-res .big-p{font-size:18px;color:var(--ink)}
.r-ok{background:var(--grnbg)}.r-ok .ic{background:var(--grn)}.r-warn{background:var(--orgbg)}.r-warn .ic{background:var(--org)}.r-bad{background:var(--redbg)}.r-bad .ic{background:var(--red)}
.cc-choose .brand{font-weight:800;color:var(--pri);letter-spacing:.5px;font-size:14px}
.cc-choose h2{font-size:22px;margin:6px 0 4px}.cc-choose p{margin:0 0 18px;color:var(--mut);font-size:15px}
.opt{width:100%;min-height:76px;justify-content:flex-start;text-align:left;padding:12px 14px;margin-bottom:12px;border-radius:18px}
.opt i{width:44px;height:44px;border-radius:12px;display:grid;place-items:center;font-style:normal;font-weight:800;color:#fff;flex:none}.opt i.tg{background:var(--tg)}.opt i.pri{background:var(--pri)}
.opt b{display:block;font-size:17px}.opt span{font-size:14px;color:var(--mut)}
.rem{display:flex;gap:12px;align-items:center;font-size:15px;margin-top:4px;min-height:44px}.rem input{width:22px;height:22px}
`],
})
export class AttendanceQrComponent implements OnInit, OnDestroy {
  private http = inject(HttpClient);
  private route = inject(ActivatedRoute);
  private router = inject(Router);

  readonly view = signal<View>('loading');
  readonly error = signal<string>('');
  readonly pub = signal<PublicInfo | null>(null);
  readonly info = signal<Resolve | null>(null);
  readonly gps = signal<Gps>('wait');
  readonly gpsHint = signal<string>('');
  readonly distance = signal<number | null>(null);
  readonly inside = signal<boolean>(false);
  readonly busy = signal<boolean>(false);
  readonly result = signal<CheckResult | null>(null);
  readonly stationName = (): string => this.info()?.stationName || this.pub()?.stationName || this.code().split('.')[0];

  token = '';
  logged = false;
  remember = true;
  private pos: GeolocationPosition | null = null;
  private gpsTimer: any;
  /** Chống chạm 2 lần: cùng 1 khóa cho mọi lần bấm trên trang này (máy chủ chống trùng theo ExternalEventId). */
  private readonly eventId = 'WEB:QR:' + Math.random().toString(36).slice(2) + Date.now().toString(36);

  constructor(theme: ThemeService) {
    theme.use('w3crm');
  }

  code(): string { return this.token; }

  ngOnInit(): void {
    this.token = decodeURIComponent(this.route.snapshot.paramMap.get('token') || '').trim();
    this.logged = this.isLogged();
    this.loadPublic().then((ok) => {
      if (!ok) return;
      if (this.logged) return this.loadResolve();
      const choice = store.get();
      if (choice === 'tg' && this.pub()?.botLink) return this.openTelegram();
      this.view.set('choose');
    });
  }

  ngOnDestroy(): void {
    clearTimeout(this.gpsTimer);
  }

  private isLogged(): boolean {
    try {
      const u = JSON.parse(localStorage.getItem(AUTHEN) || 'null');
      return !!u?.token && (!u.expireTime || u.expireTime > Date.now());
    } catch {
      return false;
    }
  }

  private loadPublic(): Promise<boolean> {
    return new Promise((done) => this.http.get<Res<PublicInfo>>(`${URL_API}AttendanceQr/Public`, { params: { code: this.token } }).subscribe({
      next: (r) => {
        if (r?.responseCode !== 200 || !r.data) { this.fail(r?.responseMessage); return done(false); }
        this.pub.set(r.data); done(true);
      },
      error: () => { this.fail('Không kết nối được máy chủ – kiểm tra mạng rồi quét lại.'); done(false); },
    }));
  }

  private loadResolve(): void {
    this.http.get<Res<Resolve>>(`${URL_API}AttendanceEvent/ResolveQr`, { params: { code: this.token } }).subscribe({
      next: (r) => {
        // JwtInterceptor nuốt 401 (token máy chủ không nhận – vd đổi khóa JWT) và trả chuỗi thay vì lỗi → coi như chưa đăng nhập,
        // không báo nhầm "Mã QR không hợp lệ".
        if (!r || typeof r !== 'object') return this.sessionLost();
        if (r.responseCode !== 200 || !r.data) return this.fail(r.responseMessage);
        this.info.set(r.data);
        this.view.set('check');
        // Luôn lấy vị trí khi trạm có tọa độ (kể cả chưa có ca – nhân viên biết mình đã đứng đúng chỗ chưa).
        if (r.data.stationHasGps) this.locate(); else { this.gps.set('fail'); this.gpsHint.set('Trạm chưa có tọa độ.'); }
      },
      error: (e) => {
        // Phiên hết hạn / tài khoản bị khóa → coi như chưa đăng nhập.
        if (e?.status === 401 || e?.status === 403) return this.sessionLost();
        this.fail('Không kết nối được máy chủ – kiểm tra mạng rồi quét lại.');
      },
    });
  }

  /** Phiên đăng nhập trên máy không còn hiệu lực → bỏ lựa chọn "web" đã nhớ, cho chọn lại Telegram / đăng nhập web. */
  private sessionLost(): void {
    this.logged = false;
    this.view.set('choose');
  }

  private fail(msg?: string): void {
    this.error.set(msg || 'Mã QR không hợp lệ hoặc đã được thay – báo quản lý');
    this.view.set('invalid');
  }

  /** GPS lấy ngay khi mở trang, chờ tối đa 10 giây (D-158 f). */
  locate(): void {
    this.gps.set('wait');
    this.gpsHint.set('');
    this.pos = null;
    const geo = typeof navigator !== 'undefined' ? navigator.geolocation : undefined;
    if (!geo || (typeof window !== 'undefined' && window.isSecureContext === false)) {
      this.gps.set('fail');
      this.gpsHint.set('Trình duyệt không cho lấy vị trí (cần https).');
      return;
    }
    clearTimeout(this.gpsTimer);
    this.gpsTimer = setTimeout(() => { if (this.gps() === 'wait') { this.gps.set('fail'); this.gpsHint.set('Chờ vị trí quá 10 giây.'); } }, 11000);
    geo.getCurrentPosition(
      (p) => {
        clearTimeout(this.gpsTimer);
        this.pos = p;
        const r = this.info();
        if (r?.stationLatitude != null && r?.stationLongitude != null) {
          const d = Math.round(this.meters(p.coords.latitude, p.coords.longitude, +r.stationLatitude, +r.stationLongitude));
          this.distance.set(d);
          this.inside.set(d <= (r.radiusMeters || 0));
        } else {
          this.distance.set(null);
          this.inside.set(false);
        }
        this.gps.set('ok');
      },
      (err) => {
        clearTimeout(this.gpsTimer);
        this.gps.set('fail');
        this.gpsHint.set(err?.code === 1 ? 'Chưa cho phép định vị – bật định vị cho trình duyệt rồi bấm Thử lại.' : 'Bật định vị rồi bấm Thử lại.');
      },
      { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 },
    );
  }

  private meters(lat1: number, lng1: number, lat2: number, lng2: number): number {
    const R = 6371000, rad = Math.PI / 180;
    const a = Math.sin(((lat2 - lat1) * rad) / 2) ** 2 + Math.cos(lat1 * rad) * Math.cos(lat2 * rad) * Math.sin(((lng2 - lng1) * rad) / 2) ** 2;
    return 2 * R * Math.asin(Math.sqrt(a));
  }

  submit(): void {
    const r = this.info();
    if (!r?.nextAction || this.busy()) return;
    this.busy.set(true);
    this.error.set('');
    let body = new HttpParams().set('SourceChannel', 'QR').set('QrCode', this.token).set('ExternalEventId', this.eventId + ':' + r.nextAction);
    if (this.pos) {
      body = body.set('Latitude', this.pos.coords.latitude.toFixed(7)).set('Longitude', this.pos.coords.longitude.toFixed(7));
    }
    const path = r.nextAction === 'checkOut' ? 'CheckOut' : 'CheckIn';
    this.http.post<Res<CheckResult>>(`${URL_API}AttendanceEvent/${path}`, body.toString(), { headers: { 'Content-Type': 'application/x-www-form-urlencoded' } }).subscribe({
      next: (x) => {
        this.busy.set(false);
        if (!x || typeof x !== 'object') return this.sessionLost();
        if (x.responseCode !== 200 || !x.data) { this.error.set(x?.responseMessage || 'Chưa chấm được – thử lại.'); return; }
        this.result.set(x.data);
        this.view.set('result');
      },
      error: () => { this.busy.set(false); this.error.set('Mất kết nối – bấm lại (không bị ghi trùng).'); },
    });
  }

  resultTitle(): string {
    const out = this.info()?.nextAction === 'checkOut', bad = this.result()?.isValid === false;
    return bad ? (out ? 'Đã ghi ra ca' : 'Đã ghi vào ca') : (out ? 'Đã ra ca' : 'Đã vào ca');
  }

  resultLine(): string {
    const x = this.result();
    if (!x) return '';
    if (x.isValid === false) return (x.listWarning && x.listWarning[0]) || x.note || 'Chờ quản lý xác nhận';
    if (this.info()?.nextAction === 'checkOut') return x.earlyLeaveMinutes ? `Về sớm ${x.earlyLeaveMinutes} phút` : 'Đủ giờ';
    return x.lateMinutes ? `Đi muộn ${x.lateMinutes} phút` : 'Đúng giờ';
  }

  useTelegram(): void {
    if (this.remember) store.set('tg');
    this.openTelegram();
  }

  private openTelegram(): void {
    const link = this.pub()?.botLink;
    if (!link) return;
    this.view.set('redirect');
    location.href = link;
  }

  useWeb(): void {
    if (this.remember) store.set('web');
    if (this.logged) { this.view.set('loading'); this.loadResolve(); return; }
    this.router.navigate(['/dang-nhap'], { queryParams: { returnUrl: '/cc/' + encodeURIComponent(this.token) } });
  }

  changeChoice(): void {
    store.clear();
    this.view.set('choose');
  }

  go(url: string): void {
    this.router.navigateByUrl(url);
  }

  hm(v?: string | null): string {
    if (!v) return '';
    const d = new Date(v);
    return isNaN(d.getTime()) ? '' : String(d.getHours()).padStart(2, '0') + ':' + String(d.getMinutes()).padStart(2, '0');
  }

  join(...parts: (string | null | undefined)[]): string {
    return parts.filter((p) => !!p).join(' · ');
  }

  initials(name?: string): string {
    return ((name || '?').trim().split(/\s+/).slice(-2).map((w) => w[0]).join('') || '?').toUpperCase();
  }
}
