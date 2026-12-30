import { Component, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { AdminApi } from './admin-api';
import { RequestDetail, RequestStatus } from './admin.models';
import { statusClass, statusLabel } from './status';

const NEEDS_REASON: RequestStatus[] = ['Rejected', 'Cancelled'];
const HINTS: Partial<Record<RequestStatus, string>> = {
  UnderReview: 'Use this while you inspect the phone, or to revise an offer.',
  Accepted: 'The customer agreed to the final offer.',
  Rejected: 'The store will not buy the phone, or the customer declined the offer.',
  Completed: 'The phone is purchased. Payments recorded must equal the final offer.',
  Cancelled: 'The request was withdrawn. Not possible once payments are recorded.',
};

@Component({
  selector: 'app-status-panel',
  imports: [ReactiveFormsModule],
  template: `
    <section class="card">
      <h2>Status</h2>
      <p>Current status: <span [class]="'badge ' + cls(detail().status)">{{ label(detail().status) }}</span></p>
      @if (detail().canReopen) {
        <div class="banner banner--warn">The offer was rejected. If that was a mistake, or the customer has changed their mind, you can reopen it. It goes back to <strong>Under review</strong> so the offer can be changed.</div>
        <label class="field"><span class="field__label">Why are you reopening it? (required)</span>
          <input class="input" maxlength="300" [value]="reopenReason()" (input)="reopenReason.set($any($event.target).value)" placeholder="e.g. Customer called back and agreed to the new price" /></label>
        @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
        <button class="btn btn--primary" type="button" [disabled]="busy() || reopenReason().trim().length < 3" (click)="reopen()">Reopen this request</button>
      } @else if (detail().allowedStatuses.length === 0) {
        <p class="muted">This request is closed. No further status changes are possible.</p>
      } @else {
        <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <label class="field"><span class="field__label">Change status to</span>
            <select class="input" formControlName="status">
              <option value="">Choose…</option>
              @for (s of detail().allowedStatuses; track s) { <option [value]="s">{{ label(s) }}</option> }
            </select>
            @if (hint()) { <span class="muted small">{{ hint() }}</span> }
            @if (submitted() && form.controls.status.invalid) { <span class="field__error" role="alert">Choose a status.</span> }
          </label>
          <label class="field"><span class="field__label">Note @if (reasonNeeded()) { <strong>(required)</strong> } @else { <span class="muted">(optional)</span> }</span>
            <textarea class="input" rows="2" maxlength="1000" formControlName="note"></textarea>
            @if (submitted() && reasonNeeded() && !form.controls.note.value.trim()) { <span class="field__error" role="alert">Please write the reason.</span> }
          </label>
          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
          <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Update status' }}</button>
        </form>
      }
    </section>
  `,
})
export class StatusPanel {
  readonly detail = input.required<RequestDetail>();
  readonly updated = output<RequestDetail>();
  private readonly api = inject(AdminApi);
  protected readonly label = statusLabel;
  protected readonly cls = statusClass;
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly submitted = signal(false);
  protected readonly reopenReason = signal('');
  protected reopen(): void {
    this.busy.set(true); this.message.set('');
    this.api.reopen(this.detail().id, this.reopenReason().trim()).subscribe({
      next: d => { this.busy.set(false); this.failed.set(false); this.reopenReason.set(''); this.message.set('Reopened.'); this.updated.emit(d); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }

  protected readonly form = new FormGroup({
    status: new FormControl<RequestStatus | ''>('', { nonNullable: true }),
    note: new FormControl('', { nonNullable: true }),
  });

  protected reasonNeeded(): boolean { const s = this.form.controls.status.value; return s !== '' && NEEDS_REASON.includes(s); }
  protected hint(): string { const s = this.form.controls.status.value; return s ? HINTS[s] ?? '' : ''; }

  protected submit(): void {
    this.submitted.set(true); this.message.set('');
    const { status, note } = this.form.getRawValue();
    if (!status || (this.reasonNeeded() && !note.trim())) return;
    this.busy.set(true);
    this.api.changeStatus(this.detail().id, status, note.trim() || null).subscribe({
      next: d => {
        this.busy.set(false); this.failed.set(false); this.submitted.set(false);
        this.form.reset(); this.message.set('Status updated.'); this.updated.emit(d);
      },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
