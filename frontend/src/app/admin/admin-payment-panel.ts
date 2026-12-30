import { BuySteps } from './buy-steps';
import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { AdminApi } from './admin-api';
import { PaymentMethod, RequestDetail } from './admin.models';

const METHODS: { value: PaymentMethod; label: string }[] = [
  { value: 'Cash', label: 'Cash' }, { value: 'Upi', label: 'UPI' }, { value: 'BankTransfer', label: 'Bank transfer' }, { value: 'Other', label: 'Other' },
];

/** Manual record of money the store has already paid. No payment gateway is involved. */
@Component({
  selector: 'app-payment-panel',
  imports: [ReactiveFormsModule, InrPipe, DatePipe, BuySteps],
  template: `
    <section class="card">
      <h2>Payments</h2>
      @if (detail().finalOfferAmount !== null) {
        <dl class="kv">
          <dt>Final offer</dt><dd>{{ detail().finalOfferAmount | inr }}</dd>
          <dt>Paid so far</dt><dd>{{ detail().totalPaid | inr }}</dd>
          <dt>Remaining</dt><dd><strong>{{ remaining() | inr }}</strong></dd>
        </dl>
      }
      @if (detail().payments.length === 0) { <p class="muted">No payment recorded yet.</p> }
      @for (p of detail().payments; track p.id) {
        <p class="payment">{{ p.amount | inr }} · {{ methodLabel(p.method) }}@if (p.paymentReference) { · ref {{ p.paymentReference }} } · {{ p.paidAt | date: 'medium' }}@if (p.notes) { <br /><span class="muted">{{ p.notes }}</span> }</p>
      }

      @if (detail().status === 'Accepted' && remaining() > 0) {
        <app-buy-steps [base]="'/api/admin/buyback-requests/' + detail().id" />
        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <h3>Record a payment</h3>
          <label class="field"><span class="field__label">Amount (₹)</span>
            <input class="input" type="number" inputmode="decimal" step="0.01" min="0" formControlName="amount" />
            @if (show('amount')) { <span class="field__error" role="alert">Enter an amount above zero, not more than the remaining {{ remaining() | inr }}.</span> }</label>
          <label class="field"><span class="field__label">Method</span>
            <select class="input" formControlName="method">@for (m of methods; track m.value) { <option [value]="m.value">{{ m.label }}</option> }</select></label>
          <label class="field"><span class="field__label">Reference number @if (needsReference()) { <strong>(required)</strong> } @else { <span class="muted">(optional)</span> }</span>
            <input class="input" formControlName="reference" maxlength="100" placeholder="UPI ref / bank UTR / receipt no." />
            @if (submitted() && needsReference() && !form.controls.reference.value.trim()) { <span class="field__error" role="alert">Enter the UPI or bank reference number.</span> }</label>
          <label class="field"><span class="field__label">Notes <span class="muted">(optional)</span></span>
            <input class="input" formControlName="notes" maxlength="1000" /></label>
          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
          <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Record payment' }}</button>
        </form>
      } @else if (detail().status !== 'Accepted' && detail().payments.length === 0) {
        <p class="muted small">Payments can be recorded after the customer accepts the final offer.</p>
      }
    </section>
  `,
})
export class PaymentPanel {
  readonly detail = input.required<RequestDetail>();
  readonly updated = output<RequestDetail>();
  private readonly api = inject(AdminApi);
  protected readonly methods = METHODS;
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly submitted = signal(false);
  protected readonly form = new FormGroup({
    amount: new FormControl<number | null>(null, [Validators.required, Validators.min(0.01)]),
    method: new FormControl<PaymentMethod>('Cash', { nonNullable: true }),
    reference: new FormControl('', { nonNullable: true }),
    notes: new FormControl('', { nonNullable: true }),
  });

  constructor() {
    // Pre-fill the amount with whatever is still unpaid.
    effect(() => { this.form.controls.amount.setValue(this.remaining() > 0 ? this.remaining() : null); });
  }

  protected remaining(): number {
    const d = this.detail();
    return Math.round(((d.finalOfferAmount ?? 0) - d.totalPaid) * 100) / 100;
  }

  protected methodLabel(m: string): string { return METHODS.find(x => x.value === m)?.label ?? m; }
  protected needsReference(): boolean { const m = this.form.controls.method.value; return m === 'Upi' || m === 'BankTransfer'; }
  protected show(n: 'amount'): boolean {
    const c = this.form.controls[n];
    return (c.touched || this.submitted()) && (c.invalid || Number(c.value) > this.remaining());
  }

  protected submit(): void {
    this.submitted.set(true); this.message.set('');
    const v = this.form.getRawValue();
    const amount = Number(v.amount);
    if (this.form.invalid || amount > this.remaining() || (this.needsReference() && !v.reference.trim())) return;
    this.busy.set(true);
    this.api.addPayment(this.detail().id, {
      amount, method: v.method, paymentReference: v.reference.trim() || null, paidAt: null, notes: v.notes.trim() || null,
    }).subscribe({
      next: d => {
        this.busy.set(false); this.failed.set(false); this.submitted.set(false);
        this.form.patchValue({ reference: '', notes: '' }); this.message.set('Payment recorded.'); this.updated.emit(d);
      },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
