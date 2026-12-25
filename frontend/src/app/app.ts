import { Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { SITE } from './core/site-config';
import { Icon } from './shared/icon';

import { ThemeToggle } from './shared/theme-toggle';

@Component({
  imports: [ThemeToggle, RouterOutlet, RouterLink, Icon],
  selector: 'app-root',
  template: `
    <a class="skip" href="#main">Skip to content</a>
    @if (!isAdmin()) {
    <header class="site-header">
      <div class="container bar">
        <a routerLink="/" class="logo" (click)="menu.set(false)"><img class="logo__image" src="/logo.png" alt="" /><span class="logo__name">{{ site.shopName }}</span></a>
        <nav class="nav" aria-label="Main">
          <a routerLink="/" fragment="how">How it works</a>
          <a routerLink="/track">Track request</a>
          <a routerLink="/" fragment="faq">FAQ</a>
          <a routerLink="/terms">Terms</a>
          <a routerLink="/sell" class="btn btn--primary btn--sm">Sell a phone</a>
        </nav>
        <app-theme-toggle />
        <button class="burger" type="button" (click)="menu.set(!menu())" [attr.aria-expanded]="menu()" aria-label="Menu"><app-icon [name]="menu() ? 'close' : 'menu'" [size]="24" /></button>
      </div>
      @if (menu()) {
        <div class="drawer" (click)="menu.set(false)">
          <a routerLink="/" fragment="how">How it works</a><a routerLink="/track">Track request</a><a routerLink="/" fragment="faq">FAQ</a><a routerLink="/terms">Terms and privacy</a>
          <a routerLink="/sell" class="btn btn--primary btn--block">Sell a phone</a>
        </div>
      }
    </header>
    }
    <main id="main"><router-outlet /></main>
    @if (!isAdmin()) {
    <footer class="site-footer">
      <div class="container">
        <div class="cols">
          <div><div class="logo"><img class="logo__image logo__image--wordmark" src="/logo3.webp" [alt]="site.shopName + ' - Buy, sell, trade, recycle'" /></div>
            <p>Sell your old phone online. Get an instant estimate, then the shop inspects your phone and makes the final offer.</p></div>
          <div><h4>Sell</h4><ul><li><a routerLink="/sell">Check your phone's price</a></li><li><a routerLink="/track">Track your request</a></li><li><a routerLink="/" fragment="how">How it works</a></li><li><a routerLink="/" fragment="faq">FAQ</a></li></ul></div>
          <div><h4>Information</h4><ul><li><a routerLink="/terms">Terms and privacy</a></li><li><a routerLink="/admin/login">Staff login</a></li></ul></div>
        </div>
        <div class="legal"><p>Prices shown are indicative estimates. The final offer is made after physical inspection.</p></div>
      </div>
    </footer>
    }
  `,
})
export class App {
  protected readonly site = SITE;
  protected readonly menu = signal(false);
  private readonly router = inject(Router);
  /** The admin area has its own layout, so the customer header/footer are hidden there. */
  protected readonly isAdmin = toSignal(
    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd), map(e => e.urlAfterRedirects.startsWith('/admin'))),
    { initialValue: this.router.url.startsWith('/admin') });
}
