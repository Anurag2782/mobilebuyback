import { Component, input } from '@angular/core';

/** Original illustration of a phone in a given condition. Decorative only. */
@Component({
  selector: 'app-phone-art',
  template: `<svg viewBox="0 0 120 160" aria-hidden="true">
    <circle cx="60" cy="82" r="56" fill="#f2c879" opacity=".25" />
    <rect x="30" y="12" width="60" height="136" rx="14" fill="#14302b" stroke="#6fcdb6" stroke-width="2" />
    <rect x="35" y="22" width="50" height="116" rx="7" fill="#27826f" />
    <path d="M35 100 L85 48 V70 L35 122Z" fill="#fff" opacity=".12" />
    <rect x="50" y="16" width="20" height="3" rx="1.5" fill="#6fcdb6" />
    @switch (kind()) {
      @case ('new') { <path d="M98 26l3 9 9 3-9 3-3 9-3-9-9-3 9-3z" fill="#f2c879" /> <path d="M44 74l11 11 22-24" fill="none" stroke="#fff" stroke-width="7" stroke-linecap="round" stroke-linejoin="round" /> }
      @case ('good') { <path d="M46 56l14 12M66 100l10 7" stroke="#fff" stroke-width="2" stroke-linecap="round" /> }
      @case ('fair') { <path d="M42 48l24 20M50 90l28 18M46 112l14 8" stroke="#fff" stroke-width="2.5" stroke-linecap="round" /> }
      @case ('broken') { <path d="M35 40l22 30-8 10 24 22-6 14 18 22M57 70l28-18M73 102l12-6" fill="none" stroke="#fff" stroke-width="2.5" /> }
      @default { <rect x="66" y="92" width="48" height="30" rx="8" fill="#f2c879" /> <text x="90" y="113" text-anchor="middle" font-size="20" font-weight="800" fill="#14302b">₹</text> }
    }
  </svg>`,
  styles: [`:host { display: block; } svg { width: 100%; height: 100%; }`],
})
export class PhoneArt {
  readonly kind = input('price');
}
