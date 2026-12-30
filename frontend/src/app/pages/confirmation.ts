import { CustomerReportView } from '../shared/customer-report';
import { copyText } from '../core/copy';
import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { SellFlow } from '../core/sell-flow';
import { InrPipe } from '../shared/inr.pipe';
import { Icon } from '../shared/icon';

@Component({
  selector: 'app-confirmation',
  imports: [InrPipe, Icon, RouterLink, CustomerReportView],
  template: `
    @if (s(); as s) {
      <div class="container page">
        <div class="success-hero" role="status"><div class="tick"><app-icon name="check" [size]="36" /></div><h1>Request received. Thank you!</h1><p class="muted">Keep your reference number safe. The store will ask for it.</p></div>
        <h2>Your reference number</h2>
        <div class="reference card">
          <span class="reference__code">{{ s.reference }}</span>
          <button type="button" class="btn btn--secondary" (click)="copy(s.reference)">{{ copied() ? 'Copied' : 'Copy' }}</button>
        </div>
        @if (copyFailed()) { <p class="small" role="alert">Copying is blocked in this browser. Press and hold the number to copy it.</p> }
        <p class="muted">You need it, with your mobile number, to track your request. If you gave an email address, we have sent it there too.</p>

        <dl class="summary">
          <dt>Phone</dt><dd>{{ s.device }}</dd>
          <dt>Indicative estimate</dt><dd class="strong">{{ s.estimatedValue | inr }}</dd>
        </dl>

        <app-customer-report audience="customer" [reference]="s.reference" [mobile]="mobile()" />

        @if (s.pickup; as p) {
          <div class="banner banner--info">
            <strong>Home pickup requested</strong>
            <p>{{ p.date }}, {{ p.slotLabel }}<br />{{ p.addressLine }}, {{ p.pincode }}</p>
            <p class="small">This is a request. The store will call you to confirm the pickup.</p>
          </div>
        }

        @if (s.warnings.length) {
          <div class="banner banner--warn"><ul>@for (w of s.warnings; track w) { <li>{{ w }}</li> }</ul></div>
        }

        <div class="banner banner--info">
          <strong>This is not a final price.</strong> {{ s.disclaimer }}
        </div>

        <h2>What happens next</h2>
        <ol class="tl card">
          @for (st of nextSteps(); track st.title) {
            <li [class]="st.state"><span class="dot"><app-icon [name]="st.state === 'done' ? 'check' : 'clock'" [size]="16" /></span><div><h4>{{ st.title }}</h4><p>{{ st.text }}</p></div></li>
          }
        </ol>
        <p class="muted small">{{ s.nextSteps }}</p>
        <a class="btn btn--primary btn--lg" routerLink="/track" [queryParams]="{ reference: s.reference, mobile: mobile() }">Track my request</a>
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
  protected readonly copyFailed = signal(false);
  protected readonly mobile = this.flow.contactMobile;

  /** The journey ahead, so the customer always knows what to expect. */
  protected nextSteps(): { title: string; text: string; state: string }[] {
    const pickup = this.s()?.pickup;
    return [
      { title: 'Request received', text: 'Your estimate and details are with the store.', state: 'done' },
      pickup
        ? { title: 'The store calls to confirm your pickup', text: `We will call you to confirm ${pickup.date}, ${pickup.slotLabel}. You can follow the progress with "Track my request".`, state: 'current' }
        : { title: 'Visit the store', text: 'Bring your phone, its charger and a valid ID. The store will inspect it.', state: 'current' },
      { title: 'Inspection and final offer', text: 'The store checks the phone and makes the final offer. You can accept or refuse it.', state: 'upcoming' },
      { title: 'Payment', text: 'If you accept, the store pays you and completes the purchase.', state: 'upcoming' },
    ];
  }

  protected copy(text: string): void {
    void copyText(text).then(ok => { this.copied.set(ok); this.copyFailed.set(!ok); });
  }

  protected startOver(): void { this.flow.reset(); this.router.navigate(['/sell']); }
}
