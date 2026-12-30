import { DatePipe } from '@angular/common';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { map, switchMap, tap } from 'rxjs';
import { ArticleList, RetailApiService } from '../retail-api.service';

const PAGE_SIZE = 10;

/** PORTAL-BV-1 (mockup 3): danh sách Tin tức và công bố – mới nhất trước, lọc theo chuyên mục, phân trang. Lỗi thì báo lỗi, không có bài mẫu. */
@Component({
  selector: 'app-portal-articles',
  standalone: true,
  imports: [DatePipe, RouterLink],
  template: `
    <section class="pt-news">
      <h1>Tin tức và công bố</h1>
      @if (data(); as d) {
        @if (d.listCategory.length) {
          <nav class="pt-news-cats" aria-label="Chuyên mục">
            <a routerLink="/tin-tuc" [class.on]="!category()" [attr.aria-current]="!category() ? 'true' : null">Tất cả</a>
            @for (c of d.listCategory; track c.slug) {
              <a routerLink="/tin-tuc" [queryParams]="{ 'chuyen-muc': c.slug }" [class.on]="category() === c.slug" [attr.aria-current]="category() === c.slug ? 'true' : null">{{ c.name }}</a>
            }
          </nav>
        }
        <div class="pt-news-list">
          @for (a of d.listArticle; track a.slug) {
            <article>
              <div class="pt-news-txt">
                <p class="pt-news-meta">{{ a.categoryName }} · {{ a.publishDate | date: 'dd/MM/yyyy' }}</p>
                <h2><a [routerLink]="['/tin-tuc', a.slug]">{{ a.title }}</a></h2>
                @if (a.summary || a.fileCount) {
                  <p class="pt-news-sum">{{ a.summary }} @if (a.fileCount) { {{ a.fileCount }} tệp đính kèm. }</p>
                }
              </div>
              @if (a.coverUrl) {
                <a class="pt-news-cover" [routerLink]="['/tin-tuc', a.slug]" tabindex="-1" aria-hidden="true"><img [src]="a.coverUrl" alt="" loading="lazy" /></a>
              }
            </article>
          } @empty {
            <p class="pt-news-empty">Chưa có bài viết nào.</p>
          }
        </div>
        @if (pages(d) > 1) {
          <nav class="pt-news-pages" aria-label="Trang">
            @if (page() > 1) {
              <a routerLink="/tin-tuc" [queryParams]="query(page() - 1)">‹ Mới hơn</a>
            }
            <span>Trang {{ page() }} / {{ pages(d) }}</span>
            @if (page() < pages(d)) {
              <a routerLink="/tin-tuc" [queryParams]="query(page() + 1)">Cũ hơn ›</a>
            }
          </nav>
        }
      } @else if (failed()) {
        <div class="pt-news-empty">
          <p>Không tải được danh sách bài viết. Vui lòng thử lại sau ít phút.</p>
          <button type="button" class="pt-btn" (click)="load()">Tải lại</button>
        </div>
      } @else {
        <p class="pt-news-empty">Đang tải…</p>
      }
    </section>
  `,
})
export class PortalArticlesComponent implements OnInit, OnDestroy {
  private readonly api = inject(RetailApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly previousTitle = document.title;
  public readonly category = signal('');
  public readonly page = signal(1);
  public readonly data = signal<ArticleList | null>(null);
  public readonly failed = signal(false);

  constructor() {
    this.route.queryParamMap
      .pipe(
        map((q) => ({ category: q.get('chuyen-muc') ?? '', page: Math.max(1, Math.floor(Number(q.get('trang')) || 1)) })),
        tap((q) => {
          this.category.set(q.category);
          this.page.set(q.page);
          this.failed.set(false);
        }),
        switchMap((q) => this.api.articles(q.category, q.page, PAGE_SIZE)),
        takeUntilDestroyed(),
      )
      .subscribe((r) => this.show(r));
  }

  public ngOnInit(): void {
    document.title = 'Tin tức và công bố – DELI-CARE';
  }

  public ngOnDestroy(): void {
    document.title = this.previousTitle;
  }

  public load(): void {
    this.failed.set(false);
    this.api.articles(this.category(), this.page(), PAGE_SIZE).subscribe((r) => this.show(r));
  }

  public pages(d: ArticleList): number {
    return Math.max(1, Math.ceil(d.totalRecords / PAGE_SIZE));
  }

  public query(page: number): Record<string, string | number | null> {
    return { 'chuyen-muc': this.category() || null, trang: page > 1 ? page : null };
  }

  private show(r: ArticleList | null): void {
    this.data.set(r);
    this.failed.set(!r);
    window.scrollTo(0, 0);
  }
}
