import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { friendlyError } from '../core/api.service';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { Paged } from './admin.models';
import { PricingAudit } from './management.models';

const ACTIONS: Record<string, string> = {
  Created: 'Rule created', Updated: 'Rule changed', Deleted: 'Rule deleted', SettingsChanged: 'Limits changed',
  BaseValueSet: 'Base price set', BaseValueChanged: 'Base price changed',
};

/** Read-only log of who changed which price, rule or limit, with the values before and after. */
@Component({
  selector: 'app-admin-pricing-history',
  imports: [DatePipe, StateView],
  template: `
    <h2>Pricing change history</h2>
    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (result(); as r) {
          @if (r.items.length === 0) { <app-state-view kind="empty" message="No pricing changes recorded yet." /> }
          @else {
            <div class="table-wrap"><table class="list">
              <thead><tr><th>When</th><th>What</th><th>Pricing version</th><th>Details</th></tr></thead>
              <tbody>
                @for (a of r.items; track a.id) {
                  <tr>
                    <td>{{ a.at | date: 'dd MMM y, h:mm a' }}<small>admin #{{ a.changedByAdminId ?? '–' }}</small></td>
                    <td>{{ label(a.action) }}@if (a.pricingRuleId) { <small>rule #{{ a.pricingRuleId }}</small> }</td>
                    <td>{{ a.pricingVersionAfter }}</td>
                    <td>
                      <details><summary>Show values</summary>
                        @if (a.beforeJson) { <p class="small muted">Before</p><pre class="pre">{{ pretty(a.beforeJson) }}</pre> }
                        @if (a.afterJson) { <p class="small muted">After</p><pre class="pre">{{ pretty(a.afterJson) }}</pre> }
                      </details>
                    </td>
                  </tr>
                }
              </tbody></table></div>
            <div class="pager">
              <button class="btn btn--secondary btn--sm" type="button" [disabled]="r.page <= 1" (click)="go(r.page - 1)">Newer</button>
              <span>Page {{ r.page }} of {{ r.totalPages }}</span>
              <button class="btn btn--secondary btn--sm" type="button" [disabled]="r.page >= r.totalPages" (click)="go(r.page + 1)">Older</button>
            </div>
          }
        }
      }
    }
  `,
})
export class AdminPricingHistory implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly result = signal<Paged<PricingAudit> | null>(null);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  private page = 1;

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.audit(this.page).subscribe({
      next: r => { this.result.set(r); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected go(p: number): void { this.page = p; this.load(); }
  protected label(action: string): string { return ACTIONS[action] ?? action; }
  protected pretty(json: string): string { try { return JSON.stringify(JSON.parse(json), null, 2); } catch { return json; } }
}
