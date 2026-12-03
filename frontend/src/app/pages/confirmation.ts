import { Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { SellFlow } from '../core/sell-flow';
import { InrPipe } from '../shared/inr.pipe';
import { Icon } from '../shared/icon';

@Component({
  selector: 'app-confirmation',
  imports: [InrPipe, Icon],
  template: `
    @if (s(); as s) {
      <div class="container page">
        <div class="success-hero" role="status"><div class="tick"><app-icon name="check" [size]="36" /></div><h1>Request received. Thank you!</h1><p class="muted">Keep your reference number safe. The shop will ask for it.</p></div>
        <h2>Your reference number</h2>
        <div class="reference card">
          <span class="reference__code">{{ s.reference }}</span>
          <button type="button" class="btn btn--secondary" (click)="copy(s.reference)">{{ copied() ? 'Copied' : 'Copy' }}</button>
        </div>
        <p class="muted">Please save this number. The shop will ask for it.</p>

        <dl class="summary">
          <dt>Phone</dt><dd>{{ s.device }}</dd>
          <dt>Indicative estimate</dt><dd class="strong">{{ s.estimatedValue | inr }}</dd>
        </dl>

        @if (s.pickup; as p) {
          <div class="banner banner--info">
            <strong>Home pickup requested</strong>
            <p>{{ p.date }}, {{ p.slotLabel }}<br />{{ p.addressLine }}, {{ p.pincode }}</p>
            <p class="small">This is a request. The shop will call you to confirm the pickup.</p>
          </div>
        }

        @if (s.warnings.length) {
          <div class="banner banner--warn"><ul>@for (w of s.warnings; track w) { <li>{{ w }}</li> }</ul></div>
        }

        <div class="banner banner--info">
          <strong>This is not a final price.</strong> {{ s.disclaimer }}
        </div>

        <h2>What happens next</h2>
        <p>{{ s.nextSteps }}</p>
        <address class="shop">
          <strong>{{ s.shopName }}</strong><br />{{ s.shopAddress }}<br />Phone: {{ s.shopPhone }}
        </address>

        <button type="button" class="btn btn--ghost" (click)="startOver()">Sell another phone</button>
      </div>
    }
  `,
})
export class Confirmation {
  private readonly flow = inject(SellFlow);
  private readonly router = inject(Router);
  protected readonly s = this.flow.submission;
  protected readonly copied = signal(false);

  protected copy(text: string): void {
    navigator.clipboard?.writeText(text).then(() => this.copied.set(true), () => undefined);
  }

  protected startOver(): void { this.flow.reset(); this.router.navigate(['/sell']); }
}
