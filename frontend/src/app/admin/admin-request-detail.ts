import { CustomerReportView } from '../shared/customer-report';
import { CloseLeadBox } from './close-lead';
import { StaffCards } from '../shared/staff-cards';
import { StaffProfile } from '../core/api.models';
import { OpsApi } from './ops-api';
import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, input, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { StateView } from '../shared/state-view';
import { AdminApi } from './admin-api';
import { RequestDetail } from './admin.models';
import { OfferPanel } from './admin-offer-panel';
import { PaymentPanel } from './admin-payment-panel';
import { PickupPanel } from './admin-pickup-panel';
import { InspectionPanel } from './inspection-panel';
import { InvoicePanel } from './admin-invoice-panel';
import { StatusPanel } from './admin-status-panel';
import { statusClass, statusLabel } from './status';

@Component({
  selector: 'app-admin-request-detail',
  imports: [ReactiveFormsModule, RouterLink, DatePipe, InrPipe, StateView, OfferPanel, StatusPanel, PaymentPanel, PickupPanel, InspectionPanel, InvoicePanel, StaffCards, CustomerReportView, CloseLeadBox],
  template: `
    <a routerLink="/admin/requests" class="back">← All requests</a>
    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (d(); as r) {
          <div class="head">
            <h1>{{ r.reference }}</h1>
            <span [class]="'badge ' + cls(r.status)">{{ label(r.status) }}</span>
          </div>

          <div class="glance">
            <div><strong>{{ r.customerName }}</strong><span>{{ r.quote.brandName }} {{ r.quote.modelName }}, estimate {{ r.quote.finalEstimate | inr }}</span></div>
            <p>{{ nextStep(r.status) }}</p>
            <a class="btn btn--primary" [href]="'tel:' + r.customerMobile">Call customer</a>
          </div>

          @if (people().length) {
            <section class="card">
              <h2>Who is handling this</h2>
              <app-staff-cards [people]="people()" />
            </section>
          }

          <app-customer-report audience="admin" [id]="r.id" />
          @if (r.status !== 'Completed' && r.status !== 'Cancelled') { <app-close-lead [requestId]="r.id" (closed)="reload()" /> }

          <section class="card">
            <h2>Customer</h2>
            <dl class="kv">
              <dt>Name</dt><dd>{{ r.customerName }}</dd>
              <dt>Mobile</dt><dd><a [href]="'tel:' + r.customerMobile">{{ r.customerMobile }}</a></dd>
              <dt>Email</dt><dd>@if (r.customerEmail) { <a [href]="'mailto:' + r.customerEmail">{{ r.customerEmail }}</a> } @else { <span class="muted">not given</span> }</dd>
              <dt>City</dt><dd>{{ r.city }}</dd>
              <dt>Submitted</dt><dd>{{ r.createdAt | date: 'medium' }}</dd>
              <dt>Consent</dt><dd>Accepted {{ r.consentAcceptedAt | date: 'medium' }} (terms {{ r.consentVersion }})</dd>
            </dl>
          </section>

          <section class="card">
            <h2>Phone and estimate</h2>
            <p><strong>{{ r.quote.brandName }} {{ r.quote.modelName }}</strong> · {{ r.quote.ramGb }} GB RAM / {{ r.quote.storageGb }} GB storage</p>
            @if (r.quote.outcome === 'ManualReviewRequired') {
              <div class="banner banner--warn"><strong>Needs physical inspection.</strong>
                <ul>@for (w of r.quote.warnings; track w) { <li>{{ w }}</li> }</ul></div>
            }
            <table class="breakdown">
              <tbody>
                <tr><th scope="row">Base buyback value</th><td>{{ r.quote.baseValue | inr }}</td></tr>
                @for (x of r.quote.rules; track x.ruleId) {
                  @if (x.kind === 'Deduction' || x.kind === 'Bonus') {
                    <tr [class.minus]="x.kind === 'Deduction' && x.applied" [class.plus]="x.kind === 'Bonus' && x.applied" [class.skipped]="!x.applied">
                      <th scope="row">{{ x.ruleName }}@if (x.note) { <small>{{ x.note }}</small> }</th>
                      <td>{{ x.kind === 'Deduction' ? '−' : '+' }} {{ x.amount | inr }}</td>
                    </tr>
                  }
                }
              </tbody>
              <tfoot><tr><th scope="row">Estimate shown to customer</th><td>{{ r.quote.finalEstimate | inr }}</td></tr></tfoot>
            </table>
            <p class="muted small">Calculated {{ r.quote.calculatedAt | date: 'medium' }} · pricing version {{ r.quote.pricingVersion }}. This snapshot never changes when prices are edited later.</p>
          </section>

          @if (r.pickup; as pk) { <app-pickup-panel [pickup]="pk" (changed)="reload()" /> }
          <app-inspection-panel mode="admin" [id]="r.id" [status]="r.status" (changed)="reload()" />
          @if (r.status === 'Completed') { <app-invoice-panel [requestId]="r.id" [status]="r.status" (changed)="reload()" /> }
          <app-offer-panel [detail]="r" (updated)="onUpdated($event)" />
          <app-status-panel [detail]="r" (updated)="onUpdated($event)" />
          <app-payment-panel [detail]="r" (updated)="onUpdated($event)" />

          <section class="card">
            <h2>Customer's answers</h2>
            <dl class="kv">
              @for (a of r.quote.answers; track a.optionCode + a.questionCode) { <dt>{{ a.questionText }}</dt><dd>{{ a.optionLabel }}</dd> }
            </dl>
          </section>

          <section class="card">
            <h2>Photos</h2>
            @if (r.photos.length === 0) { <p class="muted">The customer did not upload photos.</p> }
            <div class="thumbs">
              @for (p of r.photos; track p.id) {
                @if (photoUrls()[p.id]; as url) {
                  <a [href]="url" target="_blank" rel="noopener"><img [src]="url" [alt]="'Photo ' + p.originalFileName" /></a>
                } @else { <div class="thumb thumb--loading">Loading…</div> }
              }
            </div>
          </section>

          <section class="card">
            <h2>Internal notes</h2>
            <p class="muted small">Only you can see these. Use them for inspection findings.</p>
            <textarea class="input" rows="5" maxlength="4000" [formControl]="notes" aria-label="Internal notes"></textarea>
            <div class="row">
              <button class="btn btn--primary" type="button" (click)="saveNotes()" [disabled]="savingNotes()">{{ savingNotes() ? 'Saving…' : 'Save notes' }}</button>
              @if (notesMessage()) { <span [class]="notesFailed() ? 'field__error' : 'ok'" role="status">{{ notesMessage() }}</span> }
            </div>
          </section>

          <section class="card">
            <h2>History</h2>
            <ul class="timeline">
              @for (h of r.history; track $index) {
                <li><strong>{{ label(h.toStatus) }}</strong> · {{ h.at | date: 'medium' }}@if (h.note) { <br /><span class="muted">{{ h.note }}</span> }</li>
              }
            </ul>
          </section>

        }
      }
    }
  `,
})
export class AdminRequestDetail implements OnInit {
  protected nextStep(status: string): string {
    const steps: Record<string, string> = {
      New: 'Next: review the details and contact the customer.',
      UnderReview: 'Next: inspect the phone, then make the final offer.',
      OfferMade: 'Next: record whether the customer accepts the offer.',
      Accepted: 'Next: record the payment and complete the purchase.',
      Completed: 'Purchase complete.',
      Rejected: 'The customer declined. Reopen only if they change their mind.',
      Cancelled: 'This request was cancelled.',
    };
    return steps[status] ?? '';
  }

  readonly id = input.required<string>();
  private readonly api = inject(AdminApi);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly d = signal<RequestDetail | null>(null);
  private readonly ops = inject(OpsApi);
  protected readonly people = signal<StaffProfile[]>([]);
  private loadPeople(): void { this.ops.people(Number(this.id())).subscribe({ next: p => this.people.set(p ?? []), error: () => undefined }); }
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly photoUrls = signal<Record<number, string>>({});
  protected readonly notes = new FormControl('', { nonNullable: true, validators: [Validators.maxLength(4000)] });
  protected readonly savingNotes = signal(false);
  protected readonly notesMessage = signal('');
  protected readonly notesFailed = signal(false);
  protected readonly label = statusLabel;
  protected readonly cls = statusClass;

  constructor() {
    // Free the temporary photo URLs when leaving the page.
    this.destroyRef.onDestroy(() => Object.values(this.photoUrls()).forEach(u => URL.revokeObjectURL(u)));
  }

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.request(Number(this.id())).subscribe({
      next: r => {
        this.d.set(r);
        this.notes.setValue(r.internalNotes ?? '');
        this.state.set('ready');
        this.loadPeople();
        r.photos.forEach(p => this.api.photo(r.id, p.id).subscribe({
          next: blob => this.photoUrls.update(m => ({ ...m, [p.id]: URL.createObjectURL(blob) })),
        }));
      },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  /** The pickup panel changed something: fetch the fresh data quietly (no loading flicker). */
  protected reload(): void { this.api.request(Number(this.id())).subscribe(r => this.d.set(r)); this.loadPeople(); }

  /** A panel changed the request: show the fresh data (offer, status, history, payments). */
  protected onUpdated(fresh: RequestDetail): void { this.d.set(fresh); }

  protected saveNotes(): void {
    const r = this.d();
    if (!r) return;
    this.savingNotes.set(true); this.notesMessage.set('');
    this.api.saveNotes(r.id, this.notes.value).subscribe({
      next: () => { this.savingNotes.set(false); this.notesFailed.set(false); this.notesMessage.set('Saved.'); },
      error: e => { this.savingNotes.set(false); this.notesFailed.set(true); this.notesMessage.set(friendlyError(e)); },
    });
  }
}
