import { DatePipe } from '@angular/common';
import { Component, OnDestroy, ViewEncapsulation, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { map, switchMap, tap } from 'rxjs';
import { Article, ArticleFile, ArticleResult, RetailApiService, fileKindLabel, fileSummary } from '../retail-api.service';

/** PORTAL-BV-1 (mockup 1, 2, 4): một bài viết. Nội dung đã lọc ở máy chủ và qua tiếp bộ lọc của Angular ([innerHTML]). */
@Component({
  selector: 'app-portal-article',
  standalone: true,
  imports: [DatePipe, RouterLink],
  encapsulation: ViewEncapsulation.None,
  styleUrls: ['../article.css'],
  template: `
    <section class="pt-article">
      @if (article(); as a) {
        <nav class="pt-news-crumb pt-crumb-full" aria-label="Đường dẫn">
          <a routerLink="/">Trang chủ</a> / <a routerLink="/tin-tuc">Tin tức và công bố</a> / <a routerLink="/tin-tuc" [queryParams]="{ 'chuyen-muc': a.categorySlug }">{{ a.categoryName }}</a>
        </nav>
        <nav class="pt-news-crumb pt-crumb-back" aria-label="Quay lại"><a routerLink="/tin-tuc">‹ Tin tức và công bố</a></nav>
        <article class="dc-art">
          <h1 class="dc-art-title">{{ a.title }}</h1>
          <p class="dc-art-meta">{{ a.categoryName }} · {{ a.publishDate | date: 'dd/MM/yyyy' }}</p>
          <div class="dc-article" [innerHTML]="body()"></div>
          @if (a.listFile.length) {
            <section class="dc-files" aria-labelledby="tep-dinh-kem">
              <h2 id="tep-dinh-kem">Tệp đính kèm ({{ a.listFile.length }})</h2>
              <ul>
                @for (f of a.listFile; track f.id) {
                  <li class="dc-file">
                    <span class="dc-file-kind" [class.img]="f.kind === 'Ảnh'" [class.doc]="f.kind === 'Word' || f.kind === 'Excel'" aria-hidden="true">{{ kind(f) }}</span>
                    <span class="dc-file-main">
                      <span class="dc-file-name">{{ f.name }}</span>
                      <span class="dc-file-sub">{{ sub(f) }}</span>
                    </span>
                    <span class="dc-file-act">
                      @if (f.pageCount > 0) {
                        <a class="dc-fbtn" [routerLink]="['/tin-tuc', a.slug, 'tep', f.id]" [attr.aria-label]="'Xem ' + f.name">Xem</a>
                      }
                      @if (f.canDownload) {
                        <a class="dc-fbtn main" [href]="download(f)" [attr.aria-label]="'Tải về ' + f.name">Tải về</a>
                      } @else {
                        <span class="dc-only">Chỉ xem</span>
                      }
                    </span>
                  </li>
                }
              </ul>
            </section>
          }
        </article>
      } @else if (state() === 'missing') {
        <div class="pt-news-empty">
          <h1>Không tìm thấy bài</h1>
          <p>Bài viết không còn trên trang hoặc đường dẫn chưa đúng.</p>
          <a class="pt-btn" routerLink="/tin-tuc">Về Tin tức và công bố</a>
        </div>
      } @else if (state() === 'error') {
        <div class="pt-news-empty">
          <p>Không tải được bài viết. Vui lòng thử lại sau ít phút.</p>
          <button type="button" class="pt-btn" (click)="load()">Tải lại</button>
        </div>
      } @else {
        <p class="pt-news-empty">Đang tải…</p>
      }
    </section>
  `,
})
export class PortalArticleComponent implements OnDestroy {
  private readonly api = inject(RetailApiService);
  private readonly previousTitle = document.title;
  private slug = '';
  public readonly article = signal<Article | null>(null);
  public readonly body = signal('');
  public readonly state = signal<'loading' | 'missing' | 'error'>('loading');
  public readonly kind = fileKindLabel;
  public readonly sub = fileSummary;

  constructor() {
    inject(ActivatedRoute)
      .paramMap.pipe(
        map((m) => m.get('slug') ?? ''),
        tap((s) => {
          this.slug = s;
          this.article.set(null);
          this.state.set('loading');
        }),
        switchMap((s) => this.api.article(s)),
        takeUntilDestroyed(),
      )
      .subscribe((r) => this.show(r));
  }

  public ngOnDestroy(): void {
    document.title = this.previousTitle;
  }

  public load(): void {
    this.state.set('loading');
    this.api.article(this.slug).subscribe((r) => this.show(r));
  }

  public download(f: ArticleFile): string {
    return this.api.articleFileUrl(f.id);
  }

  private show(r: ArticleResult): void {
    if (r.kind !== 'ok') {
      this.article.set(null);
      this.state.set(r.kind);
      document.title = r.kind === 'missing' ? 'Không tìm thấy bài – DELI-CARE' : this.previousTitle;
      return;
    }
    this.body.set(prepare(r.data.bodyHtml ?? ''));
    this.article.set(r.data);
    document.title = `${r.data.title} – DELI-CARE`;
    window.scrollTo(0, 0);
  }
}

/** Bảng rộng cuộn trong khung riêng, liên kết ra ngoài mở thẻ mới. Chuỗi trả về vẫn qua bộ lọc của Angular. */
function prepare(html: string): string {
  const doc = new DOMParser().parseFromString(html, 'text/html');
  doc.querySelectorAll('table').forEach((t) => {
    const box = doc.createElement('div');
    box.className = 'dc-scroll';
    box.tabIndex = 0;
    t.replaceWith(box);
    box.append(t);
  });
  doc.querySelectorAll('a[href^="http"]').forEach((a) => a.setAttribute('target', '_blank'));
  doc.querySelectorAll('img').forEach((i) => i.setAttribute('loading', 'lazy'));
  return doc.body.innerHTML;
}
