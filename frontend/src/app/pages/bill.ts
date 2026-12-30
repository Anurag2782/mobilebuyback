import { Component, OnInit, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { InvoiceView } from '../core/api.models';
import { InvoiceSheet } from '../shared/invoice-sheet';
import { printBill } from '../shared/print';
import { StateView } from '../shared/state-view';

/** The customer's bill. Opened from the private link in the email (/bill/:token) or from the tracking page (/bill?reference=…&mobile=…). */
@Component({
  selector: 'app-bill',
  imports: [InvoiceSheet, StateView, RouterLink],
  template: `
    <div class="container page">
      <div class="no-print">
        <h1>Your purchase bill</h1>
        <p class="muted">To keep a copy, tap <strong>Print / save as PDF</strong> and choose “Save as PDF”.</p>
      </div>
      @switch (state()) {
        @case ('loading') { <app-state-view kind="loading" /> }
        @case ('missing') {
          <div class="banner banner--warn no-print">We could not find this bill. The link may be old (a newer one may have been emailed), or the bill is not ready yet.
            You can find your request with <a routerLink="/track">Track request</a> or by calling the store.</div>
        }
        @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
        @default {
          @if (bill(); as b) {
            <div class="actions no-print"><button class="btn btn--primary btn--lg" type="button" (click)="print()">Print / save as PDF</button></div>
            <app-invoice-sheet [bill]="b" />
          }
        }
      }
    </div>
  `,
})
export class Bill implements OnInit {
  readonly token = input<string>();
  readonly reference = input<string>();
  readonly mobile = input<string>();
  private readonly api = inject(ApiService);
  protected readonly bill = signal<InvoiceView | null>(null);
  protected readonly state = signal<'loading' | 'missing' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    const t = this.token(), ref = this.reference(), mob = this.mobile();
    if (!t && !(ref && mob)) { this.state.set('missing'); return; }
    (t ? this.api.invoiceByToken(t) : this.api.invoiceByReference(ref!, mob!)).subscribe({
      next: b => { this.bill.set(b); this.state.set('ready'); },
      error: (e: { status?: number }) => { if (e?.status === 404) this.state.set('missing'); else { this.error.set(friendlyError(e)); this.state.set('error'); } },
    });
  }

  protected print(): void { printBill(); }
}
