import { Component, OnInit, inject, signal } from '@angular/core';
import { Meta } from '@angular/platform-browser';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Icon } from '../shared/icon';
import { AdminAuth } from './admin-auth';

interface NavItem { path: string; label: string; icon: string; exact?: boolean; }

@Component({
  selector: 'app-admin-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon],
  template: `
    <div class="admin">
      <aside class="admin__side">
        <div class="brand"><app-icon name="phone" [size]="22" /> Shop admin</div>
        @for (n of items; track n.path) {
          <a [routerLink]="n.path" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: !!n.exact }"><app-icon [name]="n.icon" [size]="19" />{{ n.label }}</a>
        }
        <div class="spacer"></div>
        <div class="who">{{ auth.session()?.email }}</div>
        <button type="button" class="out" (click)="logout()"><app-icon name="logout" [size]="18" /> Log out</button>
      </aside>
      <div>
        <div class="admin__top"><span class="brand"><app-icon name="phone" [size]="20" /> Shop admin</span>
          <button type="button" (click)="open.set(!open())" aria-label="Menu"><app-icon [name]="open() ? 'close' : 'menu'" [size]="24" /></button></div>
        @if (open()) {
          <nav class="admin__drawer" aria-label="Admin" (click)="open.set(false)">
            @for (n of items; track n.path) { <a [routerLink]="n.path" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: !!n.exact }"><app-icon [name]="n.icon" [size]="19" />{{ n.label }}</a> }
            <a href="#" (click)="$event.preventDefault(); logout()"><app-icon name="logout" [size]="19" />Log out</a>
          </nav>
        }
        <main class="admin__main"><router-outlet /></main>
      </div>
    </div>
  `,
})
export class AdminShell implements OnInit {
  protected readonly auth = inject(AdminAuth);
  private readonly router = inject(Router);
  private readonly meta = inject(Meta);
  protected readonly open = signal(false);
  protected readonly items: NavItem[] = [
    { path: '/admin', label: 'Dashboard', icon: 'dashboard', exact: true },
    { path: '/admin/requests', label: 'Requests', icon: 'inbox' },
    { path: '/admin/logistics', label: 'Pickups & pincodes', icon: 'truck' },
    { path: '/admin/catalogue', label: 'Phones & prices', icon: 'tag' },
    { path: '/admin/pricing', label: 'Pricing rules', icon: 'sliders' },
    { path: '/admin/account', label: 'Account', icon: 'user' },
  ];

  ngOnInit(): void { this.meta.updateTag({ name: 'robots', content: 'noindex, nofollow' }); }

  protected logout(): void { this.auth.logout(); this.router.navigate(['/admin/login']); }
}
