import { Component, OnInit, inject, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { notBlank } from '../core/validators';
import { InrPipe } from '../shared/inr.pipe';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { RuleKind } from './admin.models';
import { DeviceAdmin, PricingRuleAdmin, QuestionAdmin, ValueKind } from './management.models';

export const KIND_LABELS: Record<RuleKind, string> = {
  Deduction: 'Deduction (reduces the price)', Bonus: 'Bonus (adds to the price)',
  ManualReview: 'Needs manual inspection', Ineligible: 'Cannot be bought',
};

/** Same rules as the backend, so mistakes are caught before saving (the server checks again). */
export function ruleFormProblems(g: AbstractControl): ValidationErrors | null {
  const v = g.value as { kind: RuleKind; valueKind: ValueKind; value: number | null; customerMessage: string; effectiveFrom: string; effectiveTo: string };
  const problems: string[] = [];
  const value = Number(v.value ?? 0);
  if (v.kind === 'Deduction' || v.kind === 'Bonus') {
    if (!(value > 0)) problems.push('Enter a value above zero.');
    if (v.valueKind === 'Percentage' && value > 100) problems.push('A percentage cannot be more than 100.');
    if (Math.round(value * 100) / 100 !== value) problems.push('Use at most 2 decimals.');
  } else if (!(v.customerMessage ?? '').trim()) problems.push('Write the message customers will see.');
  if (v.effectiveFrom && v.effectiveTo && v.effectiveTo <= v.effectiveFrom) problems.push('The end date must be after the start date.');
  return problems.length ? { problems } : null;
}

@Component({
  selector: 'app-admin-pricing-rules',
  imports: [ReactiveFormsModule, StateView],
  template: `
    <div class="head-row"><h2>Pricing rules</h2><button type="button" class="btn btn--primary" (click)="startNew()" [disabled]="questions().length === 0">Add rule</button></div>
    <p class="muted">Each rule says what happens to the price when a customer picks an answer. Every change is recorded in the change history.</p>
    @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }

    @if (editing() !== undefined) {
      <form class="card" [formGroup]="form" (ngSubmit)="save()" novalidate>
        <h3>{{ editing() === null ? 'New rule' : 'Edit rule' }}</h3>
        <div class="form-grid">
          <label class="field wide"><span class="field__label">Rule name</span>
            <input class="input" formControlName="name" maxlength="150" placeholder="e.g. Screen - minor scratches" />
            @if (form.controls.name.touched && form.controls.name.invalid) { <span class="field__error" role="alert">Give the rule a name.</span> }</label>
          <label class="field wide"><span class="field__label">When the customer picks this answer</span>
            <select class="input" formControlName="conditionOptionId">
              <option [ngValue]="0">Choose an answer…</option>
              @for (q of questions(); track q.id) { <optgroup [label]="q.text">@for (o of q.options; track o.id) { <option [ngValue]="o.id">{{ o.label }}</option> }</optgroup> }
            </select>
            @if (form.controls.conditionOptionId.touched && form.controls.conditionOptionId.invalid) { <span class="field__error" role="alert">Choose the answer this rule belongs to.</span> }</label>
          <label class="field wide"><span class="field__label">What happens</span>
            <select class="input" formControlName="kind">@for (k of kinds; track k) { <option [value]="k">{{ kindLabel(k) }}</option> }</select></label>

          @if (isAmount()) {
            <label class="field"><span class="field__label">Amount type</span>
              <select class="input" formControlName="valueKind"><option value="Percentage">Percentage of base price</option><option value="Fixed">Fixed amount (₹)</option></select></label>
            <label class="field"><span class="field__label">Value {{ form.controls.valueKind.value === 'Percentage' ? '(%)' : '(₹)' }}</span>
              <input class="input" type="number" step="0.01" min="0" formControlName="value" /></label>
            <label class="field"><span class="field__label">Overlap group <span class="muted">(optional)</span></span>
              <input class="input" formControlName="overlapGroup" maxlength="50" placeholder="e.g. display" />
              <span class="muted small">Rules in the same group never add up: only the highest applies.</span></label>
          } @else {
            <label class="field wide"><span class="field__label">Message shown to the customer</span>
              <input class="input" formControlName="customerMessage" maxlength="500" /></label>
          }
          @if (isAmount()) {
            <label class="field"><span class="field__label">Only if this other answer is also picked <span class="muted">(optional)</span></span>
              <select class="input" formControlName="requiresConditionOptionId">
                <option [ngValue]="null">No condition</option>
                @for (q of questions(); track q.id) { <optgroup [label]="q.text">@for (o of q.options; track o.id) { <option [ngValue]="o.id">{{ o.label }}</option> }</optgroup> }
              </select></label>
          }
          <label class="field"><span class="field__label">Only for one model <span class="muted">(optional)</span></span>
            <select class="input" formControlName="deviceModelId"><option [ngValue]="null">All phones</option>@for (d of devices(); track d.id) { <option [ngValue]="d.id">{{ d.brandName }} {{ d.name }}</option> }</select></label>
          <label class="field"><span class="field__label">Starts on</span><input class="input" type="date" formControlName="effectiveFrom" /></label>
          <label class="field"><span class="field__label">Ends on <span class="muted">(optional)</span></span><input class="input" type="date" formControlName="effectiveTo" /></label>
        </div>
        <label class="inline-check"><input type="checkbox" formControlName="isActive" /> Rule is switched on</label>
        @if (submitted() && form.errors?.['problems']; as p) { <div class="banner banner--error" role="alert"><ul>@for (x of $any(p); track x) { <li>{{ x }}</li> }</ul></div> }
        <div class="actions"><button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save rule' }}</button>
          <button class="btn btn--ghost" type="button" (click)="cancel()">Cancel</button></div>
      </form>
    }

    <label class="field"><span class="field__label">Show rules for</span>
      <select class="input" [value]="filter()" (change)="setFilter($any($event.target).value)">
        <option value="">All questions</option>@for (q of questions(); track q.id) { <option [value]="q.id">{{ q.text }}</option> }</select></label>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (rules().length === 0) { <app-state-view kind="empty" message="No rules yet." /> }
        @else {
          <div class="table-wrap"><table class="list">
            <thead><tr><th>Rule</th><th>When the answer is</th><th>Effect</th><th>Group</th><th>Dates</th><th>On</th><th></th></tr></thead>
            <tbody>
              @for (r of rules(); track r.id) {
                <tr [class.off]="!r.isActive">
                  <td><strong>{{ r.name }}</strong>@if (r.deviceModelName) { <small>Only {{ r.deviceModelName }}</small> }</td>
                  <td>{{ r.optionLabel }}<small>{{ r.questionText }}</small>@if (r.requiresLabel) { <small>and also: {{ r.requiresLabel }}</small> }</td>
                  <td>{{ effect(r) }}@if (r.customerMessage) { <small>{{ r.customerMessage }}</small> }</td>
                  <td>{{ r.overlapGroup || '–' }}</td>
                  <td>{{ r.effectiveFrom.slice(0, 10) }}@if (r.effectiveTo) { <small>until {{ r.effectiveTo.slice(0, 10) }}</small> }</td>
                  <td>{{ r.isActive ? 'Yes' : 'No' }}</td>
                  <td><div class="actions">
                    <button type="button" class="btn btn--secondary btn--sm" (click)="edit(r)">Edit</button>
                    <button type="button" class="btn btn--secondary btn--sm" (click)="toggle(r)">{{ r.isActive ? 'Turn off' : 'Turn on' }}</button>
                    <button type="button" class="btn btn--danger btn--sm" (click)="remove(r)">Delete</button>
                  </div></td>
                </tr>
              }
            </tbody></table></div>
        }
      }
    }
  `,
})
export class AdminPricingRules implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly kinds: RuleKind[] = ['Deduction', 'Bonus', 'ManualReview', 'Ineligible'];
  protected readonly questions = signal<QuestionAdmin[]>([]);
  protected readonly devices = signal<DeviceAdmin[]>([]);
  protected readonly rules = signal<PricingRuleAdmin[]>([]);
  protected readonly filter = signal('');
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly busy = signal(false);
  protected readonly submitted = signal(false);
  protected readonly editing = signal<PricingRuleAdmin | null | undefined>(undefined);
  protected readonly form = new FormGroup({
    conditionOptionId: new FormControl(0, { nonNullable: true, validators: [Validators.min(1)] }),
    name: new FormControl('', { nonNullable: true, validators: [Validators.required, notBlank, Validators.maxLength(150)] }),
    kind: new FormControl<RuleKind>('Deduction', { nonNullable: true }),
    valueKind: new FormControl<ValueKind>('Percentage', { nonNullable: true }),
    value: new FormControl<number | null>(null),
    overlapGroup: new FormControl('', { nonNullable: true }),
    requiresConditionOptionId: new FormControl<number | null>(null),
    deviceModelId: new FormControl<number | null>(null),
    customerMessage: new FormControl('', { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
    effectiveFrom: new FormControl('', { nonNullable: true }),
    effectiveTo: new FormControl('', { nonNullable: true }),
  }, { validators: ruleFormProblems });

  ngOnInit(): void {
    this.api.questions().subscribe({ next: q => this.questions.set(q), error: e => { this.error.set(friendlyError(e)); this.state.set('error'); } });
    this.api.devices().subscribe({ next: d => this.devices.set(d) });
    this.load();
  }

  load(): void {
    this.state.set('loading');
    this.api.rules(this.filter() ? Number(this.filter()) : undefined).subscribe({
      next: r => { this.rules.set(r); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected setFilter(v: string): void { this.filter.set(v); this.load(); }
  protected kindLabel(k: RuleKind): string { return KIND_LABELS[k]; }
  protected isAmount(): boolean { const k = this.form.controls.kind.value; return k === 'Deduction' || k === 'Bonus'; }

  private readonly inr = new InrPipe();
  protected effect(r: PricingRuleAdmin): string {
    switch (r.kind) {
      case 'Deduction': return '− ' + (r.valueKind === 'Percentage' ? `${r.value}% of base` : this.inr.transform(r.value));
      case 'Bonus': return '+ ' + (r.valueKind === 'Percentage' ? `${r.value}% of base` : this.inr.transform(r.value));
      case 'ManualReview': return 'Needs manual inspection';
      default: return 'Cannot be bought';
    }
  }

  protected startNew(): void {
    this.message.set(''); this.submitted.set(false);
    this.form.reset({ conditionOptionId: 0, name: '', kind: 'Deduction', valueKind: 'Percentage', value: null, overlapGroup: '', requiresConditionOptionId: null,
      deviceModelId: null, customerMessage: '', isActive: true, effectiveFrom: '', effectiveTo: '' });
    this.editing.set(null);
  }

  protected edit(r: PricingRuleAdmin): void {
    this.message.set(''); this.submitted.set(false);
    this.form.reset({ conditionOptionId: r.conditionOptionId, name: r.name, kind: r.kind, valueKind: r.valueKind, value: r.value || null,
      overlapGroup: r.overlapGroup ?? '', requiresConditionOptionId: r.requiresConditionOptionId, deviceModelId: r.deviceModelId,
      customerMessage: r.customerMessage ?? '', isActive: r.isActive, effectiveFrom: r.effectiveFrom.slice(0, 10), effectiveTo: r.effectiveTo?.slice(0, 10) ?? '' });
    this.editing.set(r);
  }

  protected cancel(): void { this.editing.set(undefined); }

  private payload(isActive?: boolean) {
    const v = this.form.getRawValue();
    return {
      conditionOptionId: v.conditionOptionId, deviceModelId: v.deviceModelId, name: v.name.trim(), kind: v.kind,
      valueKind: v.valueKind, value: Number(v.value ?? 0), overlapGroup: v.overlapGroup.trim() || null,
      requiresConditionOptionId: v.requiresConditionOptionId, customerMessage: v.customerMessage.trim() || null,
      isActive: isActive ?? v.isActive, effectiveFrom: v.effectiveFrom ? `${v.effectiveFrom}T00:00:00` : null, effectiveTo: v.effectiveTo ? `${v.effectiveTo}T00:00:00` : null,
    };
  }

  protected save(): void {
    this.message.set(''); this.submitted.set(true);
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    this.api.saveRule(this.editing()?.id ?? null, this.payload()).subscribe({
      next: () => { this.busy.set(false); this.editing.set(undefined); this.load(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  /** Quick on/off switch: re-saves the rule with the opposite active flag. */
  protected toggle(r: PricingRuleAdmin): void {
    this.message.set('');
    this.api.saveRule(r.id, {
      conditionOptionId: r.conditionOptionId, deviceModelId: r.deviceModelId, name: r.name, kind: r.kind, valueKind: r.valueKind, value: r.value,
      overlapGroup: r.overlapGroup, requiresConditionOptionId: r.requiresConditionOptionId, customerMessage: r.customerMessage,
      isActive: !r.isActive, effectiveFrom: r.effectiveFrom, effectiveTo: r.effectiveTo,
    }).subscribe({ next: () => this.load(), error: e => this.message.set(friendlyError(e)) });
  }

  protected remove(r: PricingRuleAdmin): void {
    if (!confirm(`Delete the rule "${r.name}"? Past customer quotes are not affected. You can also just turn it off.`)) return;
    this.message.set('');
    this.api.deleteRule(r.id).subscribe({ next: () => this.load(), error: e => this.message.set(friendlyError(e)) });
  }
}
