import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { InvoiceView } from '../core/api.models';
import { InrPipe } from './inr.pipe';

/** The purchase bill / buyback receipt. Plain, high-contrast and print-friendly (Print → Save as PDF works well on phones and computers). */
@Component({
  selector: 'app-invoice-sheet',
  imports: [DatePipe, InrPipe],
  template: `
    @let b = bill();
    <article class="bill" aria-label="Purchase bill">
      <header class="bill__head">
        <div>
          <h2>{{ b.shopName }}</h2>
          <p>{{ b.shopAddress }}<br />Phone: {{ b.shopPhone }}@if (b.shopGstin) { <br />GSTIN: {{ b.shopGstin }} }</p>
        </div>
        <div class="bill__no">
          <strong>{{ b.documentTitle }}</strong>
          <span>No. {{ b.number }}</span>
          <span>Date: {{ b.issuedAt | date: 'dd MMM y' }}</span>
          <span>Ref: {{ b.reference }}</span>
        </div>
      </header>

      <section class="bill__grid">
        <div>
          <h3>Seller (customer)</h3>
          <p>{{ b.customerName }}<br />{{ b.city }}<br />Mobile: {{ b.customerMobile }}@if (b.customerEmail) { <br />{{ b.customerEmail }} }@if (b.idProof) { <br />ID proof: {{ b.idProof }} }</p>
        </div>
        <div>
          <h3>Item purchased</h3>
          <p><strong>{{ b.device }}</strong>@if (b.collectedBy) { <br />Collected by: {{ b.collectedBy }} }</p>
        </div>
      </section>

      @if (b.condition.length > 0) {
        <h3>Condition recorded at inspection</h3>
        <div class="bill__scroll"><table class="bill__table"><tbody>
          @for (c of b.condition; track c.label) { <tr><th scope="row">{{ c.label }}</th><td>{{ c.value }}</td></tr> }
        </tbody></table></div>
      }

      <h3>Payment</h3>
      <div class="bill__scroll"><table class="bill__table"><thead><tr><th>Date</th><th>Mode</th><th>Reference</th><th class="num">Amount</th></tr></thead><tbody>
        @for (p of b.payments; track $index) {
          <tr><td>{{ p.paidAt | date: 'dd MMM y' }}</td><td>{{ p.method }}</td><td>{{ p.reference ?? '–' }}</td><td class="num">{{ p.amount | inr }}</td></tr>
        }
        <tr class="bill__total"><td colspan="3">Total amount paid</td><td class="num">{{ b.amount | inr }}</td></tr>
      </tbody></table></div>

      <p class="bill__decl">{{ b.declaration }}</p>
      <div class="bill__sign"><span>Customer's signature</span><span>For {{ b.shopName }}</span></div>
    </article>
  `,
})
export class InvoiceSheet { readonly bill = input.required<InvoiceView>(); }
