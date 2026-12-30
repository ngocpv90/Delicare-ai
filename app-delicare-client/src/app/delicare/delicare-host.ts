import { HttpClient, HttpErrorResponse, HttpEventType } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { DOMAIN_ROUTER, URL_API } from '../helpers/constant-helper';
import { User } from '../helpers/user';
import type { ArticleEditor, ArticleEditorOptions } from './article-editor';

/** Quyền của một màn hình theo đúng khóa engine mockup dùng (Store.perm). */
export interface ScreenPermission {
  access: boolean;
  add?: boolean;
  edit?: boolean;
  del?: boolean;
  exp?: boolean;
  print?: boolean;
  imp?: boolean;
}

export interface HostMenuItem {
  name: string;
  /** MetaLink đã bỏ tiền tố '#/' (vd. 'crm-order', 'wf-inbox?type=scm-po'). */
  link: string;
}
export interface HostMenuGroup {
  name: string;
  /** UI-6.53.2: biểu tượng nhóm chọn ở Cấu hình menu (ObjectMenu.IconName); trống = biểu tượng mặc định theo tên nhóm. */
  icon?: string | null;
  items: HostMenuItem[];
}

/** Cầu nối Angular ↔ engine giao diện DELICARE (assets/delicare/js) – gán vào window.DC_HOST. */
export interface DelicareHost {
  user: User | null;
  /** Menu theo database (ObjectMenu × UserRole, đã lọc mục không được xem), xếp theo OrderShow – engine dựng sidebar từ đây. */
  menu: HostMenuGroup[];
  hashBase: string;
  get(path: string): Promise<any>;
  /** body: FormData ([FromForm]) hoặc object thường (gửi JSON cho action [FromBody]). */
  send(method: 'POST' | 'PUT' | 'DELETE', path: string, body?: FormData | object): Promise<any>;
  /** Tải tệp (in phiếu PDF, xuất Excel…) kèm token. Server trả JSON (từ chối) thì resolve { ok: false, message }. */
  /** opts.print: tệp PDF mở thẳng hộp thoại in của trình duyệt (tem lô → máy in nhiệt), không lưu xuống máy; không in được thì tải về như cũ. */
  download(path: string, body?: object, opts?: { print?: boolean }): Promise<{ ok: boolean; message?: string; fileName?: string; printed?: boolean }>;
  /** KB-VIEW-1: đọc tệp kèm token (ảnh trong tài liệu kho) – trả Blob, không lưu xuống máy; từ chối / lỗi → null. */
  blob(path: string): Promise<Blob | null>;
  /** PORTAL-BV-1: tải tệp lên có tiến độ (0 – 100). Trả thân phản hồi của máy chủ. */
  upload(path: string, body: FormData, onProgress: (percent: number) => void): Promise<any>;
  /** PORTAL-BV-1: trình soạn bài viết (Tiptap) – chỉ tải mã khi gọi lần đầu. */
  articleEditor(options: ArticleEditorOptions): Promise<ArticleEditor>;
  perm(screenId: string): ScreenPermission;
  /** UI-6.53.3: tải lại menu + quyền của người đang đăng nhập (User/GetCurrent) sau khi lưu Cấu hình menu – true nếu đã cập nhật. */
  reloadMenu(): Promise<boolean>;
  errorText(error: any): string;
  logout(): void;
}

// Màn hình điều hướng / tổng quan không gắn bảng: ai đăng nhập cũng xem được.
// FIX-1.5: dash-exec theo quyền (MENU-5 – không phải ai cũng xem Bảng điều hành; trước đây mở cho mọi người → trang chủ báo 403).
const OPEN_SCREENS = new Set(['flow-e2e', 'hr-my', 'home', 'sys-import']); // MENU-6 (D-201 b): sys-catalog có dòng quyền riêng (Xem khi có quyền 1 danh mục) – không còn mở chung; // sys-import: danh sách lọc theo quyền Nhập của màn đích (UG-1 C-03)
const FULL: ScreenPermission = { access: true, add: true, edit: true, del: true, exp: true, print: true, imp: true };

export function createDelicareHost(http: HttpClient, user: User | null, logout: () => void): DelicareHost {
  // listMenu (UserRole × ObjectMenu của nhóm): cấp 1 + cấp 2. MetaLink theo spec = '#/<screen-id>'.
  const byLink = new Map<string, any>();
  const indexLinks = (listMenu: any[]) => {
    byLink.clear();
    listMenu.flatMap((x: any) => [x, ...(x.children ?? [])]).forEach((m) => {
      const link = String(m.metaLink ?? '').trim();
      if (link) {
        byLink.set(link.replace(/^#\//, ''), m);
      }
    });
  };
  indexLinks(user?.listMenu ?? []);
  const url = (path: string) => URL_API + path;
  const menu = buildHostMenu(user?.listMenu ?? []);

  return {
    user,
    menu,
    // Hàm thường (không phải arrow): window.DC_HOST là bản sao trải ({ ...host, cache }) – `this` là chính DC_HOST engine đang đọc.
    async reloadMenu(this: DelicareHost): Promise<boolean> {
      try {
        const res = await firstValueFrom(http.get<any>(url('User/GetCurrent')));
        const list = res?.data?.listMenu;
        if (!Array.isArray(list)) {
          return false;
        }
        indexLinks(list);
        this.menu = buildHostMenu(list);
        if (this.user) {
          (this.user as any).listMenu = list;
        }
        return true;
      } catch {
        return false;
      }
    },
    hashBase: `#/${DOMAIN_ROUTER}/`,
    get: (path) => firstValueFrom(http.get<any>(url(path))),
    send: (method, path, body) => {
      switch (method) {
        case 'POST':
          return firstValueFrom(http.post<any>(url(path), body ?? null));
        case 'PUT':
          return firstValueFrom(http.put<any>(url(path), body ?? null));
        default:
          return firstValueFrom(http.delete<any>(url(path)));
      }
    },
    upload: (path, body, onProgress) =>
      new Promise((resolve, reject) => {
        http.post<any>(url(path), body, { reportProgress: true, observe: 'events' }).subscribe({
          next: (e: any) => {
            // JwtInterceptor trả chuỗi thay cho sự kiện khi hết phiên.
            if (typeof e === 'string') resolve(e);
            else if (e.type === HttpEventType.UploadProgress && e.total) onProgress(Math.round((e.loaded / e.total) * 100));
            else if (e.type === HttpEventType.Response) resolve(e.body);
          },
          error: reject,
        });
      }),
    articleEditor: (options) => import('./article-editor').then((m) => m.createArticleEditor(options)),
    blob: async (path) => {
      try {
        const res: any = await firstValueFrom(http.get(url(path), { responseType: 'blob' }));
        return res instanceof Blob && !(res.type || '').includes('json') ? res : null;
      } catch {
        return null;
      }
    },
    download: async (path, body, opts) => {
      const req = body
        ? http.post(url(path), body, { responseType: 'blob', observe: 'response' })
        : http.get(url(path), { responseType: 'blob', observe: 'response' });
      const res: any = await firstValueFrom(req);
      // JwtInterceptor nuốt 401/403 và trả chuỗi message thay cho HttpResponse.
      if (typeof res === 'string') {
        return { ok: false, message: res };
      }
      const blob: Blob | null = res?.body ?? null;
      if (!blob) {
        return { ok: false, message: 'Không có dữ liệu tệp' };
      }
      if ((blob.type || '').includes('json')) {
        let message = 'Lỗi API';
        try {
          const json = JSON.parse(await blob.text());
          message = json?.responseMessage || json?.message || message;
        } catch {
          /* giữ message mặc định */
        }
        return { ok: false, message };
      }
      const cd = String(res.headers?.get('content-disposition') ?? '');
      const star = /filename\*=UTF-8''([^;]+)/i.exec(cd);
      const plain = /filename="?([^";]+)"?/i.exec(cd);
      const fileName = star ? decodeURIComponent(star[1]) : plain ? plain[1] : 'tai-ve';
      const href = URL.createObjectURL(blob);
      // In thẳng: nạp PDF vào khung ẩn rồi gọi hộp thoại in (Chrome chạy với --kiosk-printing thì in luôn ra máy in mặc định, không hỏi).
      if (opts?.print && (blob.type || '').includes('pdf')) {
        const printed = await new Promise<boolean>((resolve) => {
          try {
            document.getElementById('dcPrintFrame')?.remove();
            const fr = document.createElement('iframe');
            fr.id = 'dcPrintFrame';
            fr.style.cssText = 'position:fixed;right:0;bottom:0;width:0;height:0;border:0';
            const timer = setTimeout(() => resolve(false), 8000);
            fr.onload = () => {
              clearTimeout(timer);
              setTimeout(() => {
                try {
                  fr.contentWindow!.focus();
                  fr.contentWindow!.print();
                  resolve(true);
                } catch {
                  resolve(false);
                }
              }, 300);
            };
            fr.src = href;
            document.body.appendChild(fr);
          } catch {
            resolve(false);
          }
        });
        if (printed) {
          setTimeout(() => URL.revokeObjectURL(href), 600000);
          return { ok: true, fileName, printed: true };
        }
      }
      const a = document.createElement('a');
      a.href = href;
      a.download = fileName;
      document.body.appendChild(a);
      a.click();
      a.remove();
      setTimeout(() => URL.revokeObjectURL(href), 60000);
      return { ok: true, fileName };
    },
    perm: (screenId) => {
      if (user?.isAdmin) {
        return FULL;
      }
      const m = byLink.get(screenId);
      if (!m) {
        return OPEN_SCREENS.has(screenId) ? { access: true } : { access: false };
      }
      return {
        access: !!m.allowAccess,
        add: !!m.allowAdd,
        edit: !!m.allowEdit,
        del: !!m.allowDelete,
        exp: !!m.allowExport,
        print: !!m.allowPrint,
        imp: !!m.allowImport,
      };
    },
    errorText: (error) => {
      if (error instanceof HttpErrorResponse) {
        if (error.status === 0) return 'Không kết nối được server';
        if (error.status === 401) return 'Hết phiên đăng nhập (401)';
        if (error.status === 403) return 'Tài khoản không có quyền thao tác này (403)';
        if (error.status === 404) return 'API chưa có (404)';
        const body = error.error;
        const text = typeof body === 'string' ? body : body?.responseMessage || body?.title || body?.message;
        return `${text || error.statusText || 'Lỗi API'} (${error.status})`;
      }
      // JwtInterceptor nuốt lỗi 401/403 và trả về chuỗi message thay cho dữ liệu.
      if (typeof error === 'string') return error;
      return error?.message || 'Lỗi không xác định';
    },
    logout,
  };
}

/** listMenu (UserRole × ObjectMenu của nhóm, cấp 1 + cấp 2) → nhóm sidebar theo OrderShow, chỉ mục được Xem. */
export function buildHostMenu(listMenu: any[]): HostMenuGroup[] {
  const byOrder = (a: any, b: any) => (a.orderShow ?? 0) - (b.orderShow ?? 0);
  return [...listMenu]
    .sort(byOrder)
    .map((g: any) => ({
      name: String(g.objectMenuName ?? ''),
      icon: g.iconName ? String(g.iconName) : null,
      items: [...(g.children ?? [])]
        .filter((c: any) => !!c.allowAccess)
        .sort(byOrder)
        .map((c: any) => ({ name: String(c.objectMenuName ?? ''), link: String(c.metaLink ?? '').trim().replace(/^#\//, '') }))
        .filter((i: HostMenuItem) => !!i.link),
    }))
    .filter((g) => g.items.length > 0);
}
