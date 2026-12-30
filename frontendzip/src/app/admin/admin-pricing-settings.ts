import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { notBlank } from '../core/validators';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';

@Component({
  selector: 'app-admin-pricing-settings',
  imports: [ReactiveFormsModule, StateView],
  template: `
    <h2>Limits and defaults</h2>
    <p class="muted">These limits apply to every estimate, after all rules are added up. Current pricing version: <strong>{{ version() }}</strong> (it increases whenever rules or limits change).</p>
    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        <form class="card" [formGroup]="form" (ngSubmit)="save()" novalidate>
          <div class="form-grid">
            <label class="field"><span class="field__label">Maximum total deduction (% of base price)</span>
              <input class="input" type="number" step="0.01" min="0" max="100" formControlName="maxDeductionPercent" />
              @if (bad('maxDeductionPercent')) { <span class="field__error" role="alert">Enter 0 to 100.</span> }</label>
            <label class="field"><span class="field__label">Maximum total deduction (₹) <span class="muted">(optional)</span></span>
              <input class="input" type="number" step="0.01" min="0" formControlName="maxDeductionAmount" />
              @if (bad('maxDeductionAmount')) { <span class="field__error" role="alert">Cannot be negative.</span> }</label>
            <label class="field"><span class="field__label">Maximum total bonus (% of base price)</span>
              <input class="input" type="number" step="0.01" min="0" max="100" formControlName="maxBonusPercent" />
              @if (bad('maxBonusPercent')) { <span class="field__error" role="alert">Enter 0 to 100.</span> }</label>
            <label class="field"><span class="field__label">Maximum total bonus (₹) <span class="muted">(optional)</span></span>
              <input class="input" type="number" step="0.01" min="0" formControlName="maxBonusAmount" />
              @if (bad('maxBonusAmount')) { <span class="field__error" role="alert">Cannot be negative.</span> }</label>
            <label class="field"><span class="field__label">Minimum estimate (₹)</span>
              <input class="input" type="number" step="0.01" min="0" formControlName="minimumEstimateAmount" />
              <span class="muted small">The estimate is never lower than this (but never above the base price). Use 0 for no minimum.</span>
              @if (bad('minimumEstimateAmount')) { <span class="field__error" role="alert">Cannot be negative.</span> }</label>
          </div>
          <label class="inline-check"><input type="checkbox" formControlName="percentageBonusesEnabled" /> Allow percentage bonuses</label>
          <label class="field"><span class="field__label">Disclaimer shown with every estimate</span>
            <textarea class="input" rows="3" maxlength="1000" formControlName="disclaimer"></textarea>
            @if (bad('disclaimer')) { <span class="field__error" role="alert">The disclaimer is required.</span> }</label>
          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
          <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save limits' }}</button>
        </form>
      }
    }
  `,
})
export class AdminPricingSettings implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly busy = signal(false);
  protected readonly version = signal(0);
  protected readonly form = new FormGroup({
    maxDeductionPercent: new FormControl<number | null>(70, [Validators.required, Validators.min(0), Validators.max(100)]),
    maxDeductionAmount: new FormControl<number | null>(null, [Validators.min(0)]),
    maxBonusPercent: new FormControl<number | null>(10, [Validators.required, Validators.min(0), Validators.max(100)]),
    maxBonusAmount: new FormControl<number | null>(null, [Validators.min(0)]),
    minimumEstimateAmount: new FormControl<number | null>(0, [Validators.required, Validators.min(0)]),
    percentageBonusesEnabled: new FormControl(true, { nonNullable: true }),
    disclaimer: new FormControl('', { nonNullable: true, validators: [Validators.required, notBlank, Validators.maxLength(1000)] }),
  });

  ngOnInit(): void { this.load(); }

  protected bad(n: keyof typeof this.form.controls): boolean { const c = this.form.controls[n]; return c.invalid && c.touched; }

  load(): void {
    this.state.set('loading');
    this.api.settings().subscribe({
      next: s => { this.form.reset(s); this.version.set(s.pricingVersion); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected save(): void {
    this.message.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.api.saveSettings({
      maxDeductionPercent: Number(v.maxDeductionPercent), maxDeductionAmount: v.maxDeductionAmount === null ? null : Number(v.maxDeductionAmount),
      maxBonusPercent: Number(v.maxBonusPercent), maxBonusAmount: v.maxBonusAmount === null ? null : Number(v.maxBonusAmount),
      minimumEstimateAmount: Number(v.minimumEstimateAmount), percentageBonusesEnabled: v.percentageBonusesEnabled, disclaimer: v.disclaimer.trim(),
    }).subscribe({
      next: s => { this.busy.set(false); this.failed.set(false); this.version.set(s.pricingVersion); this.message.set('Limits saved.'); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
