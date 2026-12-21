import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { StateView } from '../shared/state-view';
import { AdminApi } from './admin-api';
import { Paged, RequestListItem, RequestStatus } from './admin.models';
import { STATUSES, statusClass, statusLabel } from './status';

@Component({
  selector: 'app-admin-requests',
  imports: [ReactiveFormsModule, RouterLink, DatePipe, InrPipe, StateView],
  template: `
    <h1>Buyback requests</h1>
    <div class="quick" role="group" aria-label="Filter by status">
      <button type="button" [attr.aria-pressed]="!filters.controls.status.value" (click)="pick('')">All</button>
      @for (s of statuses; track s) { <button type="button" [attr.aria-pressed]="filters.controls.status.value === s" (click)="pick(s)">{{ label(s) }}</button> }
    </div>
    <form class="toolbar card" [formGroup]="filters" (ngSubmit)="search()">
      <label class="field"><span class="field__label">Reference or mobile</span>
        <input class="input" type="search" formControlName="search" placeholder="MB-2026-… or 98765…" /></label>
      <label class="field"><span class="field__label">Status</span>
        <select class="input" formControlName="status">
          <option value="">All statuses</option>
          @for (s of statuses; track s) { <option [value]="s">{{ label(s) }}</option> }
        </select></label>
      <label class="field"><span class="field__label">From date</span><input class="input" type="date" formControlName="from" /></label>
      <label class="field"><span class="field__label">To date</span><input class="input" type="date" formControlName="to" /></label>
      <div class="toolbar__actions">
        <button class="btn btn--primary" type="submit">Search</button>
        <button class="btn btn--ghost" type="button" (click)="reset()">Reset</button>
      </div>
    </form>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (result(); as r) {
          @if (r.items.length === 0) {
            <app-state-view kind="empty" message="No requests match these filters." />
          } @else {
            <p class="muted">{{ r.totalCount }} request{{ r.totalCount === 1 ? '' : 's' }}</p>
            <div class="table-wrap">
              <table class="list stack">
                <thead><tr><th>Reference</th><th>Customer</th><th>Phone</th><th>Estimate</th><th>Final offer</th><th>Status</th><th>Submitted</th></tr></thead>
                <tbody>
                  @for (x of r.items; track x.id) {
                    <tr>
                      <td data-label="Reference"><a [routerLink]="['/admin/requests', x.id]">{{ x.reference }}</a></td>
                      <td data-label="Customer">{{ x.customerName }}<small>{{ x.customerMobile }} · {{ x.city }}</small></td>
                      <td data-label="Phone">{{ x.device }}@if (x.hasPickup) { <small><span class="chip">Home pickup</span></small> }@if (x.photoCount) { <small>{{ x.photoCount }} photo(s)</small> }</td>
                      <td data-label="Estimate">{{ x.estimatedAmount | inr }}@if (x.outcome === 'ManualReviewRequired') { <small>needs inspection</small> }</td>
                      <td data-label="Final offer">{{ x.finalOfferAmount | inr }}</td>
                      <td data-label="Status"><span [class]="'badge ' + cls(x.status)">{{ label(x.status) }}</span></td>
                      <td data-label="Submitted">{{ x.createdAt | date: 'dd MMM y, h:mm a' }}</td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            <div class="pager">
              <button class="btn btn--secondary btn--sm" type="button" [disabled]="r.page <= 1" (click)="go(r.page - 1)">Previous</button>
              <span>Page {{ r.page }} of {{ r.totalPages }}</span>
              <button class="btn btn--secondary btn--sm" type="button" [disabled]="r.page >= r.totalPages" (click)="go(r.page + 1)">Next</button>
            </div>
          }
        }
      }
    }
  `,
})
export class AdminRequests implements OnInit {
  readonly status = input<string>();                  // ?status=New (from the dashboard tiles)
  private readonly api = inject(AdminApi);
  protected readonly statuses = STATUSES;
  protected readonly label = statusLabel;
  protected readonly cls = statusClass;
  protected readonly result = signal<Paged<RequestListItem> | null>(null);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  private page = 1;

  protected readonly filters = new FormGroup({
    search: new FormControl('', { nonNullable: true }),
    status: new FormControl<RequestStatus | ''>('', { nonNullable: true }),
    from: new FormControl('', { nonNullable: true }),
    to: new FormControl('', { nonNullable: true }),
  });

  ngOnInit(): void {
    const s = this.status();
    if (s && (STATUSES as string[]).includes(s)) this.filters.controls.status.setValue(s as RequestStatus);
    this.load();
  }

  protected pick(status: RequestStatus | ''): void { this.filters.controls.status.setValue(status); this.search(); }
  protected search(): void { this.page = 1; this.load(); }
  protected reset(): void { this.filters.reset(); this.page = 1; this.load(); }
  protected go(page: number): void { this.page = page; this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.requests({ ...this.filters.getRawValue(), page: this.page }).subscribe({
      next: r => { this.result.set(r); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }
}
