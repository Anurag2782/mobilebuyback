import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { PickupStatus } from '../core/api.models';
import { StateView } from '../shared/state-view';
import { AdminAuth } from './admin-auth';
import { AdminManagementApi } from './admin-management-api';
import { AgentPickup } from './management.models';

/**
 * A pickup agent's own page, built for a phone: only the pickups given to this agent, big Call / Maps buttons,
 * and one clear "I collected the phone" action. No prices and nothing about other customers is shown.
 */
@Component({
  selector: 'app-agent-pickups',
  imports: [FormsModule, StateView, DatePipe],
  template: `
    <h1>My pickups</h1>
    <p class="muted">Hello {{ name() }}. These are the phones you have to collect.</p>
    <div class="seg" role="tablist" aria-label="Show">
      <button type="button" role="tab" [attr.aria-selected]="scope() === 'open'" [class.on]="scope() === 'open'" (click)="setScope('open')">To do</button>
      <button type="button" role="tab" [attr.aria-selected]="scope() === 'done'" [class.on]="scope() === 'done'" (click)="setScope('done')">Collected</button>
      <button type="button" class="btn btn--secondary btn--sm refresh" (click)="load()">Refresh</button>
    </div>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (items().length === 0) {
          <app-state-view kind="empty" [message]="scope() === 'open' ? 'Nothing is assigned to you right now.' : 'You have not collected any phones yet.'" />
        }
        @for (x of items(); track x.pickup.id) {
          <article class="card agent-card">
            <div class="agent-card__top">
              <span [class]="'badge ' + cls(x.pickup.status)">{{ x.pickup.status === 'Requested' ? 'Waiting for owner to confirm' : x.pickup.status }}</span>
              <strong>{{ when(x) }}</strong>
            </div>
            <h2>{{ x.customerName }}</h2>
            <p class="agent-card__device">{{ x.device }} <span class="muted small">· {{ x.reference }}</span></p>
            <p class="agent-card__addr">{{ x.pickup.addressLine }}<br />Pincode {{ x.pickup.pincode }}@if (x.pickup.landmark) { · {{ x.pickup.landmark }} }</p>
            <div class="agent-card__buttons">
              <a class="btn btn--primary btn--lg" [href]="'tel:' + x.customerMobile">Call {{ x.customerMobile }}</a>
              <a class="btn btn--secondary btn--lg" [href]="maps(x)" target="_blank" rel="noopener noreferrer">Open in Maps</a>
            </div>
            @if (x.pickup.adminNote) { <p class="muted small">Owner's note: {{ x.pickup.adminNote }}</p> }

            @if (x.pickup.status === 'Confirmed') {
              @if (confirming() === x.pickup.id) {
                <label class="field"><span class="field__label">Note (optional): IMEI, condition, anything the owner should know</span>
                  <textarea class="input" rows="2" maxlength="1000" [(ngModel)]="note" name="note"></textarea></label>
                @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }
                <div class="actions">
                  <button class="btn btn--primary btn--lg" type="button" [disabled]="busy()" (click)="complete(x)">{{ busy() ? 'Saving…' : 'Yes, I collected the phone' }}</button>
                  <button class="btn btn--secondary" type="button" [disabled]="busy()" (click)="confirming.set(null)">Not yet</button>
                </div>
              } @else {
                <button class="btn btn--primary btn--lg btn--block" type="button" (click)="ask(x.pickup.id)">Mark phone collected</button>
              }
            }
            @if (x.pickup.status === 'Completed') { <p class="muted small">Collected {{ x.pickup.collectedAt | date: 'dd MMM y, h:mm a' }}</p> }
          </article>
        }
      }
    }
  `,
})
export class AgentPickups implements OnInit {
  private readonly api = inject(AdminManagementApi);
  private readonly auth = inject(AdminAuth);
  protected readonly scope = signal<'open' | 'done'>('open');
  protected readonly items = signal<AgentPickup[]>([]);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly confirming = signal<number | null>(null);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected note = '';

  protected name(): string { return this.auth.session()?.displayName ?? ''; }
  protected cls(s: PickupStatus): string { return s === 'Requested' ? 'badge--new' : s === 'Confirmed' ? 'badge--progress' : s === 'Completed' ? 'badge--good' : 'badge--bad'; }
  protected when(x: AgentPickup): string { const p = x.pickup; return p.confirmedDate ? `${p.confirmedDate}, ${p.confirmedSlotLabel}` : `${p.preferredDate}, ${p.preferredSlotLabel}`; }
  protected maps(x: AgentPickup): string { return 'https://www.google.com/maps/search/?api=1&query=' + encodeURIComponent(`${x.pickup.addressLine} ${x.pickup.pincode}`); }

  ngOnInit(): void { this.load(); }
  protected setScope(s: 'open' | 'done'): void { this.scope.set(s); this.load(); }

  load(): void {
    this.state.set('loading'); this.confirming.set(null);
    this.api.agentPickups(this.scope()).subscribe({
      next: r => { this.items.set(r); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected ask(id: number): void { this.note = ''; this.message.set(''); this.confirming.set(id); }

  protected complete(x: AgentPickup): void {
    this.busy.set(true); this.message.set('');
    this.api.agentComplete(x.pickup.id, { note: this.note.trim() || null }).subscribe({
      next: () => { this.busy.set(false); this.load(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }
}
