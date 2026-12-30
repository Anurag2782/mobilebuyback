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
        <a routerLink="/" class="logo" (click)="menu.set(false)"><img class="logo__image" src="/logo-mark.png" alt="" /><span class="logo__name">{{ site.shopName }}</span></a>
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
          <div><div class="logo"><img class="logo__image" src="/logo-mark.png" alt="" /><span>{{ site.shopName }}</span></div>
            <p>Sell your old phone online. Get an instant estimate, then the store inspects your phone and makes the final offer.</p></div>
          <div><h4>Sell</h4><ul><li><a routerLink="/sell">Check your phone's price</a></li><li><a routerLink="/track">Track your request</a></li><li><a routerLink="/" fragment="how">How it works</a></li><li><a routerLink="/" fragment="faq">FAQ</a></li></ul></div>
          <div><h4>Information</h4><ul><li><a routerLink="/terms">Terms and privacy</a></li><li><a routerLink="/admin/login">Staff login</a></li></ul></div>
        </div>
        <div class="cols">
          <div><h4>More from us</h4><ul>
            <li><a routerLink="/enquiry/partner">Become a Partner</a></li>
            <li><a routerLink="/enquiry/internship">For Internship</a></li>
            @for (m of soonItems; track m) { <li><button type="button" class="linkbtn" (click)="soon.set(m)">{{ m }}</button> @if (soon() === m) { <span class="soon" role="status">Coming Soon</span> }</li> }
          </ul></div>
          <div><h4>Contact</h4><ul><li><a [href]="'mailto:' + site.email">{{ site.email }}</a></li><li>{{ site.address }}</li></ul></div>
          <div><h4>Follow us</h4><div class="social">
            @for (s of site.social; track s.url) {
              <a [href]="s.url" target="_blank" rel="noopener noreferrer" [attr.aria-label]="s.label" [title]="s.label">
                @if (s.kind === 'instagram') { <svg viewBox="0 0 24 24" width="22" height="22" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><rect x="3" y="3" width="18" height="18" rx="5"/><circle cx="12" cy="12" r="4"/><circle cx="17.3" cy="6.7" r=".8" fill="currentColor"/></svg> }
                @else { <svg viewBox="0 0 24 24" width="22" height="22" fill="currentColor" aria-hidden="true"><path d="M14 9V7.500c0-.8.3-1.2 1.3-1.2H17V3.200A20 20 0 0 0 14.500 3C12 3 10.500 4.500 10.500 7v2H8v3.300h2.500V21H14v-8.700h2.700l.400-3.3z"/></svg> }
              </a>
            }
          </div></div>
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
  protected readonly soonItems = ['Rent Mobile', 'Repair at Doorstep', 'Laptops', 'Gaming Consoles'];
  protected readonly soon = signal('');
  private readonly router = inject(Router);
  /** The admin area has its own layout, so the customer header/footer are hidden there. */
  protected readonly isAdmin = toSignal(
    this.router.events.pipe(filter((e): e is NavigationEnd => e instanceof NavigationEnd), map(e => e.urlAfterRedirects.startsWith('/admin'))),
    { initialValue: this.router.url.startsWith('/admin') });
}
