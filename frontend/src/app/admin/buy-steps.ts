import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { SaleChecks } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { OpsApi } from './ops-api';
import { OtpBox } from './otp-box';
import { PayeeBox } from './payee-box';

/** After the price is accepted: what is still needed (ID proof), where to pay, and the customer's confirmation code. */
@Component({
  selector: 'app-buy-steps',
  imports: [OtpBox, PayeeBox],
  template: `
    @if (checks(); as c) {
      @if (!c.idComplete) {
        <div class="banner banner--warn" role="status">Take the seller's ID proof before paying. {{ c.missingId.join(' ') }}
          <button type="button" class="btn btn--secondary btn--sm" (click)="load()">I have added it</button></div>
      }
      <app-payee-box [base]="base()" (changed)="load()" />
      @if (c.otpRequired && c.idComplete) { <app-otp-box [base]="base()" purpose="Payment" [verified]="c.paymentVerified" (done)="load()" /> }
    }
    @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
  `,
})
export class BuySteps implements OnInit {
  readonly base = input.required<string>();
  readonly changed = output<void>();
  private readonly api = inject(OpsApi);
  protected readonly checks = signal<SaleChecks | null>(null);
  protected readonly error = signal('');
  ngOnInit(): void { this.load(); }
  load(): void {
    this.api.checks(this.base()).subscribe({ next: c => this.checks.set(c), error: e => this.error.set(friendlyError(e)) });
  }
}
