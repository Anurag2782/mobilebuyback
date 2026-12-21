import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { InvoiceSheet } from '../shared/invoice-sheet';
import { printBill } from '../shared/print';
import { AdminManagementApi } from './admin-management-api';
import { InvoiceAdmin } from './management.models';

/** The purchase bill for a Completed request: issued automatically, emailed to the customer, and can be sent again to a corrected address. */
@Component({
  selector: 'app-invoice-panel',
  imports: [ReactiveFormsModule, DatePipe, InrPipe, InvoiceSheet],
  template: `
    <section class="card">
      <h2>Purchase bill</h2>
      @if (loadError()) { <div class="banner banner--error" role="alert">{{ loadError() }}</div> }
      @if (data(); as d) {
        @if (!d.issued) {
          <p class="muted">No bill has been issued for this request. It is created automatically when the purchase is Completed.</p>
          @if (status() === 'Completed') { <button class="btn btn--secondary" type="button" [disabled]="busy()" (click)="issue()">Create the bill now</button> }
        } @else {
          <dl class="kv">
            <dt>Bill number</dt><dd><strong>{{ d.number }}</strong></dd>
            <dt>Issued</dt><dd>{{ d.issuedAt | date: 'dd MMM y, h:mm a' }}</dd>
            <dt>Amount</dt><dd>{{ d.amount | inr }}</dd>
            <dt>Emailed</dt>
            <dd>
              @if (d.emailedAt) { <span class="badge badge--good">Sent</span> to {{ d.emailedTo }} on {{ d.emailedAt | date: 'dd MMM, h:mm a' }} }
              @else if (d.emailError) { <span class="badge badge--bad">Not sent</span> {{ d.emailError }} }
              @else { <span class="muted">Not sent yet</span> }
            </dd>
          </dl>
          <label class="field"><span class="field__label">Send the bill to this email {{ d.customerEmail ? '' : '(this request has no email address)' }}</span>
            <input class="input" type="email" inputmode="email" [formControl]="email" placeholder="customer@example.com" /></label>
          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
          <div class="actions">
            <button class="btn btn--primary" type="button" [disabled]="busy()" (click)="send()">{{ busy() ? 'Sending…' : d.emailedAt ? 'Email the bill again' : 'Email the bill' }}</button>
            <button class="btn btn--secondary" type="button" (click)="show.set(!show())">{{ show() ? 'Hide the bill' : 'View / print the bill' }}</button>
          </div>
          <p class="muted small">Emailing again creates a new private link; the previous link stops working.</p>
          @if (show() && d.invoice; as inv) { <div class="bill-wrap"><button class="btn btn--secondary btn--sm no-print" type="button" (click)="print()">Print / save as PDF</button><app-invoice-sheet [bill]="inv" /></div> }
        }
      }
    </section>
  `,
})
export class InvoicePanel implements OnInit {
  readonly requestId = input.required<number>();
  readonly status = input.required<string>();
  readonly changed = output<void>();
  private readonly api = inject(AdminManagementApi);
  protected readonly data = signal<InvoiceAdmin | null>(null);
  protected readonly show = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly loadError = signal('');
  protected readonly email = new FormControl('', { nonNullable: true });

  ngOnInit(): void { this.load(); }

  private set(d: InvoiceAdmin): void { this.data.set(d); if (!this.email.dirty) this.email.setValue(d.customerEmail ?? ''); }

  load(): void {
    this.api.invoice(this.requestId()).subscribe({ next: d => this.set(d), error: e => this.loadError.set(friendlyError(e)) });
  }

  protected issue(): void {
    this.busy.set(true);
    this.api.issueInvoice(this.requestId()).subscribe({
      next: d => { this.busy.set(false); this.set(d); this.changed.emit(); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }

  protected send(): void {
    this.busy.set(true); this.message.set('');
    const typed = this.email.value.trim();
    this.api.sendInvoice(this.requestId(), typed && typed !== this.data()?.customerEmail ? typed : null).subscribe({
      next: d => {
        this.busy.set(false); this.set(d); this.changed.emit();
        this.failed.set(!d.emailedAt || !!d.emailError); this.message.set(d.emailError ? d.emailError : `Bill emailed to ${d.emailedTo}.`);
      },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }

  protected print(): void { printBill(); }
}
