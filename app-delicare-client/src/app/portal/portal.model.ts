// Kiểu dữ liệu của trang khách lẻ (cổng công khai) – đọc từ assets/portal/portal-data.json.
export interface PortalCompany {
  brand: string;
  legalName: string;
  slogan: string;
  address: string;
  phone: string;
  phoneHref: string;
  zalo: string;
  email: string;
  website: string;
  workingHours: string;
  /** Giờ chốt đơn cho ngày hôm sau (mặc định 20). */
  orderCutoffHour?: number;
}

export interface PortalIconText {
  icon?: string;
  title: string;
  text: string;
}

export interface PortalCategory {
  id: string;
  name: string;
}

export interface PortalProduct {
  /** Id máy chủ (GUID) khi danh mục lấy từ API; mã trong file cấu hình khi dùng file dự phòng. */
  id: string;
  /** Mã sản phẩm máy chủ (SPL-NNNNN). */
  code?: string;
  categoryId: string;
  name: string;
  price: number;
  unit: string;
  description: string;
  tags: string[];
  icon: string;
  /** Ảnh sản phẩm (có thì hiện thay biểu tượng). */
  imageUrl?: string;
  tone: 'green' | 'orange';
  /** Bữa được bán (Sáng / Trưa / Tối); trống = mọi bữa. */
  meals?: string[];
}

export interface PortalMenuDay {
  day: string;
  /** Ngày (yyyy-MM-dd) khi thực đơn lấy từ máy chủ – để tô "hôm nay" đúng ngày. */
  date?: string;
  meals: Partial<Record<string, string[]>>;
}

export interface PortalPolicy {
  slug: string;
  title: string;
  icon: string;
  sections: { heading: string; items: string[] }[];
}

/** Chữ trên các trang (PORTAL-CONTENT-2) – sửa trên #/sal-portal-content, tab "Chữ trên các trang". Ô trống → chữ mặc định. */
export interface PortalTexts {
  homeProductsTitle: string;
  homeProductsText: string;
  /** Trống → "Đặt hàng chỉ N bước" (N = số bước). */
  homeStepsTitle: string;
  /** Trống → "Đơn cho ngày mai chốt trước HH:00 hôm nay." theo giờ chốt đơn. */
  homeStepsText: string;
  homePoliciesTitle: string;
  homePoliciesText: string;
  ctaTitle: string;
  ctaText: string;
  productsTitle: string;
  productsText: string;
  contactTitle: string;
  contactZaloText: string;
  contactAddressTitle: string;
  b2bTitle: string;
  b2bText: string;
}

export interface PortalData {
  company: PortalCompany;
  texts: PortalTexts;
  hero: { eyebrow: string; title: string; subtitle: string };
  highlights: PortalIconText[];
  steps: PortalIconText[];
  categories: PortalCategory[];
  products: PortalProduct[];
  weeklyMenu: { title: string; note: string; meals: string[]; days: PortalMenuDay[] };
  policies: PortalPolicy[];
  about: { title: string; paragraphs: string[]; values: PortalIconText[] };
  /** Nguồn danh mục sản phẩm: 'api' (máy chủ) hoặc 'file' (file cấu hình – chưa có API). */
  catalogSource?: 'api' | 'file';
  /** false: trang khách lẻ tắt – vào #/ về trang đăng nhập (xem trước: #/?xemtruoc=1). Mặc định bật khi thiếu. */
  portalEnabled?: boolean;
  /** GOLIVE-1.1 (D-194 gói 8): máy chủ báo Bán lẻ tạm ngừng → trang "Tạm ngừng nhận đơn" (xem trước vẫn mở bằng #/?xemtruoc=1). */
  retailPaused?: boolean;
  retailPausedMessage?: string;
  /** Nguồn thực đơn tuần: 'api' (thực đơn đã công bố trên hệ thống) hoặc 'file'. */
  menuSource?: 'api' | 'file';
}

export interface CartLine {
  productId: string;
  productCode?: string;
  name: string;
  price: number;
  unit: string;
  quantity: number;
}
