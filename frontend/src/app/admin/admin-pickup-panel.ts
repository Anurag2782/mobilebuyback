import { Component, OnInit, effect, inject, input, output, signal, untracked } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { PickupStatus } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { AdminManagementApi } from './admin-management-api';
import { PickupInfo } from './admin.models';
import { DatePipe } from '@angular/common';
import { PickupAssignment, Staff } from './management.models';

/** On a request that has home pickup: shows the address/time and lets the owner confirm, reschedule, complete or cancel. */
@Component({
  selector: 'app-pickup-panel',
  imports: [ReactiveFormsModule, DatePipe],
  template: `
    <section class="card">
      <h2>Home pickup <span [class]="'badge ' + cls(pickup().status)">{{ pickup().status }}</span></h2>
      <dl class="kv">
        <dt>Address</dt><dd>{{ pickup().addressLine }}<br />Pincode {{ pickup().pincode }}@if (pickup().landmark) { · {{ pickup().landmark }} }</dd>
        <dt>Customer asked for</dt><dd>{{ pickup().preferredDate }}, {{ pickup().preferredSlotLabel }}</dd>
        @if (pickup().confirmedDate) { <dt>Confirmed for</dt><dd><strong>{{ pickup().confirmedDate }}, {{ pickup().confirmedSlotLabel }}</strong></dd> }
        @if (pickup().adminNote) { <dt>Note</dt><dd>{{ pickup().adminNote }}</dd> }
        <dt>Pickup agent</dt><dd>@if (pickup().assignedAgentName) { <strong>{{ pickup().assignedAgentName }}</strong> } @else { <span class="muted">Nobody assigned yet</span> }</dd>
        @if (pickup().collectedByName) { <dt>Phone collected by</dt><dd><strong>{{ pickup().collectedByName }}</strong>@if (pickup().collectedAt) { <br /><span class="muted small">{{ pickup().collectedAt | date: 'dd MMM y, h:mm a' }}</span> }</dd> }
      </dl>

      @if (pickup().status === 'Requested' || pickup().status === 'Confirmed') {
        <div class="assign">
          <label class="field"><span class="field__label">{{ pickup().assignedAgentId ? 'Give this pickup to a different agent' : 'Give this pickup to an agent' }}</span>
            <select class="input" [value]="chosenAgent()" (change)="chosenAgent.set(+$any($event.target).value)">
              <option value="0">Choose an agent…</option>
              @for (a of agentOptions(); track a.id) { <option [value]="a.id">{{ a.displayName }}{{ a.openPickups ? ' (' + a.openPickups + ' open)' : '' }}</option> }
            </select></label>
          <button class="btn btn--secondary" type="button" [disabled]="busy() || chosenAgent() === 0" (click)="assign()">{{ pickup().assignedAgentId ? 'Reassign' : 'Assign agent' }}</button>
          @if (agentOptions().length === 0 && agentsLoaded()) { <p class="muted small">No active agents yet. Add one under Pickups and pincodes → Pickup agents.</p> }
        </div>
      }
      @if (history().length > 1 || (history().length === 1 && history()[0].status !== 'Active')) {
        <details class="assign-history"><summary>Who handled this pickup ({{ history().length }})</summary>
          <ol>@for (h of history(); track h.id) { <li><strong>{{ h.agentName }}</strong> · {{ h.status }} · assigned {{ h.assignedAt | date: 'dd MMM, h:mm a' }} by {{ h.assignedByName }}@if (h.endedAt) { · ended {{ h.endedAt | date: 'dd MMM, h:mm a' }} }@if (h.note) { <br /><span class="muted small">{{ h.note }}</span> }</li> }</ol>
        </details>
      }
      @if (pickup().status === 'Requested' || pickup().status === 'Confirmed') {
        <form [formGroup]="form" novalidate>
          <div class="form-grid">
            <label class="field"><span class="field__label">Pickup date</span><input class="input" type="date" formControlName="date" /></label>
            <label class="field"><span class="field__label">Time slot</span>
              <select class="input" formControlName="slot">@for (s of slots(); track s.id) { <option [value]="s.id">{{ s.label }}</option> }</select></label>
          </div>
          <label class="field"><span class="field__label">Note <span class="muted">(required to cancel)</span></span><textarea class="input" rows="2" maxlength="1000" formControlName="note"></textarea></label>
          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
          <div class="actions">
            <button class="btn btn--primary" type="button" (click)="send('Confirmed')" [disabled]="busy()">{{ pickup().status === 'Confirmed' ? 'Reschedule' : 'Confirm pickup' }}</button>
            @if (pickup().status === 'Confirmed') { <button class="btn btn--secondary" type="button" (click)="send('Completed')" [disabled]="busy()">Mark phone collected</button> }
            <button class="btn btn--danger" type="button" (click)="send('Cancelled')" [disabled]="busy()">Cancel pickup</button>
          </div>
        </form>
      }
    </section>
  `,
})
export class PickupPanel implements OnInit {
  readonly pickup = input.required<PickupInfo>();
  readonly changed = output<void>();
  private readonly api = inject(AdminManagementApi);
  protected readonly slots = signal<{ id: string; label: string }[]>([]);
  protected readonly agentOptions = signal<Staff[]>([]);
  protected readonly agentsLoaded = signal(false);
  protected readonly chosenAgent = signal(0);
  protected readonly history = signal<PickupAssignment[]>([]);
  protected readonly busy = signal(false); protected readonly message = signal(''); protected readonly failed = signal(false);
  protected readonly form = new FormGroup({ date: new FormControl('', { nonNullable: true }), slot: new FormControl('', { nonNullable: true }), note: new FormControl('', { nonNullable: true }) });

  constructor() {
    // Reload the agent list and the assignment history whenever the pickup is refreshed (e.g. after reassigning).
    effect(() => { this.pickup(); untracked(() => this.loadAgents()); });
  }

  protected cls(s: PickupStatus): string { return s === 'Requested' ? 'badge--new' : s === 'Confirmed' ? 'badge--progress' : s === 'Completed' ? 'badge--good' : 'badge--bad'; }

  ngOnInit(): void {
    const p = this.pickup();
    this.form.patchValue({ date: p.confirmedDate ?? p.preferredDate, slot: p.confirmedSlotId ?? p.preferredSlotId });
    this.api.pickupSettings().subscribe({
      next: s => {
        const all = s.slots.map(id => ({ id, label: id }));
        if (!all.some(x => x.id === p.preferredSlotId)) all.unshift({ id: p.preferredSlotId, label: p.preferredSlotLabel });
        this.slots.set(all.map(x => ({ id: x.id, label: x.id === p.preferredSlotId ? p.preferredSlotLabel : this.label(x.id) })));
      },
    });
  }

  private loadAgents(): void {
    this.api.agents().subscribe({ next: a => { this.agentOptions.set(a.filter(x => x.isActive && x.id !== this.pickup().assignedAgentId)); this.agentsLoaded.set(true); } });
    this.api.pickupAssignments(this.pickup().id).subscribe({ next: h => this.history.set(h) });
  }

  protected assign(): void {
    this.busy.set(true); this.message.set('');
    this.api.assignPickup(this.pickup().id, { agentId: this.chosenAgent(), note: this.form.getRawValue().note.trim() || null }).subscribe({
      next: () => { this.busy.set(false); this.failed.set(false); this.chosenAgent.set(0); this.changed.emit(); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }

  private label(id: string): string {
    const m = /^(\d{2}):(\d{2})-(\d{2}):(\d{2})$/.exec(id);
    if (!m) return id;
    const t = (h: number, mi: number) => `${h % 12 === 0 ? 12 : h % 12}:${String(mi).padStart(2, '0')} ${h < 12 ? 'AM' : 'PM'}`;
    return `${t(+m[1], +m[2])} - ${t(+m[3], +m[4])}`;
  }

  protected send(status: PickupStatus): void {
    const v = this.form.getRawValue();
    this.busy.set(true); this.message.set('');
    this.api.updatePickup(this.pickup().id, {
      status, confirmedDate: status === 'Confirmed' ? v.date : null, confirmedSlot: status === 'Confirmed' ? v.slot : null, note: v.note.trim() || null,
    }).subscribe({
      next: () => { this.busy.set(false); this.failed.set(false); this.form.controls.note.reset(''); this.changed.emit(); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
