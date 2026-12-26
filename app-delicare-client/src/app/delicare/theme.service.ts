import { Injectable } from '@angular/core';
import { versioned } from '../helpers/asset-version';

export type AppTheme = 'delicare' | 'w3crm';

const DELICARE_CSS_ID = 'dc-theme';
const DELICARE_CSS_HREF = 'assets/delicare/css/app.css';
const NET_CSS_ID = 'dc-net';
const NET_CSS_HREF = 'assets/delicare/css/net.css';

/**
 * NET-1 (D-219): giao diện nét hơn (màu đủ tương phản, dòng nén, xếp lại trang chi tiết – giữ cỡ chữ, cỡ nút).
 * ĐÚNG MỘT CHỖ bật / tắt: true = gắn lớp `net` ở <html> + nạp net.css SAU app.css (mọi trang: màn nghiệp vụ, đăng nhập…);
 * false = về đúng giao diện cũ. Mọi quy tắc trong net.css bắt đầu bằng `html.net`.
 */
export const NET_UI = true;

/**
 * Toàn bộ ứng dụng dùng theme W3CRM (style.css + custom.css + clinic.css khai báo trong src/index.html).
 * - 'delicare': màn hình nghiệp vụ do engine vẽ – nạp THÊM assets/delicare/css/app.css (lớp bổ sung cho các
 *   thành phần của engine: thẻ số liệu, ngăn kéo, kanban, lưới ca…), KHÔNG tắt CSS của theme.
 * - 'w3crm': trang đăng nhập / trang của template – chỉ CSS của theme.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private current: AppTheme | null = null;

  public use(theme: AppTheme): void {
    if (this.current === theme) {
      return;
    }
    this.current = theme;
    const isDelicare = theme === 'delicare';
    let dc = document.getElementById(DELICARE_CSS_ID) as HTMLLinkElement | null;
    if (!dc && isDelicare) {
      dc = document.createElement('link');
      dc.id = DELICARE_CSS_ID;
      dc.rel = 'stylesheet';
      dc.href = versioned(DELICARE_CSS_HREF);
      document.head.appendChild(dc);
    }
    if (dc) {
      dc.disabled = !isDelicare;
    }
    this.applyNet(dc);
    document.body.classList.toggle('dc-body', isDelicare);
  }

  /** NET-1: lớp `net` ở <html> + net.css luôn nằm SAU app.css (app.css nạp muộn → chèn app.css trước net.css). */
  private applyNet(dc: HTMLLinkElement | null): void {
    document.documentElement.classList.toggle('net', NET_UI);
    if (!NET_UI) {
      return;
    }
    // NET-FIX-2 (D-226): màu thanh trình duyệt điện thoại theo nút chính mới (index.html giữ #6F9131 cho giao diện cũ)
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', '#579730');
    let net = document.getElementById(NET_CSS_ID) as HTMLLinkElement | null;
    if (!net) {
      net = document.createElement('link');
      net.id = NET_CSS_ID;
      net.rel = 'stylesheet';
      net.href = versioned(NET_CSS_HREF);
      document.head.appendChild(net);
    }
    if (dc && dc.compareDocumentPosition(net) & Node.DOCUMENT_POSITION_PRECEDING) {
      document.head.insertBefore(dc, net);
    }
  }
}
