import { Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

export interface NavLink { path: string; label: string; }

/** A heading with a small tab bar; the chosen tab's page appears below. Settings arrive as route data. */
@Component({
  selector: 'app-admin-section',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <h1>{{ heading() }}</h1>
    <nav class="tabs" [attr.aria-label]="heading()">
      @for (l of links(); track l.path) { <a [routerLink]="l.path" routerLinkActive="active">{{ l.label }}</a> }
    </nav>
    <router-outlet />
  `,
})
export class AdminSection {
  readonly heading = input.required<string>();
  readonly links = input.required<NavLink[]>();
}
