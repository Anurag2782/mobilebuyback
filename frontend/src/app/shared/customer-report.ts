import { HttpClient } from '@angular/common/http';
import { Component, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { CustomerReport } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { InrPipe } from './inr.pipe';

/** "View request summary": what the customer submitted. The server decides what each role may see. */
@Component({
  selector: 'app-customer-report',
  imports: [DatePipe, InrPipe],
  template: `
    <button type="button" class="btn btn--secondary" [disabled]="busy()" (click)="toggle()">{{ report() ? 'Hide request summary' : 'View request summary' }}</button>
    @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
    @if (report(); as r) {
      <section class="card report">
        <h3>Request {{ r.reference }}</h3>
        <dl class="summary">
          <dt>Submitted</dt><dd>{{ r.createdAt | date: 'dd MMM y, h:mm a' }}</dd>
          <dt>Phone</dt><dd>{{ r.device }}</dd>
          <dt>Name</dt><dd>{{ r.customerName }}</dd>
          @if (r.mobile) { <dt>Mobile</dt><dd>{{ r.mobile }}</dd> }
          @if (r.email) { <dt>Email</dt><dd>{{ r.email }}</dd> }
          <dt>City</dt><dd>{{ r.city }}</dd>
          @if (r.pickupAddress) { <dt>Pickup address</dt><dd>{{ r.pickupAddress }}</dd> }
          @if (r.imei) { <dt>IMEI</dt><dd>{{ r.imei }}</dd> }
          <dt>Photos added</dt><dd>{{ r.photoCount }}</dd>
          <dt>Indicative estimate</dt><dd class="strong">{{ r.estimate | inr }}</dd>
          @if (r.payment) { <dt>Preferred payment</dt><dd>{{ r.payment }}</dd> }
        </dl>
        <h4>Condition answers</h4>
        <dl class="summary">
          @for (a of r.answers; track a.question) { <dt>{{ a.question }}</dt><dd>{{ a.answer }}</dd> }
          @empty { <dt>No condition questions were answered.</dt><dd></dd> }
        </dl>
        <button type="button" class="btn btn--primary report__print" (click)="print()">Print or save as PDF</button>
      </section>
    }
  `,
})
export class CustomerReportView {
  readonly audience = input.required<'customer' | 'admin' | 'agent'>();
  /** Request id for the owner, pickup id for an agent. */
  readonly id = input<number>(0);
  readonly reference = input('');
  readonly mobile = input('');
  private readonly http = inject(HttpClient);
  protected readonly report = signal<CustomerReport | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  protected toggle(): void {
    if (this.report()) { this.report.set(null); return; }
    this.busy.set(true); this.error.set('');
    const call = this.audience() === 'customer'
      ? this.http.post<CustomerReport>('/api/buyback-requests/report', { reference: this.reference(), mobile: this.mobile() })
      : this.http.get<CustomerReport>(this.audience() === 'admin' ? `/api/admin/buyback-requests/${this.id()}/report` : `/api/agent/pickups/${this.id()}/report`);
    call.subscribe({
      next: r => { this.busy.set(false); this.report.set(r); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }
  protected print(): void { window.print(); }
}
