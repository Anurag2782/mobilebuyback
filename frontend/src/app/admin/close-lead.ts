import { HttpClient } from '@angular/common/http';
import { Component, inject, input, output, signal } from '@angular/core';
import { friendlyError, problemOf } from '../core/api.service';

/** For when the normal customer or agent steps cannot be followed. */
@Component({
  selector: 'app-close-lead',
  template: `
    <details class="card">
      <summary>Close this lead by hand</summary>
      <p class="muted small">Use only when something stopped the normal steps. Your name, the time and the reason are kept in the history. No bill is made unless it was paid in full.</p>
      <label class="field"><span class="field__label">Close as</span>
        <select class="input" #status><option value="Completed">Completed</option><option value="Cancelled">Cancelled</option></select></label>
      <label class="field"><span class="field__label">Reason</span><textarea class="input" rows="2" maxlength="400" #reason></textarea></label>
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
      <button type="button" class="btn btn--danger" [disabled]="busy()" (click)="close(status.value, reason.value)">Close lead</button>
    </details>
  `,
})
export class CloseLeadBox {
  readonly requestId = input.required<number>();
  readonly closed = output<void>();
  private readonly http = inject(HttpClient);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected close(status: string, reason: string): void {
    this.busy.set(true); this.error.set('');
    this.http.post(`/api/admin/buyback-requests/${this.requestId()}/close`, { status, reason }).subscribe({
      next: () => { this.busy.set(false); this.closed.emit(); },
      error: e => { this.busy.set(false); this.error.set(problemOf(e)?.errors?.['reason']?.join(' ') ?? friendlyError(e)); },
    });
  }
}
