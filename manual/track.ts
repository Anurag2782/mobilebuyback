import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { DatePipe } from '@angular/common';
import { ApiService, friendlyError } from '../core/api.service';
import { Tracking } from '../core/api.models';
import { indianMobile } from '../core/validators';
import { Icon } from '../shared/icon';
import { InrPipe } from '../shared/inr.pipe';

/** Customer-facing "Track my request": reference number + the mobile number used. Shows a step-by-step progress timeline. */
@Component({
  selector: 'app-track',
  imports: [ReactiveFormsModule, RouterLink, Icon, InrPipe, DatePipe],
  template: `
    <div class="container page">
      <h1>Track your request</h1>
      <p class="muted">Enter the reference number you received and the mobile number you gave us.</p>
      <p class="muted small">Forgot your reference number? <a routerLink="/track/recover">Find it with a code sent to your email</a>.</p>

      <form class="card trackform" [formGroup]="form" (ngSubmit)="lookup()" novalidate>
        <label class="field"><span class="field__label">Reference number</span>
          <input class="input" formControlName="reference" placeholder="MB-2026-ABC234" autocapitalize="characters" autocomplete="off" />
          @if (bad('reference')) { <span class="field__error" role="alert">Enter your reference number (it starts with MB-).</span> }</label>
        <label class="field"><span class="field__label">Mobile number</span>
          <input class="input" formControlName="mobile" type="tel" inputmode="tel" placeholder="98765 43210" autocomplete="tel" />
          @if (bad('mobile')) { <span class="field__error" role="alert">Enter the 10-digit mobile number you used.</span> }</label>
        <button class="btn btn--primary btn--lg" type="submit" [disabled]="busy()">{{ busy() ? 'Checking…' : 'Track my request' }}</button>
      </form>
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }

      @if (t(); as r) {
        <section class="card trackhead">
          <div><span class="muted small">Reference {{ r.reference }}</span><h2>{{ r.statusTitle }}</h2><p>{{ r.statusMessage }}</p></div>
          <span [class]="'badge ' + badge(r.status)">{{ r.status }}</span>
        </section>

        <div class="trackgrid">
          <section class="card">
            <h3>Progress</h3>
            <ol class="tl">
              @for (s of r.steps; track s.key) {
                <li [class]="s.state">
                  <span class="dot"><app-icon [name]="s.state === 'done' ? 'check' : s.state === 'current' ? 'clock' : 'circle'" [size]="16" /></span>
                  <div><h4>{{ s.title }}</h4><p>{{ s.description }}</p></div>
                </li>
              }
            </ol>
          </section>
          <div>
            <section class="card">
              <h3>Your request</h3>
              <dl class="kv">
                <dt>Phone</dt><dd>{{ r.device }}</dd>
                <dt>Submitted</dt><dd>{{ r.createdAt | date: 'dd MMM y, h:mm a' }}</dd>
                <dt>Online estimate</dt><dd>{{ r.estimatedAmount | inr }}</dd>
                @if (r.finalOfferAmount !== null) { <dt>Final offer</dt><dd><strong>{{ r.finalOfferAmount | inr }}</strong>@if (r.finalOfferReason) { <br /><span class="muted small">{{ r.finalOfferReason }}</span> }</dd> }
                @if (r.totalPaid > 0) { <dt>Paid so far</dt><dd>{{ r.totalPaid | inr }}</dd> }
              </dl>
            </section>
            @if (r.pickup; as p) {
              <section class="card">
                <h3>Home pickup</h3>
                <dl class="kv"><dt>Status</dt><dd>{{ p.status }}</dd><dt>When</dt><dd>{{ p.when }}</dd><dt>Address</dt><dd>{{ p.addressLine }}, {{ p.pincode }}</dd></dl>
              </section>
            }
            @if (r.status === 'Completed') {
              <section class="card">
                <h3>Your bill</h3>
                <p class="muted small" style="margin:0 0 .5rem">Your purchase is complete. You can view and save your bill.</p>
                <a class="btn btn--secondary" routerLink="/bill" [queryParams]="{ reference: r.reference, mobile: form.controls.mobile.value }">View my bill</a>
              </section>
            }
            <section class="card">
              <h3>Need help?</h3>
              <p class="muted small" style="margin:0 0 .5rem">Contact the shop and quote your reference number.</p>
              <p style="margin:0"><strong>{{ r.shopName }}</strong><br />{{ r.shopAddress }}<br /><a [href]="'tel:' + r.shopPhone">{{ r.shopPhone }}</a></p>
            </section>
          </div>
        </div>
        <button class="btn btn--secondary" type="button" (click)="lookup()" [disabled]="busy()">Refresh</button>
      } @else if (!error()) {
        <p class="muted small">Do not have a request yet? <a routerLink="/sell">Check your phone's price</a>.</p>
      }
    </div>
  `,
})
export class Track implements OnInit {
  readonly reference = input<string>();
  readonly mobile = input<string>();
  private readonly api = inject(ApiService);
  protected readonly t = signal<Tracking | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = new FormGroup({
    reference: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(6)] }),
    mobile: new FormControl('', { nonNullable: true, validators: [Validators.required, indianMobile] }),
  });

  ngOnInit(): void {
    this.form.patchValue({ reference: this.reference() ?? '', mobile: this.mobile() ?? '' });
    if (this.form.valid) this.lookup();      // arriving from the confirmation page: show the progress straight away
  }

  protected bad(n: 'reference' | 'mobile'): boolean { const c = this.form.controls[n]; return c.invalid && (c.touched || c.dirty); }
  protected badge(s: string): string { return s === 'Completed' || s === 'Accepted' ? 'badge--good' : s === 'Rejected' || s === 'Cancelled' ? 'badge--bad' : s === 'New' ? 'badge--new' : 'badge--progress'; }

  protected lookup(): void {
    this.error.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    const { reference, mobile } = this.form.getRawValue();
    this.busy.set(true);
    this.api.track(reference.trim(), mobile).subscribe({
      next: r => { this.busy.set(false); this.t.set(r); },
      error: (e: unknown) => {
        this.busy.set(false); this.t.set(null);
        this.error.set(e instanceof HttpErrorResponse && e.status === 404
          ? 'We could not find a request with these details. Please check the reference number and the mobile number you used.' : friendlyError(e));
      },
    });
  }
}
