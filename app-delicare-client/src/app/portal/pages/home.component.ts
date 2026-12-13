import { AsyncPipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PortalDataService } from '../portal-data.service';
import { PortalProductCardComponent } from '../product-card.component';
import { featuredDay } from '../menu-day';
import { PortalData, PortalMenuDay } from '../portal.model';

@Component({
  selector: 'app-portal-home',
  standalone: true,
  imports: [AsyncPipe, RouterLink, PortalProductCardComponent],
  template: `
    @if (data$ | async; as d) {
      <section class="pt-hero">
        <div class="pt-wrap pt-hero-in">
          <div class="pt-hero-text">
            <span class="pt-eyebrow">{{ d.hero.eyebrow }}</span>
            <h1>{{ d.hero.title }}</h1>
            <p>{{ d.hero.subtitle }}</p>
            <div class="pt-hero-cta">
              <a class="pt-btn pt-btn-lg" routerLink="/san-pham"><i class="material-icons">restaurant</i>Đặt món ngay</a>
              <a class="pt-btn pt-btn-lg pt-btn-ghost" routerLink="/thuc-don"><i class="material-icons">calendar_month</i>Xem thực đơn tuần</a>
            </div>
          </div>
          @if (today(d); as t) {
            <div class="pt-card pt-today">
              <div class="pt-today-head">
                <i class="material-icons">today</i>
                <div>
                  <small>{{ t.isToday ? "Thực đơn hôm nay" : "Thực đơn sắp tới" }}</small>
                  <strong>{{ t.day.day }}</strong>
                </div>
              </div>
              @for (m of d.weeklyMenu.meals; track m) {
                @if (t.day.meals[m]; as dishes) {
                  <div class="pt-today-meal">
                    <span class="pt-meal-chip">{{ m }}</span>
                    <span>{{ dishes.join(' · ') }}</span>
                  </div>
                }
              }
              <a class="pt-link" routerLink="/thuc-don">Cả tuần <i class="material-icons">arrow_forward</i></a>
            </div>
          }
        </div>
      </section>

      <section class="pt-section">
        <div class="pt-wrap pt-grid-4">
          @for (h of d.highlights; track h.title) {
            <div class="pt-feature">
              <span class="pt-feature-icon"><i class="material-icons">{{ h.icon }}</i></span>
              <h3>{{ h.title }}</h3>
              <p>{{ h.text }}</p>
            </div>
          }
        </div>
      </section>

      <section class="pt-section pt-section-alt">
        <div class="pt-wrap">
          <div class="pt-section-head">
            <div>
              <h2>{{ d.texts.homeProductsTitle }}</h2>
              @if (d.texts.homeProductsText) { <p>{{ d.texts.homeProductsText }}</p> }
            </div>
            <a class="pt-link" routerLink="/san-pham">Tất cả sản phẩm <i class="material-icons">arrow_forward</i></a>
          </div>
          <div class="pt-grid-products">
            @for (p of featured(d); track p.id) {
              <app-portal-product-card [product]="p" />
            }
          </div>
        </div>
      </section>

      <section class="pt-section">
        <div class="pt-wrap">
          <div class="pt-section-head pt-center">
            <div>
              <h2>{{ d.texts.homeStepsTitle }}</h2>
              <p>{{ d.texts.homeStepsText }}</p>
            </div>
          </div>
          <ol class="pt-steps">
            @for (s of d.steps; track s.title; let i = $index) {
              <li>
                <span class="pt-step-no">{{ i + 1 }}</span>
                <h3>{{ s.title }}</h3>
                <p>{{ s.text }}</p>
              </li>
            }
          </ol>
        </div>
      </section>

      <section class="pt-section pt-section-alt">
        <div class="pt-wrap">
          <div class="pt-section-head">
            <div>
              <h2>{{ d.texts.homePoliciesTitle }}</h2>
              @if (d.texts.homePoliciesText) { <p>{{ d.texts.homePoliciesText }}</p> }
            </div>
          </div>
          <div class="pt-grid-3">
            @for (p of d.policies; track p.slug) {
              <a class="pt-card pt-policy-tile" [routerLink]="['/chinh-sach', p.slug]">
                <i class="material-icons">{{ p.icon }}</i>
                <div>
                  <h3>{{ p.title }}</h3>
                  <p>{{ p.sections.length ? p.sections[0].items[0] : "" }}</p>
                </div>
              </a>
            }
          </div>
        </div>
      </section>

      <section class="pt-cta-band">
        <div class="pt-wrap pt-cta-in">
          <div>
            <h2>{{ d.texts.ctaTitle }}</h2>
            @if (d.texts.ctaText) { <p>{{ d.texts.ctaText }}</p> }
          </div>
          <div class="pt-hero-cta">
            <a class="pt-btn pt-btn-lg pt-btn-light" [href]="'tel:' + d.company.phoneHref"><i class="material-icons">call</i>{{ d.company.phone }}</a>
            <a class="pt-btn pt-btn-lg pt-btn-outline-light" routerLink="/lien-he">Thông tin liên hệ</a>
          </div>
        </div>
      </section>
    }
  `,
})
export class PortalHomeComponent {
  public readonly data$ = inject(PortalDataService).data$;

  public featured(d: PortalData) {
    const tagged = d.products.filter((p) => p.tags.length);
    return (tagged.length >= 4 ? tagged : d.products).slice(0, 8);
  }

  /** Thực đơn hôm nay; không có (Chủ nhật / ngoài tuần) → ngày gần nhất sắp tới. */
  public today(d: PortalData): { day: PortalMenuDay; isToday: boolean } | undefined {
    return featuredDay(d.weeklyMenu.days);
  }
}
