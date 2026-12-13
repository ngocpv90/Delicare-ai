import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, forkJoin, map, shareReplay } from 'rxjs';
import { PortalData, PortalProduct, PortalTexts } from './portal.model';
import { PortalContentDto, RetailApiService, RetailCatalogDto, WeeklyMenuDto } from './retail-api.service';

const list = (v: string[] | string | undefined): string[] =>
  Array.isArray(v) ? v : (v || '').split(';').map((t) => t.trim()).filter(Boolean);

/**
 * Nội dung trang khách lẻ.
 * - Thông tin công ty, đầu trang chủ, điểm nổi bật, các bước, giới thiệu, chính sách, ghi chú thực đơn: soạn trên màn quản trị
 *   #/sal-portal-content (RetailPortal/GetContent – PORTAL-CONTENT-1); phần chưa soạn / API lỗi → file cấu hình assets/portal/portal-data.json.
 * - Sản phẩm + giá (RetailPortal/GetCatalog) và thực đơn tuần đã công bố (RetailPortal/GetWeeklyMenu): máy chủ khi có (RETAIL-1);
 *   chưa có API / lỗi → dùng phần tương ứng trong file cấu hình (catalogSource / menuSource = 'file').
 */
@Injectable({ providedIn: 'root' })
export class PortalDataService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(RetailApiService);

  public readonly data$: Observable<PortalData> = forkJoin([
    this.http.get<PortalData>('assets/portal/portal-data.json'),
    this.api.catalog(),
    this.api.weeklyMenu(),
    this.api.content(),
    this.api.status(),
  ]).pipe(
    map(([file, catalog, menu, content, status]) => {
      let d: PortalData = { ...file, catalogSource: 'file', menuSource: 'file' };
      if (status && status.enabled === false) d = { ...d, retailPaused: true, retailPausedMessage: status.message || '' };
      if (content) d = this.withContent(d, content);
      if (catalog) d = this.withCatalog(d, catalog);
      if (menu) d = this.withMenu(d, menu);
      return this.withTexts(d);
    }),
    shareReplay(1),
  );

  /** PORTAL-CONTENT-1: phần đã soạn trên hệ thống thay phần tương ứng của file; phần chưa soạn giữ nguyên file. */
  private withContent(file: PortalData, c: PortalContentDto): PortalData {
    const d: PortalData = { ...file };
    if (c.company) d.company = { ...file.company, ...c.company, orderCutoffHour: file.company.orderCutoffHour };
    if (c.hero) d.hero = c.hero;
    if (c.highlights?.length) d.highlights = c.highlights;
    if (c.steps?.length) d.steps = c.steps;
    if (c.about) d.about = { ...c.about, values: c.about.values || [] };
    if (c.menuNote !== undefined) d.weeklyMenu = { ...file.weeklyMenu, note: c.menuNote };
    if (Array.isArray(c.policies)) d.policies = c.policies;
    if (c.texts) d.texts = { ...file.texts, ...c.texts };
    return d;
  }

  /** Ô chữ để trống → chữ mặc định (số bước + giờ chốt đơn tự tính theo dữ liệu thật). */
  private withTexts(d: PortalData): PortalData {
    const t = { ...(d.texts || {}) } as PortalTexts;
    const def: PortalTexts = {
      homeProductsTitle: 'Món được đặt nhiều',
      homeProductsText: 'Suất ăn nấu trong ngày, đóng hộp kín, giao theo buổi.',
      homeStepsTitle: `Đặt hàng chỉ ${d.steps.length} bước`,
      homeStepsText: `Đơn cho ngày mai chốt trước ${d.company.orderCutoffHour ?? 20}:00 hôm nay.`,
      homePoliciesTitle: 'Chính sách mua hàng',
      homePoliciesText: '',
      ctaTitle: 'Đặt suất ăn cho văn phòng, nhà máy?',
      ctaText: '',
      productsTitle: 'Sản phẩm',
      productsText: '',
      contactTitle: 'Liên hệ đặt hàng',
      contactZaloText: '',
      contactAddressTitle: 'Bếp trung tâm',
      b2bTitle: 'Khách hàng doanh nghiệp',
      b2bText: '',
    };
    for (const k of Object.keys(def) as (keyof PortalTexts)[]) {
      if (!t[k] || !String(t[k]).trim()) t[k] = def[k];
    }
    return { ...d, texts: t };
  }

  private withCatalog(file: PortalData, c: RetailCatalogDto): PortalData {
    const products: PortalProduct[] = c.products.map((p, i) => ({
      id: p.id,
      code: p.code,
      categoryId: p.categoryCode,
      name: p.name,
      price: Number(p.price) || 0,
      unit: p.unit,
      description: p.description || '',
      tags: list(p.tags),
      meals: list(p.mealTypes),
      icon: p.icon || 'restaurant',
      imageUrl: p.imageUrl || undefined,
      tone: i % 2 ? 'orange' : 'green',
    }));
    const used = new Set(products.map((p) => p.categoryId));
    const categories = (c.categories?.length ? c.categories.map((x) => ({ id: x.code, name: x.name })) : file.categories).filter((x) => used.has(x.id));
    return { ...file, products, categories, catalogSource: 'api' };
  }

  private withMenu(file: PortalData, m: WeeklyMenuDto): PortalData {
    const fmt = (iso: string) => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}` : '');
    return {
      ...file,
      menuSource: 'api',
      weeklyMenu: {
        title: m.title || file.weeklyMenu.title,
        note: file.weeklyMenu.note,
        meals: m.meals?.length ? m.meals : file.weeklyMenu.meals,
        days: m.days.map((x) => ({ day: x.date ? `${x.day} ${fmt(x.date)}` : x.day, date: x.date, meals: x.meals })),
      },
    };
  }
}
