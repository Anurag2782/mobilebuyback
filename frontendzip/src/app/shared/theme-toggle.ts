import { Component, signal } from '@angular/core';

@Component({
  selector: 'app-theme-toggle',
  template: `<button type="button" (click)="flip()" [attr.aria-pressed]="dark()">{{ dark() ? '☀ Light' : '☾ Dark' }}</button>`,
  styles: [`button { min-height: 44px; padding: 0 .8rem; border-radius: 999px; border: 1.5px solid currentColor; background: transparent; color: inherit; font: inherit; font-size: .85rem; font-weight: 650; cursor: pointer; white-space: nowrap; }`],
})
export class ThemeToggle {
  protected readonly dark = signal(document.documentElement.dataset['theme'] === 'dark');

  protected flip(): void {
    const theme = document.documentElement.dataset['theme'] === 'dark' ? 'light' : 'dark';
    document.documentElement.dataset['theme'] = theme;
    this.dark.set(theme === 'dark');
    try { localStorage.setItem('theme', theme); } catch { /* private mode: keep for this visit only */ }
  }
}
