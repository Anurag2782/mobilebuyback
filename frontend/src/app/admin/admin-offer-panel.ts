import { Component, effect, inject, input, output, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { AdminApi } from './admin-api';
import { RequestDetail } from './admin.models';

const twoDecimals = (c: AbstractControl): ValidationErrors | null =>
  c.value === null || c.value === '' || Math.round(Number(c.value) * 100) / 100 === Number(c.value) ? null : { decimals: true };

const OPEN: string[] = ['New', 'UnderReview', 'OfferMade'];

/** Final offer after physical inspection. The original estimate is shown and never changed. */
@Component({
  selector: 'app-offer-panel',
  imports: [ReactiveFormsModule, InrPipe],
  template: `
    <section class="card">
      <h2>Final offer</h2>
      <dl class="kv">
        <dt>Estimate shown to customer</dt><dd>{{ detail().estimatedAmount | inr }}</dd>
        <dt>Current final offer</dt><dd>{{ detail().finalOfferAmount | inr }}</dd>
      </dl>
      @if (!canOffer()) {
        <p class="muted">The offer can no longer be changed because the request is {{ detail().status }}.</p>
      } @else {
        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <label class="field"><span class="field__label">Final offer (₹)</span>
            <input class="input" type="number" inputmode="decimal" step="0.01" min="0" formControlName="amount" />
            @if (shown('amount')) { <span class="field__error" role="alert">Enter an amount above zero with at most 2 decimals.</span> }
          </label>
          <label class="field"><span class="field__label">
            Reason for the difference @if (differs()) { <strong>(required: the offer is not equal to the estimate)</strong> } @else { <span class="muted">(optional)</span> }</span>
            <textarea class="input" rows="3" maxlength="1000" formControlName="reason" placeholder="e.g. Battery health lower than described"></textarea>
            @if (submitted() && form.errors?.['reasonRequired']) { <span class="field__error" role="alert">Please explain why the offer is different from the estimate.</span> }
          </label>
          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
          <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : (detail().finalOfferAmount === null ? 'Make offer' : 'Update offer') }}</button>
        </form>
      }
    </section>
  `,
})
export class OfferPanel {
  readonly detail = input.required<RequestDetail>();
  readonly updated = output<RequestDetail>();
  private readonly api = inject(AdminApi);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly submitted = signal(false);

  protected readonly form = new FormGroup({
    amount: new FormControl<number | null>(null, [Validators.required, Validators.min(0.01), Validators.max(10_000_000), twoDecimals]),
    reason: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(1000)] }),
  }, { validators: (g: AbstractControl) => this.reasonCheck(g) });

  constructor() {
    // Start from the saved offer, or from the estimate if no offer exists yet.
    effect(() => {
      const d = this.detail();
      this.form.patchValue({ amount: d.finalOfferAmount ?? d.estimatedAmount, reason: d.finalOfferReason ?? '' }, { emitEvent: false });
    });
  }

  protected canOffer(): boolean { return OPEN.includes(this.detail().status); }

  protected differs(): boolean {
    const a = this.form.controls.amount.value;
    return a !== null && Number(a) !== this.detail().estimatedAmount;
  }

  private reasonCheck(g: AbstractControl): ValidationErrors | null {
    const amount = g.get('amount')?.value as number | null;
    const reason = ((g.get('reason')?.value ?? '') as string).trim();
    return amount !== null && Number(amount) !== this.detail().estimatedAmount && !reason ? { reasonRequired: true } : null;
  }

  protected shown(name: 'amount'): boolean { const c = this.form.controls[name]; return c.invalid && (c.touched || this.submitted()); }

  protected submit(): void {
    this.submitted.set(true); this.message.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    const { amount, reason } = this.form.getRawValue();
    this.busy.set(true);
    this.api.setOffer(this.detail().id, Number(amount), reason.trim() || null).subscribe({
      next: d => { this.busy.set(false); this.failed.set(false); this.submitted.set(false); this.message.set('Offer saved.'); this.updated.emit(d); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
