import { Component, ElementRef, HostListener, OnDestroy, ViewEncapsulation, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ThemeService } from '../../delicare/theme.service';
import { ArticleFile, RetailApiService } from '../retail-api.service';

/** PORTAL-BV-1 (mockup 8): xem tệp đính kèm theo trang ảnh. Tệp chỉ xem: chữ mờ nằm sẵn trong ảnh do máy chủ vẽ, không có đường tải về. */
@Component({
  selector: 'app-portal-article-file',
  standalone: true,
  imports: [RouterLink],
  encapsulation: ViewEncapsulation.None,
  styleUrls: ['../article.css'],
  template: `
    <div class="dc-view">
      <header class="dc-view-head">
        <a class="dc-view-back" [routerLink]="['/tin-tuc', slug]">‹ Quay lại bài</a>
        @if (file(); as f) {
          <div class="dc-view-name">
            <h1>{{ f.name }}</h1>
            <p>{{ f.canDownload ? 'Tài liệu xem và tải về được' : 'Tài liệu chỉ cho xem, không tải về' }}</p>
          </div>
          <div class="dc-view-ctl">
            <button type="button" aria-label="Trang trước" [disabled]="page() <= 1" (click)="step(-1)">‹</button>
            <span aria-live="polite">Trang {{ page() }} / {{ f.pageCount }}</span>
            <button type="button" aria-label="Trang sau" [disabled]="page() >= f.pageCount" (click)="step(1)">›</button>
            <button type="button" aria-label="Thu nhỏ" [disabled]="zoom() <= 0.5" (click)="scale(-1)">−</button>
            <span>{{ percent() }}%</span>
            <button type="button" aria-label="Phóng to" [disabled]="zoom() >= 3" (click)="scale(1)">+</button>
            @if (f.canDownload) {
              <a [href]="api.articleFileUrl(f.id)">Tải về</a>
            }
          </div>
        }
      </header>
      <main class="dc-view-page" #box tabindex="0">
        @if (file(); as f) {
          @if (broken()) {
            <div class="dc-view-msg">
              <p>Không mở được trang này. Vui lòng thử lại.</p>
              <button type="button" class="dc-fbtn" (click)="retry()">Tải lại</button>
            </div>
          } @else {
            <img [src]="src()" [alt]="f.name + ', trang ' + page()" [style.width.px]="width()" [style.min-height.px]="loading() ? width() * 1.2 : null" draggable="false" (load)="loading.set(false)" (error)="broken.set(true)" (contextmenu)="f.canDownload || $event.preventDefault()" />
          }
        } @else if (message()) {
          <div class="dc-view-msg">
            <p>{{ message() }}</p>
            <a class="dc-fbtn" routerLink="/tin-tuc">Về Tin tức và công bố</a>
          </div>
        } @else {
          <div class="dc-view-msg">Đang tải…</div>
        }
      </main>
    </div>
  `,
})
export class PortalArticleFileComponent implements OnDestroy {
  public readonly api = inject(RetailApiService);
  private readonly router = inject(Router);
  private readonly box = viewChild<ElementRef<HTMLElement>>('box');
  private readonly previousTitle = document.title;
  public readonly slug = inject(ActivatedRoute).snapshot.paramMap.get('slug') ?? '';
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('id') ?? '';
  public readonly file = signal<ArticleFile | null>(null);
  public readonly message = signal('');
  public readonly page = signal(1);
  public readonly zoom = signal(1);
  public readonly loading = signal(true);
  public readonly broken = signal(false);
  private readonly tries = signal(0);
  private readonly room = signal(window.innerWidth);
  public readonly percent = computed(() => Math.round(this.zoom() * 100));
  public readonly width = computed(() => Math.round(Math.min(700, this.room() - (this.room() <= 640 ? 16 : 32)) * this.zoom()));
  public readonly src = computed(() => this.api.articlePageUrl(this.id, this.page()) + (this.tries() ? `&lan=${this.tries()}` : ''));

  constructor() {
    inject(ThemeService).use('w3crm');
    this.api.article(this.slug).subscribe((r) => {
      const f = r.kind === 'ok' ? r.data.listFile.find((x) => x.id === this.id && x.pageCount > 0) : null;
      if (f) {
        this.file.set(f);
        document.title = `${f.name} – DELI-CARE`;
      } else {
        this.message.set(r.kind === 'error' ? 'Không tải được tài liệu. Vui lòng thử lại sau ít phút.' : 'Tài liệu không còn trên trang.');
      }
    });
  }

  public ngOnDestroy(): void {
    document.title = this.previousTitle;
  }

  @HostListener('window:resize')
  public resize(): void {
    this.room.set(window.innerWidth);
  }

  @HostListener('document:keydown', ['$event'])
  public key(e: KeyboardEvent): void {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const run: Record<string, () => void> = {
      ArrowRight: () => this.step(1), PageDown: () => this.step(1), ArrowLeft: () => this.step(-1), PageUp: () => this.step(-1),
      '+': () => this.scale(1), '=': () => this.scale(1), '-': () => this.scale(-1), Escape: () => void this.router.navigate(['/tin-tuc', this.slug]),
    };
    if (run[e.key]) {
      e.preventDefault();
      run[e.key]();
    }
  }

  public step(d: number): void {
    const f = this.file();
    if (!f) return;
    const n = Math.min(f.pageCount, Math.max(1, this.page() + d));
    if (n === this.page()) return;
    this.loading.set(true);
    this.broken.set(false);
    this.page.set(n);
    this.box()?.nativeElement.scrollTo(0, 0);
    window.scrollTo(0, 0);
  }

  public scale(d: number): void {
    this.zoom.update((z) => Math.min(3, Math.max(0.5, z + d * 0.25)));
  }

  public retry(): void {
    this.loading.set(true);
    this.broken.set(false);
    this.tries.update((n) => n + 1);
  }
}
