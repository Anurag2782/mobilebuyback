import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { RecoveredRequest } from '../core/api.models';
import { indianMobile } from '../core/validators';

/**
 * "I forgot my reference number." Step 1: mobile number → a 6-digit code is emailed to the address given with the request.
 * Step 2: enter the code. Step 3: the customer sees their requests and can open the tracking page or the bill.
 */
@Component({
  selector: 'app-recover',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="container page">
      <h1>Find your reference number</h1>

      @if (step() === 1) {
        <p class="muted">Enter the mobile number you used. We will email a 6-digit code to the email address you gave us.</p>
        <form class="card" [formGroup]="mobileForm" (ngSubmit)="start()" novalidate>
          <label class="field"><span class="field__label">Mobile number</span>
            <input class="input" formControlName="mobile" type="tel" inputmode="tel" autocomplete="tel" placeholder="98765 43210" />
            @if (mobileForm.controls.mobile.invalid && mobileForm.controls.mobile.touched) { <span class="field__error" role="alert">Enter the 10-digit mobile number you used.</span> }</label>
          @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
          <button class="btn btn--primary btn--lg btn--block" type="submit" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Email me a code' }}</button>
        </form>
      }

      @if (step() === 2) {
        <div class="banner banner--info" role="status">{{ notice() }}</div>
        <form class="card" [formGroup]="codeForm" (ngSubmit)="verify()" novalidate>
          <label class="field"><span class="field__label">6-digit code</span>
            <input class="input" formControlName="code" inputmode="numeric" autocomplete="one-time-code" maxlength="6" placeholder="123456" />
            @if (codeForm.controls.code.invalid && codeForm.controls.code.touched) { <span class="field__error" role="alert">Enter the 6 digits from the email.</span> }</label>
          @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
          <button class="btn btn--primary btn--lg btn--block" type="submit" [disabled]="busy()">{{ busy() ? 'Checking…' : 'Show my requests' }}</button>
          <p class="muted small"><button type="button" class="link" (click)="back()">Use a different number or send a new code</button></p>
        </form>
      }

      @if (step() === 3) {
        @if (found().length === 0) { <div class="banner banner--warn">No requests were found for this number.</div> }
        @for (r of found(); track r.reference) {
          <article class="card">
            <p class="muted small">Submitted {{ r.createdAt.slice(0, 10) }}</p>
            <h2>{{ r.device }}</h2>
            <p>Reference number: <strong class="reference__code">{{ r.reference }}</strong> · {{ r.status }}</p>
            <div class="actions">
              <a class="btn btn--primary" routerLink="/track" [queryParams]="{ reference: r.reference, mobile: mobileValue() }">Track this request</a>
              @if (r.hasBill) { <a class="btn btn--secondary" routerLink="/bill" [queryParams]="{ reference: r.reference, mobile: mobileValue() }">View bill</a> }
            </div>
          </article>
        }
        <p class="muted small">Write the reference number down or take a screenshot.</p>
      }

      <p class="muted small">No email arrived, or you gave no email address? Please call the store and quote your name and mobile number. <a routerLink="/track">Back to Track request</a></p>
    </div>
  `,
})
export class Recover {
  private readonly api = inject(ApiService);
  protected readonly step = signal<1 | 2 | 3>(1);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected readonly found = signal<RecoveredRequest[]>([]);
  protected readonly mobileValue = signal('');

  protected readonly mobileForm = new FormGroup({ mobile: new FormControl('', { nonNullable: true, validators: [Validators.required, indianMobile] }) });
  protected readonly codeForm = new FormGroup({ code: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.pattern(/^\s*\d{6}\s*$/)] }) });

  protected start(): void {
    this.error.set('');
    if (this.mobileForm.invalid) { this.mobileForm.markAllAsTouched(); return; }
    this.busy.set(true);
    this.api.recoverStart(this.mobileForm.getRawValue().mobile).subscribe({
      next: r => { this.busy.set(false); this.notice.set(r.message); this.step.set(2); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }

  protected verify(): void {
    this.error.set('');
    if (this.codeForm.invalid) { this.codeForm.markAllAsTouched(); return; }
    this.busy.set(true);
    this.api.recoverVerify(this.mobileForm.getRawValue().mobile, this.codeForm.getRawValue().code.trim()).subscribe({
      next: r => { this.busy.set(false); this.mobileValue.set(r.mobile); this.found.set(r.requests); this.step.set(3); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }

  protected back(): void { this.error.set(''); this.codeForm.reset(); this.step.set(1); }
}
