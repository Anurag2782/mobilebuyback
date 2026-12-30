import { AgentBuy } from './agent-id-proof';
import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { AdminManagementApi } from './admin-management-api';
import { PaymentInput, RequestStatus } from './admin.models';
import { AgentSale } from './management.models';

const OPEN: RequestStatus[] = ['New', 'UnderReview', 'OfferMade'];

/**
 * "Buy the phone": the pickup agent does the whole purchase at the customer's door: offer, customer accepts, payment, complete, bill.
 * The server applies the same rules as for the owner (inspection first, a reason if the offer differs from the inspected value,
 * payments must add up). It only appears when the owner allows agents to buy.
 */
@Component({
  selector: 'app-agent-sale-panel',
  imports: [FormsModule, InrPipe, DatePipe, AgentBuy],
  template: `
    @if (loadError()) { <div class="banner banner--error" role="alert">{{ loadError() }}</div> }
    @if (s(); as d) {
      <section class="sale">
        <h3>Buy the phone</h3>
        @if (!d.canBuy) {
          <div class="banner banner--info">The owner has not allowed agents to buy phones. Finish the inspection and tell the owner the details.</div>
        } @else {
          <dl class="kv">
            <dt>Online estimate</dt><dd>{{ d.estimatedAmount | inr }}</dd>
            <dt>Inspected value</dt><dd>@if (d.inspectionCompleted && d.inspectedAmount !== null) { <strong>{{ d.inspectedAmount | inr }}</strong> <span class="muted small">(from the answers you checked)</span> } @else { <span class="muted">Complete the inspection first</span> }</dd>
            @if (d.finalOfferAmount !== null) { <dt>Final offer</dt><dd><strong>{{ d.finalOfferAmount | inr }}</strong>@if (d.finalOfferReason) { <br /><span class="muted small">{{ d.finalOfferReason }}</span> }</dd> }
            @if (d.totalPaid > 0) { <dt>Paid so far</dt><dd>{{ d.totalPaid | inr }}@if (remaining(d) > 0) { <span class="muted small"> · still to pay {{ remaining(d) | inr }}</span> }</dd> }
          </dl>

          @if (isOpen(d)) {
            @if (!d.inspectionCompleted) {
              <div class="banner banner--warn">Complete the inspection above (answers and photos) before you make an offer.</div>
            } @else {
              <h4>{{ d.status === 'OfferMade' ? 'Change the offer' : 'Make the offer' }}</h4>
              <label class="field"><span class="field__label">Your offer (₹)</span>
                <input class="input" type="number" inputmode="decimal" min="0" step="1" [(ngModel)]="offer" name="offer" /></label>
              @if (d.maxOffer !== null) { <p class="muted small">The most you can offer on your own is {{ d.maxOffer | inr }}. For more, call the owner.</p> }
              <label class="field"><span class="field__label">Reason @if (differs(d)) { <strong>(required: the offer is not the inspected value)</strong> } @else { <span class="muted">(optional)</span> }</span>
                <textarea class="input" rows="2" maxlength="1000" [(ngModel)]="reason" name="reason" placeholder="e.g. Customer agreed to a lower price for the scratches"></textarea></label>
              <button class="btn btn--primary btn--lg btn--block" type="button" [disabled]="busy() || !offer" (click)="makeOffer(d)">{{ d.status === 'OfferMade' ? 'Update offer' : 'Make offer' }}</button>
            }
          }

          @if (d.status === 'OfferMade') {
            <h4>What does the customer say?</h4>
            <div class="actions decide">
              <button class="btn btn--primary btn--lg" type="button" [disabled]="busy()" (click)="setStatus('Accepted', null)">Customer agrees</button>
              <button class="btn btn--secondary btn--lg" type="button" [disabled]="busy() || !declineNote.trim()" (click)="setStatus('Rejected', declineNote)">Customer says no</button>
            </div>
            <label class="field"><span class="field__label">If the customer says no, write why (required for "Customer says no")</span>
              <input class="input" maxlength="300" [(ngModel)]="declineNote" name="declineNote" placeholder="e.g. Wants a higher price" /></label>
          }

          @if (d.status === 'Accepted') {
            <h4>ID proof and payment</h4>
            <app-agent-buy [pickupId]="pickupId()" />
            <h4>Record the payment</h4>
            @if (remaining(d) > 0) {
              <label class="field"><span class="field__label">Amount paid now (₹)</span>
                <input class="input" type="number" inputmode="decimal" min="0" step="1" [(ngModel)]="payAmount" name="payAmount" /></label>
              <label class="field"><span class="field__label">How</span>
                <select class="input" [(ngModel)]="payMethod" name="payMethod">
                  <option value="Cash">Cash</option><option value="Upi">UPI</option><option value="BankTransfer">Bank transfer</option></select></label>
              @if (payMethod !== 'Cash') {
                <label class="field"><span class="field__label">Payment reference (UPI / bank reference number)</span>
                  <input class="input" maxlength="100" [(ngModel)]="payRef" name="payRef" /></label>
              }
              <button class="btn btn--primary btn--lg btn--block" type="button" [disabled]="busy() || !payAmount" (click)="pay(d)">Record payment</button>
            }
            @if (d.payments.length > 0) {
              <ul class="small">@for (p of d.payments; track p.id) { <li>{{ p.amount | inr }} · {{ p.method }}@if (p.paymentReference) { · {{ p.paymentReference }} }</li> }</ul>
            }
            @if (remaining(d) === 0 && d.finalOfferAmount !== null) {
              <div class="banner banner--success">Paid in full. Finish the purchase to create the bill.</div>
              <button class="btn btn--primary btn--lg btn--block" type="button" [disabled]="busy()" (click)="setStatus('Completed', null)">Complete the purchase</button>
            }
          }

          @if (d.status === 'Completed') {
            <div class="banner banner--success" role="status"><strong>Purchase complete.</strong> The phone is bought and collected.
              @if (d.billNumber) { Bill <strong>{{ d.billNumber }}</strong> was created. }</div>
            @if (d.billNumber) {
              <p class="small">@if (d.billEmailed) { <span class="badge badge--good">Bill emailed</span> to {{ d.customerEmail }} } @else if (d.billEmailError) { <span class="badge badge--bad">Bill not sent</span> {{ d.billEmailError }} } @else { <span class="muted">The bill has not been emailed yet.</span> }</p>
              <label class="field"><span class="field__label">Send the bill to (change it if the customer's email was wrong)</span>
                <input class="input" type="email" inputmode="email" [(ngModel)]="billEmail" name="billEmail" /></label>
              <button class="btn btn--secondary btn--lg btn--block" type="button" [disabled]="busy()" (click)="sendBill(d)">{{ d.billEmailed ? 'Email the bill again' : 'Email the bill' }}</button>
            }
          }

          @if (d.status === 'Rejected') {
            <div class="banner banner--warn" role="status"><strong>The customer said no.</strong> If that was a mistake, or the customer has changed their mind, you can reopen the offer.</div>
            @if (d.canReopen) {
              <p class="muted small">You can reopen it until {{ d.reopenUntil | date: 'dd MMM, h:mm a' }}.</p>
              <label class="field"><span class="field__label">Why are you reopening it? (required)</span>
                <input class="input" maxlength="300" [(ngModel)]="reopenReason" name="reopenReason" placeholder="e.g. Tapped 'says no' by mistake" /></label>
              <button class="btn btn--primary btn--lg btn--block" type="button" [disabled]="busy() || reopenReason.trim().length < 3" (click)="reopen()">Reopen the offer</button>
            } @else {
              <p class="muted small">The time for agents to reopen has passed, or the owner has not allowed it. Please call the owner to reopen it.</p>
            }
          }
          @if (d.status === 'Cancelled') { <div class="banner banner--info">This purchase was cancelled.</div> }
          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
        }
      </section>
    }
  `,
})
export class AgentSalePanel implements OnInit {
  readonly pickupId = input.required<number>();
  readonly changed = output<void>();
  private readonly api = inject(AdminManagementApi);

  protected readonly s = signal<AgentSale | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly loadError = signal('');
  protected offer: number | null = null;
  protected reason = '';
  protected declineNote = '';
  protected payAmount: number | null = null;
  protected payMethod: PaymentInput['method'] = 'Cash';
  protected payRef = '';
  protected billEmail = '';
  protected reopenReason = '';

  ngOnInit(): void { this.load(); }

  load(): void {
    this.api.agentSale(this.pickupId()).subscribe({ next: d => this.apply(d), error: e => this.loadError.set(friendlyError(e)) });
  }

  protected isOpen(d: AgentSale): boolean { return OPEN.includes(d.status); }
  protected remaining(d: AgentSale): number { return d.finalOfferAmount === null ? 0 : Math.max(0, Math.round((d.finalOfferAmount - d.totalPaid) * 100) / 100); }
  /** The offer is compared with the inspected value (or the estimate if there is none). */
  protected differs(d: AgentSale): boolean { return this.offer !== null && Number(this.offer) !== (d.inspectedAmount ?? d.estimatedAmount); }

  private apply(d: AgentSale): void {
    const first = this.s() === null;
    this.s.set(d);
    if (first || d.finalOfferAmount !== null) this.offer = d.finalOfferAmount ?? d.inspectedAmount ?? (first ? null : this.offer);
    if (d.finalOfferAmount !== null && d.status === 'Accepted') this.payAmount = this.remaining(d) || null;
    if (!this.billEmail) this.billEmail = d.customerEmail ?? '';
  }

  private run(call: ReturnType<AdminManagementApi['agentSale']>, ok: string): void {
    this.busy.set(true); this.message.set('');
    call.subscribe({
      next: d => { this.busy.set(false); this.failed.set(false); this.apply(d); this.message.set(ok); this.changed.emit(); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }

  protected makeOffer(d: AgentSale): void {
    if (this.offer === null) return;
    this.run(this.api.agentSaleOffer(this.pickupId(), Number(this.offer), this.reason.trim() || null), 'Offer saved. Tell the customer.');
    void d;
  }

  protected setStatus(status: RequestStatus, note: string | null): void {
    this.run(this.api.agentSaleStatus(this.pickupId(), status, note?.trim() || null),
      status === 'Accepted' ? 'Customer agreed. Now take the payment.' : status === 'Completed' ? 'Purchase complete.' : 'Saved.');
  }

  protected pay(d: AgentSale): void {
    if (this.payAmount === null) return;
    this.run(this.api.agentSalePayment(this.pickupId(), { amount: Number(this.payAmount), method: this.payMethod, paymentReference: this.payMethod === 'Cash' ? null : (this.payRef.trim() || null), paidAt: null, notes: null }), 'Payment recorded.');
    this.payRef = ''; void d;
  }

  protected reopen(): void {
    this.run(this.api.agentSaleReopen(this.pickupId(), this.reopenReason.trim()), 'Reopened. You can change the offer now.');
    this.reopenReason = '';
  }

  protected sendBill(d: AgentSale): void {
    const typed = this.billEmail.trim();
    this.run(this.api.agentSaleBill(this.pickupId(), typed && typed !== d.customerEmail ? typed : null), 'Bill sent (see the status above).');
  }
}
