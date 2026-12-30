import { Component, inject, input, output, signal } from '@angular/core';
import { friendlyError } from '../core/api.service';
import { OpsApi } from './ops-api';

/** Send a code to the customer, then type in what they read out. */
@Component({
  selector: 'app-otp-box',
  template: `
    <div class="otp">
      <strong>{{ purpose() === 'Arrival' ? 'Confirm your arrival' : 'Customer confirms the payment' }}</strong>
      @if (verified()) { <p class="ok">Verified with the customer's code.</p> }
      @else {
        <p class="muted small">{{ sent() || 'A 6-digit code goes to the customer. Ask them to read it to you.' }}</p>
        <div class="otp__row">
          <button type="button" class="btn btn--secondary" [disabled]="busy()" (click)="send()">{{ sent() ? 'Send again' : 'Send code' }}</button>
          <input class="input" inputmode="numeric" maxlength="6" autocomplete="off" aria-label="6-digit code" placeholder="6-digit code" [value]="code()" (input)="code.set($any($event.target).value.trim())" />
          <button type="button" class="btn btn--primary" [disabled]="busy() || code().length !== 6" (click)="verify()">Verify</button>
        </div>
      }
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
    </div>
  `,
})
export class OtpBox {
  readonly base = input.required<string>();
  readonly purpose = input.required<'Arrival' | 'Payment'>();
  readonly verified = input(false);
  readonly done = output<void>();
  private readonly api = inject(OpsApi);
  protected readonly busy = signal(false);
  protected readonly sent = signal('');
  protected readonly code = signal('');
  protected readonly error = signal('');

  protected send(): void {
    this.busy.set(true); this.error.set('');
    this.api.sendCode(this.base(), this.purpose()).subscribe({
      next: r => { this.busy.set(false); this.sent.set(`Code sent by ${r.channel} to ${r.sentTo}.`); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }

  protected verify(): void {
    this.busy.set(true); this.error.set('');
    this.api.verifyCode(this.base(), this.purpose(), this.code()).subscribe({
      next: () => { this.busy.set(false); this.code.set(''); this.done.emit(); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }
}
