import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, input, output, signal , effect, untracked } from '@angular/core';
import { visibleQuestions } from '../core/condition-form';
import { FormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { AdminManagementApi } from './admin-management-api';
import { InspectionEvidenceSection } from './inspection-evidence';
import { ChangeSource, Inspection, InspectionQuestion } from './management.models';

/**
 * The physical inspection. Starts with what the customer answered (or nothing), and lets the pickup agent or the owner
 * select or change answers. Every change is saved with who made it and why; the original customer answers are never lost.
 * mode 'admin': id = request id (also shows the recalculated price). mode 'agent': id = the agent's own pickup id (no prices).
 */
@Component({
  selector: 'app-inspection-panel',
  imports: [FormsModule, DatePipe, InrPipe, InspectionEvidenceSection],
  template: `
    @if (loadError()) { <div class="banner banner--error" role="alert">{{ loadError() }} <button class="btn btn--secondary btn--sm" type="button" (click)="load()">Try again</button></div> }
    @if (data(); as d) {
      <section [class.card]="mode() === 'admin'" class="insp">
        @if (mode() === 'admin') { <h2>Phone inspection</h2> }
        @if (d.completedAt) {
          <div class="banner banner--success" role="status">Inspection completed by <strong>{{ d.completedByName }}</strong> on {{ d.completedAt | date: 'dd MMM y, h:mm a' }}.
            @if (d.canEdit) { Changing any answer below will reopen it. }</div>
        } @else if (d.canEdit) {
          <div class="banner banner--info">Check the phone and select or correct each answer. Questions marked <strong>Required</strong> must be answered before the final offer.</div>
        }
        @if (!d.canEdit) { <div class="banner banner--warn">Answers are locked because the request is {{ d.requestStatus }}. To revise, move the request back to Under review first.</div> }
        @if (d.missingRequired.length > 0 && d.canEdit) {
          <div class="banner banner--warn" role="status"><strong>Still to do ({{ d.missingRequired.length }}):</strong>
            <ul>@for (m of d.missingRequired; track m) { <li>{{ m }}</li> }</ul></div>
        }

        @for (q of shownQuestions(); track q.id) {
          <fieldset class="question insp-q" [class.insp-q--changed]="changed(q)" [disabled]="!d.canEdit || busy()">
            <legend>{{ q.text }} @if (q.isRequired) { <span class="badge badge--new">Required</span> }</legend>
            @if (q.helpText) { <p class="muted small">{{ q.helpText }}</p> }
            <div class="options">
              @for (o of q.options; track o.id) {
                <label class="option">
                  @if (q.selectionType === 'Single') {
                    <input type="radio" [name]="'iq' + q.id" [checked]="isOn(q, o.id)" (change)="pick(q, o.id, true)" />
                  } @else {
                    <input type="checkbox" [checked]="isOn(q, o.id)" (change)="pick(q, o.id, $any($event.target).checked)" />
                  }
                  <span>{{ o.label }}</span>
                </label>
              }
            </div>
            <p class="insp-meta small muted">
              @if (q.customerOptionIds.length > 0) { Customer said: <strong>{{ labels(q, q.customerOptionIds) }}</strong>. } @else { Customer did not answer. }
              @if (q.setBy && q.setBy !== 'Customer') { Now set by <strong>{{ q.setByName }}</strong> ({{ who(q.setBy) }}). }
              @if (changed(q)) { <strong class="insp-unsaved"> Not saved yet.</strong> }
            </p>
            @if (d.canEdit && (working()[q.id]?.length ?? 0) > 0) { <button type="button" class="btn btn--secondary btn--sm" (click)="clear(q)">Clear this answer</button> }
          </fieldset>
        }

        <app-inspection-evidence [mode]="mode()" [id]="id()" [evidence]="d.evidence" [canEdit]="d.canEdit" [canEditId]="d.canEditId" [showId]="mode() === 'admin'" (updated)="onEvidence($event)" />

        @if (d.canEdit) {
          @if (dirtyCount() > 0) {
            <label class="field"><span class="field__label">Reason for the change {{ touchesCustomer() ? '(required: you are changing what the customer said)' : '(optional)' }}</span>
              <textarea class="input" rows="2" maxlength="500" [(ngModel)]="reason" name="reason" placeholder="e.g. Screen has a crack that was not mentioned"></textarea></label>
          }
          @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }
          <div class="actions insp-actions">
            <button class="btn btn--primary btn--lg" type="button" [disabled]="busy() || dirtyCount() === 0" (click)="save()">{{ busy() ? 'Saving…' : 'Save ' + dirtyCount() + ' change(s)' }}</button>
            <button class="btn btn--secondary btn--lg" type="button" [disabled]="busy() || dirtyCount() > 0 || d.missingRequired.length > 0 || !!d.completedAt" (click)="complete()">{{ d.completedAt ? 'Inspection completed' : 'Complete inspection' }}</button>
          </div>
          @if (dirtyCount() > 0) { <p class="muted small">Save your changes first, then complete the inspection.</p> }
        }

        @if (d.preview; as p) {
          <h3>Value from the checked answers</h3>
          <table class="breakdown"><tbody>
            <tr><th scope="row">Base buyback value</th><td>{{ p.baseValue | inr }}</td></tr>
            <tr class="minus"><th scope="row">Deductions</th><td>− {{ p.totalDeductions | inr }}</td></tr>
            <tr class="plus"><th scope="row">Bonuses</th><td>+ {{ p.totalBonuses | inr }}</td></tr>
            <tr><th scope="row"><strong>Inspected value</strong></th><td><strong>{{ p.estimate === null ? 'No price (' + p.outcome + ')' : (p.estimate | inr) }}</strong></td></tr>
            <tr class="skipped"><th scope="row">Estimate the customer saw online</th><td>{{ p.originalEstimate | inr }}</td></tr>
          </tbody></table>
          @for (w of p.warnings; track w) { <p class="muted small">{{ w }}</p> }
        }

        @if (d.changes.length > 0) {
          <details class="assign-history" open><summary>Answer changes ({{ d.changes.length }})</summary>
            <ol>@for (c of d.changes; track c.id) {
              <li><strong>{{ c.question }}</strong><br />
                {{ c.previousAnswer }} <span class="muted small">({{ c.previousSetBy ? who(c.previousSetBy) + (c.previousSetByName ? ': ' + c.previousSetByName : '') : 'no answer' }})</span>
                → <strong>{{ c.newAnswer }}</strong><br />
                <span class="muted small">Changed by {{ c.changedByName }} ({{ who(c.changedBy) }}) · {{ c.at | date: 'dd MMM y, h:mm a' }}@if (c.reason) { · {{ c.reason }} }</span></li>
            }</ol>
          </details>
        }
      </section>
    }
  `,
})
export class InspectionPanel implements OnInit {
  readonly mode = input.required<'admin' | 'agent'>();
  readonly id = input.required<number>();
  /** Request status on the owner's page: when it changes (e.g. to Accepted) the panel reloads. */
  readonly status = input<string>();
  readonly changed$ = output<void>({ alias: 'changed' });
  private readonly api = inject(AdminManagementApi);

  protected readonly data = signal<Inspection | null>(null);
  /** The working copy: questionId → chosen option ids (what is on screen, saved or not). */
  protected readonly working = signal<Record<number, number[]>>({});
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly loadError = signal('');
  protected reason = '';

  protected readonly dirty = computed(() => (this.data()?.questions ?? []).filter(q => this.changed(q)));
  protected readonly dirtyCount = computed(() => this.dirty().length);
  protected readonly touchesCustomer = computed(() => this.dirty().some(q => q.setBy === 'Customer' && q.selectedOptionIds.length > 0));

  protected readonly shownQuestions = computed(() => visibleQuestions(this.data()?.questions ?? [], Object.values(this.working()).flat()));

  constructor() {
    let seen: string | undefined;
    effect(() => {
      const s = this.status();
      if (seen !== undefined && s !== seen) untracked(() => this.load());
      seen = s;
    });
  }

  ngOnInit(): void { this.load(); }

  load(): void {
    this.loadError.set('');
    this.api.inspection(this.mode(), this.id()).subscribe({
      next: d => this.apply(d),
      error: e => this.loadError.set(friendlyError(e)),
    });
  }

  private apply(d: Inspection): void {
    this.data.set(d);
    this.working.set(Object.fromEntries(d.questions.map(q => [q.id, [...q.selectedOptionIds]])));
    this.reason = '';
  }

  /** A photo or the ID changed on the server. Keep answers the agent has changed but not saved yet. */
  protected onEvidence(d: Inspection): void { this.data.set(d); this.changed$.emit(); }

  protected isOn(q: InspectionQuestion, optionId: number): boolean { return (this.working()[q.id] ?? []).includes(optionId); }

  protected changed(q: InspectionQuestion): boolean {
    const now = new Set(this.working()[q.id] ?? []);
    return now.size !== q.selectedOptionIds.length || q.selectedOptionIds.some(id => !now.has(id));
  }

  protected pick(q: InspectionQuestion, optionId: number, on: boolean): void {
    const cur = this.working()[q.id] ?? [];
    const next = q.selectionType === 'Single' ? (on ? [optionId] : []) : on ? [...cur.filter(i => i !== optionId), optionId] : cur.filter(i => i !== optionId);
    this.working.set({ ...this.working(), [q.id]: next });
  }

  protected clear(q: InspectionQuestion): void { this.working.set({ ...this.working(), [q.id]: [] }); }

  protected labels(q: InspectionQuestion, ids: number[]): string { return q.options.filter(o => ids.includes(o.id)).map(o => o.label).join(', '); }
  protected who(s: ChangeSource): string { return s === 'PickupAgent' ? 'pickup agent' : s === 'Admin' ? 'owner' : 'customer'; }

  protected save(): void {
    this.busy.set(true); this.message.set('');
    const answers = this.dirty().map(q => ({ questionId: q.id, optionIds: this.working()[q.id] ?? [] }));
    this.api.saveInspection(this.mode(), this.id(), { answers, reason: this.reason.trim() || null }).subscribe({
      next: d => { this.busy.set(false); this.apply(d); this.changed$.emit(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected complete(): void {
    this.busy.set(true); this.message.set('');
    this.api.completeInspection(this.mode(), this.id()).subscribe({
      next: d => { this.busy.set(false); this.apply(d); this.changed$.emit(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }
}
