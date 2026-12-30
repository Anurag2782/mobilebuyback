import { Component, HostListener, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Meta } from '@angular/platform-browser';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { SITE } from '../core/site-config';
import { AdminAuth } from './admin-auth';

/**
 * Admin / agent frame.
 * Large screens: a fixed LEFT SIDEBAR with the menu, the signed-in name and Log out; the page on the right.
 * Phones: a top bar with a Menu button; the sidebar slides in from the left over a dark backdrop (tap outside or Escape closes it,
 * and it closes by itself after choosing a page). A pickup agent has only two links, so on a phone they sit in the top bar.
 */
import { ThemeToggle } from '../shared/theme-toggle';

@Component({
  selector: 'app-admin-shell',
  imports: [ThemeToggle, RouterOutlet, RouterLink, RouterLinkActive],
  styles: [`
    :host { display: block; }
    .shell { display: grid; grid-template-columns: 260px minmax(0, 1fr); min-height: 100vh; }

    /* ---- sidebar (desktop) / drawer (phone) ---- */
    .sidebar { background: #12233f; color: #fff; display: flex; flex-direction: column; position: sticky; top: 0; height: 100vh; overflow-y: auto; padding: 1.25rem .85rem; }
    .brand { display: flex; align-items: center; gap: .65rem; font-weight: 800; font-size: 1.2rem; padding: .25rem .65rem 1rem; border-bottom: 1px solid rgba(255, 255, 255, .15); margin-bottom: .75rem; }
    .brand__logo { width: 40px; height: 40px; object-fit: contain; flex: none; }
    .brand small { display: block; font-weight: 400; font-size: .8rem; color: #9fb3d1; margin-top: .15rem; }
    .side-nav { display: flex; flex-direction: column; gap: .2rem; flex: 1; }
    .side-nav a { color: #cfe0f7; text-decoration: none; padding: .7rem .85rem; border-radius: 10px; min-height: 44px; display: flex; align-items: center; border-left: 4px solid transparent; }
    .side-nav a:hover { background: rgba(255, 255, 255, .1); color: #fff; }
    .side-nav a.active { background: rgba(255, 255, 255, .16); color: #fff; font-weight: 600; border-left-color: #6ea8ff; }
    .side-foot { border-top: 1px solid rgba(255, 255, 255, .15); padding-top: .85rem; display: grid; gap: .6rem; }
    .who { color: #9fb3d1; font-size: .85rem; padding: 0 .65rem; overflow-wrap: anywhere; }
    .btn--secondary { background: transparent; color: #fff; border-color: #9fb3d1; }

    /* ---- content ---- */
    .content { min-width: 0; }
    .container--wide { max-width: 1100px; }
    .topbar, .backdrop { display: none; }

    /* ---- phones and small tablets ---- */
    @media (max-width: 959px) {
      .shell { display: block; }
      .topbar { display: flex; align-items: center; gap: .75rem; position: sticky; top: 0; z-index: 20; background: #12233f; color: #fff; min-height: 56px; padding: .35rem 1rem; padding-top: calc(.35rem + env(safe-area-inset-top)); }
      .topbar strong { display: flex; align-items: center; gap: .45rem; font-size: 1.05rem; margin-right: auto; }
      .topbar__logo { width: 28px; height: 28px; object-fit: contain; flex: none; }
      .top-links { display: flex; gap: .25rem; margin-right: auto; }
      .top-links a { color: #cfe0f7; text-decoration: none; padding: .45rem .7rem; border-radius: 8px; min-height: 44px; display: inline-flex; align-items: center; }
      .top-links a.active { background: rgba(255, 255, 255, .16); color: #fff; }
      .menu-btn { min-width: 5.5rem; justify-content: center; }
      .sidebar { position: fixed; z-index: 40; top: 0; left: 0; bottom: 0; width: min(84vw, 320px); height: auto; transform: translateX(-102%); transition: transform .22s ease; box-shadow: 4px 0 24px rgba(0, 0, 0, .35); padding-top: calc(1.25rem + env(safe-area-inset-top)); }
      .sidebar.open { transform: translateX(0); }
      .side-nav a { min-height: 50px; font-size: 1.05rem; }
      .backdrop { position: fixed; inset: 0; z-index: 30; background: rgba(8, 16, 32, .55); }
      .backdrop.show { display: block; }
      .agent .sidebar { display: none; }              /* agents: the two links are in the top bar */
    }
    @media (prefers-reduced-motion: reduce) { .sidebar { transition: none; } }
  `],
  template: `
    <div class="shell" [class.agent]="isAgent()">
      <header class="topbar">
        <app-theme-toggle />
        <strong><img class="topbar__logo" src="/logo.png" alt="" />{{ isAgent() ? 'Pickup agent' : 'Admin' }}</strong>
        @if (isAgent()) {
          <nav class="top-links" aria-label="Pickup agent">
            <a routerLink="/admin/my-pickups" routerLinkActive="active">My pickups</a>
            <a routerLink="/admin/account" routerLinkActive="active">Account</a>
          </nav>
          <button type="button" class="btn btn--secondary btn--sm" (click)="logout()">Log out</button>
        } @else {
          <button type="button" class="btn btn--secondary btn--sm menu-btn" aria-controls="admin-menu" [attr.aria-expanded]="open()" (click)="open.set(!open())">{{ open() ? 'Close' : 'Menu' }}</button>
        }
      </header>
      <div class="backdrop" [class.show]="open()" (click)="open.set(false)" aria-hidden="true"></div>

      <aside id="admin-menu" class="sidebar" [class.open]="open()">
        <div class="brand"><img class="brand__logo" src="/logo.png" alt="" /><span>{{ isAgent() ? 'Pickup agent' : 'Admin' }}<small>{{ site.shopName }}</small></span></div>
        <nav class="side-nav" [attr.aria-label]="isAgent() ? 'Pickup agent' : 'Admin'">
          @if (isAgent()) {
            <a routerLink="/admin/my-pickups" routerLinkActive="active">My pickups</a>
          } @else {
            <a routerLink="/admin" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Dashboard</a>
            <a routerLink="/admin/requests" routerLinkActive="active">Requests</a>
            <a routerLink="/admin/catalogue" routerLinkActive="active">Phones and prices</a>
            <a routerLink="/admin/logistics" routerLinkActive="active">Pickups and pincodes</a>
            <a routerLink="/admin/pricing" routerLinkActive="active">Pricing rules</a>
          }
          <a routerLink="/admin/account" routerLinkActive="active">Account</a>
        </nav>
        <div class="side-foot">
          <app-theme-toggle />
          @if (name()) { <span class="who">Signed in as {{ name() }}</span> }
          <button type="button" class="btn btn--secondary btn--sm" (click)="logout()">Log out</button>
        </div>
      </aside>

      <main class="content"><div class="container container--wide page"><router-outlet /></div></main>
    </div>
  `,
})
export class AdminShell implements OnInit {
  private readonly auth = inject(AdminAuth);
  private readonly router = inject(Router);
  private readonly meta = inject(Meta);
  protected readonly site = SITE;
  protected readonly open = signal(false);

  constructor() {
    // the drawer closes by itself as soon as a page has been chosen
    this.router.events.pipe(filter(e => e instanceof NavigationEnd), takeUntilDestroyed()).subscribe(() => this.open.set(false));
  }

  protected isAgent(): boolean { return this.auth.role() === 'PickupAgent'; }
  protected name(): string { return this.auth.session()?.displayName ?? ''; }

  @HostListener('document:keydown.escape') protected closeMenu(): void { this.open.set(false); }

  ngOnInit(): void { this.meta.updateTag({ name: 'robots', content: 'noindex, nofollow' }); }

  protected logout(): void { this.auth.logout(); this.router.navigate(['/admin/login']); }
}
