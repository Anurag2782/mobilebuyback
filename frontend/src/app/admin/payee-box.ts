import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { Payee } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { OpsApi } from './ops-api';

/** Where the customer wants the money, and a UPI QR / pay link with the amount filled in. Recording the payment stays a separate step. */
@Component({
  selector: 'app-payee-box',
  imports: [InrPipe],
  template: `
    <div class="payee">
      <strong>Pay the customer</strong>
      <label class="field"><span class="field__label">Pay by</span>
        <select class="input" [value]="method()" (change)="method.set($any($event.target).value)"><option value="Upi">UPI</option><option value="BankTransfer">Bank transfer</option></select></label>
      <label class="field"><span class="field__label">Account holder's name</span><input class="input" maxlength="100" [value]="name()" (input)="name.set($any($event.target).value)" /></label>
      @if (method() === 'Upi') {
        <label class="field"><span class="field__label">UPI ID</span><input class="input" maxlength="100" autocapitalize="off" placeholder="name@bank" [value]="upi()" (input)="upi.set($any($event.target).value)" /></label>
      } @else {
        <label class="field"><span class="field__label">Account number</span><input class="input" inputmode="numeric" maxlength="18" [value]="account()" (input)="account.set($any($event.target).value)" /></label>
        <label class="field"><span class="field__label">IFSC code</span><input class="input" maxlength="11" autocapitalize="characters" [value]="ifsc()" (input)="ifsc.set($any($event.target).value)" /></label>
      }
      <button type="button" class="btn btn--secondary" [disabled]="busy()" (click)="save()">Save payment details</button>
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
      @if (saved(); as p) {
        @if (p.upiLink) {
          <p>Scan to pay <strong>{{ p.remaining | inr }}</strong> to {{ p.name }} ({{ p.upiId }}).</p>
          @if (qr()) { <img class="payee__qr" [src]="qr()" alt="UPI payment QR code" /> }
          <a class="btn btn--primary" [href]="p.upiLink">Open UPI app</a>
          <p class="muted small">After paying, check the money has left, then record it below with the UPI reference number.</p>
        } @else if (p.method === 'BankTransfer') {
          <p>Transfer <strong>{{ p.remaining | inr }}</strong> to {{ p.name }}, account {{ p.accountNumber }}, IFSC {{ p.ifsc }}. Then record it below with the bank reference.</p>
        }
      }
    </div>
  `,
})
export class PayeeBox implements OnInit {
  readonly base = input.required<string>();
  readonly changed = output<void>();
  private readonly api = inject(OpsApi);
  protected readonly method = signal<'Upi' | 'BankTransfer'>('Upi');
  protected readonly name = signal('');
  protected readonly upi = signal('');
  protected readonly account = signal('');
  protected readonly ifsc = signal('');
  protected readonly saved = signal<Payee | null>(null);
  protected readonly qr = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  ngOnInit(): void {
    this.api.payee(this.base()).subscribe({ next: p => this.apply(p), error: e => this.error.set(friendlyError(e)) });
  }

  protected save(): void {
    this.busy.set(true); this.error.set('');
    this.api.savePayee(this.base(), { method: this.method(), name: this.name(), upiId: this.upi(), accountNumber: this.account(), ifsc: this.ifsc() }).subscribe({
      next: p => { this.busy.set(false); this.apply(p); this.changed.emit(); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }

  private apply(p: Payee | null): void {
    if (!p?.method) return;
    this.saved.set(p);
    this.method.set(p.method === 'BankTransfer' ? 'BankTransfer' : 'Upi');
    this.name.set(p.name ?? ''); this.upi.set(p.upiId ?? ''); this.account.set(p.accountNumber ?? ''); this.ifsc.set(p.ifsc ?? '');
    this.qr.set('');
    if (p.upiLink) void import('qrcode').then(q => q.toDataURL(p.upiLink!, { width: 240, margin: 1 })).then(url => this.qr.set(url));
  }
}
