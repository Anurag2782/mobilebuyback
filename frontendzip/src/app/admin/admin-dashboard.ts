import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { StateView } from '../shared/state-view';
import { AdminApi } from './admin-api';
import { DashboardResponse, RequestStatus } from './admin.models';
import { statusClass, statusLabel } from './status';

interface Tile { label: string; value: number; status: RequestStatus | null; link?: string; }

@Component({
  selector: 'app-admin-dashboard',
  imports: [RouterLink, DatePipe, InrPipe, StateView],
  template: `
    <h1>Dashboard</h1>
    @switch (status()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (data(); as d) {
          <div class="tiles">
            @for (t of tiles(); track t.label) {
              <a class="tile card" [routerLink]="t.link ?? '/admin/requests'" [queryParams]="t.link ? { status: 'Requested' } : t.status ? { status: t.status } : {}">
                <span class="tile__value">{{ t.value }}</span><span class="tile__label">{{ t.label }}</span>
              </a>
            }
          </div>
          <h2>Latest requests</h2>
          @if (d.recent.length === 0) {
            <app-state-view kind="empty" message="No requests yet. They will appear here when customers submit them." />
          } @else {
            <ul class="recent">
              @for (r of d.recent; track r.id) {
                <li class="card">
                  <a [routerLink]="['/admin/requests', r.id]"><strong>{{ r.reference }}</strong></a>
                  <span>{{ r.customerName }} · {{ r.device }}</span>
                  <span>{{ r.estimatedAmount | inr }} · {{ r.createdAt | date: 'medium' }}</span>
                  <span class="badge" [class]="'badge ' + cls(r.status)">{{ label(r.status) }}</span>
                </li>
              }
            </ul>
          }
        }
      }
    }
  `,
})
export class AdminDashboard implements OnInit {
  private readonly api = inject(AdminApi);
  protected readonly data = signal<DashboardResponse | null>(null);
  protected readonly status = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly label = statusLabel;
  protected readonly cls = statusClass;

  protected tiles(): Tile[] {
    const c = this.data()?.counts;
    if (!c) return [];
    return [
      { label: 'Total requests', value: c.total, status: null },
      { label: 'New', value: c.new, status: 'New' },
      { label: 'Under review', value: c.underReview, status: 'UnderReview' },
      { label: 'Offers made', value: c.offerMade, status: 'OfferMade' },
      { label: 'Accepted', value: c.accepted, status: 'Accepted' },
      { label: 'Completed purchases', value: c.completed, status: 'Completed' },
      { label: 'Rejected', value: c.rejected, status: 'Rejected' },
      { label: 'Pickups to confirm', value: c.pendingPickups, status: null, link: '/admin/logistics/pickups' },
    ];
  }

  ngOnInit(): void { this.load(); }

  load(): void {
    this.status.set('loading');
    this.api.dashboard().subscribe({
      next: d => { this.data.set(d); this.status.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.status.set('error'); },
    });
  }
}
