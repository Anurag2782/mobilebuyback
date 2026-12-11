import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { PickupStatus } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { Paged } from './admin.models';
import { PickupListItem, PickupSettings } from './management.models';
import { formatHour, formatTime } from '../core/time-format';

const STATUSES: PickupStatus[] = ['Requested', 'Confirmed', 'Completed', 'Cancelled'];

@Component({
  selector: 'app-admin-pickups',
  imports: [RouterLink, FormsModule, ReactiveFormsModule, StateView],
  template: `
    <h2>Pickup requests</h2>
    <p class="muted">Customers who chose home pickup. Open a request to confirm the date and time, mark it collected, or cancel.</p>
    <div class="toolbar card">
      <label class="field"><span class="field__label">Status</span>
        <select class="input" [ngModel]="status()" (ngModelChange)="setStatus($event)" name="status"><option value="">All</option>@for (s of statuses; track s) { <option [value]="s">{{ s }}</option> }</select></label>
      <label class="field"><span class="field__label">Pickup date</span>
        <input class="input" type="date" [ngModel]="date()" (ngModelChange)="setDate($event)" name="date" /></label>
    </div>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (result(); as r) {
          @if (r.items.length === 0) { <app-state-view kind="empty" message="No pickup requests match." /> }
          @else {
            <div class="table-wrap"><table class="list">
              <thead><tr><th>Customer</th><th>Phone</th><th>Address</th><th>Customer wanted</th><th>Confirmed</th><th>Status</th><th></th></tr></thead>
              <tbody>
                @for (x of r.items; track x.pickup.id) {
                  <tr>
                    <td>{{ x.customerName }}<small>{{ x.customerMobile }}</small></td>
                    <td>{{ x.device }}<small>{{ x.reference }}</small></td>
                    <td>{{ x.pickup.addressLine }}<small>{{ x.pickup.pincode }}@if (x.pickup.landmark) { · {{ x.pickup.landmark }} }</small></td>
                    <td>{{ x.pickup.preferredDate }}<small>{{ x.pickup.preferredSlotLabel }}</small></td>
                    <td>@if (x.pickup.confirmedDate) { {{ x.pickup.confirmedDate }}<small>{{ x.pickup.confirmedSlotLabel }}</small> } @else { – }</td>
                    <td><span [class]="'badge ' + cls(x.pickup.status)">{{ x.pickup.status }}</span></td>
                    <td><a class="btn btn--secondary btn--sm" [routerLink]="['/admin/requests', x.requestId]">Manage</a></td>
                  </tr>
                }
              </tbody></table></div>
            <div class="pager">
              <button class="btn btn--secondary btn--sm" type="button" [disabled]="r.page <= 1" (click)="go(r.page - 1)">Previous</button>
              <span>Page {{ r.page }} of {{ r.totalPages }}</span>
              <button class="btn btn--secondary btn--sm" type="button" [disabled]="r.page >= r.totalPages" (click)="go(r.page + 1)">Next</button>
            </div>
          }
        }
      }
    }

    <h2>Pickup times and rules</h2>
    <form class="card" [formGroup]="settings" (ngSubmit)="saveSettings()">
      <label class="inline-check"><input type="checkbox" formControlName="pickupEnabled" /> Offer home pickup</label>
      <label class="inline-check"><input type="checkbox" formControlName="sameDayEnabled" /> Offer same-day pickup</label>
      <label class="inline-check"><input type="checkbox" formControlName="nextDayEnabled" /> Offer next-day pickup</label>
      <div class="form-grid">
        <label class="field"><span class="field__label">Offer same-day pickup only before</span>
          <select class="input" formControlName="sameDayCutoffHour">@for (h of hours; track h.v) { <option [ngValue]="h.v">{{ h.label }}</option> }</select>
          <span class="muted small">After this time customers can only choose next-day pickup (India time).</span></label>
        <label class="field"><span class="field__label">Minimum notice for a same-day slot</span>
          <select class="input" formControlName="minHoursBeforeSlot">@for (n of notices; track n) { <option [ngValue]="n">{{ n === 0 ? 'No notice needed' : n + (n === 1 ? ' hour' : ' hours') }}</option> }</select>
          <span class="muted small">A slot must start at least this long from now.</span></label>
      </div>
      <h3>Pickup time slots</h3>
      <p class="muted small">Customers choose one of these windows. Set the start and end time, or tap a quick option.</p>
      @for (r of slotRows(); track $index; let i = $index) {
        <div class="slotrow">
          <input class="input" type="time" step="900" [value]="r.start" (input)="setSlot(i, 'start', $any($event.target).value)" aria-label="Start time" />
          <span class="muted">to</span>
          <input class="input" type="time" step="900" [value]="r.end" (input)="setSlot(i, 'end', $any($event.target).value)" aria-label="End time" />
          <span class="slotrow__label">{{ label(r) }}</span>
          <button class="btn btn--ghost btn--sm" type="button" (click)="removeSlot(i)" aria-label="Remove this slot">Remove</button>
        </div>
      }
      <div class="actions">
        <button class="btn btn--secondary btn--sm" type="button" (click)="addSlot()">+ Add time slot</button>
        <span class="muted small">Quick add:</span>
        @for (p of presets; track p.label) { <button class="btn btn--ghost btn--sm" type="button" (click)="addPreset(p)">{{ p.label }}</button> }
      </div>
      @if (slotError()) { <p class="field__error" role="alert">{{ slotError() }}</p> }
      @if (settingsMessage()) { <div [class]="'banner ' + (settingsFailed() ? 'banner--error' : 'banner--success')" role="status">{{ settingsMessage() }}</div> }
      <button class="btn btn--primary" type="submit">Save pickup settings</button>
    </form>
  `,
})
export class AdminPickups implements OnInit {
  readonly statusFilter = input<string>('', { alias: 'status' });
  private readonly api = inject(AdminManagementApi);
  protected readonly statuses = STATUSES;
  protected readonly status = signal<PickupStatus | ''>('');
  protected readonly date = signal('');
  protected readonly result = signal<Paged<PickupListItem> | null>(null);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly settingsMessage = signal(''); protected readonly settingsFailed = signal(false);
  private page = 1;
  protected readonly settings = new FormGroup({
    pickupEnabled: new FormControl(true, { nonNullable: true }), sameDayEnabled: new FormControl(true, { nonNullable: true }), nextDayEnabled: new FormControl(true, { nonNullable: true }),
    sameDayCutoffHour: new FormControl(15, { nonNullable: true }), minHoursBeforeSlot: new FormControl(2, { nonNullable: true }),
  });

  ngOnInit(): void {
    const s = this.statusFilter();
    if ((STATUSES as string[]).includes(s)) this.status.set(s as PickupStatus);
    this.api.pickupSettings().subscribe({ next: s => this.applySettings(s) });
    this.load();
  }

  protected cls(s: PickupStatus): string { return s === 'Requested' ? 'badge--new' : s === 'Confirmed' ? 'badge--progress' : s === 'Completed' ? 'badge--good' : 'badge--bad'; }
  protected setStatus(v: PickupStatus | ''): void { this.status.set(v); this.page = 1; this.load(); }
  protected setDate(v: string): void { this.date.set(v); this.page = 1; this.load(); }
  protected go(p: number): void { this.page = p; this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.pickups(this.status(), this.date(), this.page).subscribe({
      next: r => { this.result.set(r); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  // ----- pickup time slots (picked with time inputs, so there is no format to get wrong) -----
  protected readonly slotRows = signal<{ start: string; end: string }[]>([]);
  protected readonly hours = Array.from({ length: 24 }, (_, h) => ({ v: h, label: formatHour(h) }));
  protected readonly notices = [0, 1, 2, 3, 4, 6];
  protected readonly presets = [
    { label: 'Morning 10 AM - 1 PM', start: '10:00', end: '13:00' }, { label: 'Afternoon 1 PM - 4 PM', start: '13:00', end: '16:00' }, { label: 'Evening 4 PM - 7 PM', start: '16:00', end: '19:00' },
  ];

  private applySettings(s: PickupSettings): void {
    this.settings.reset({ pickupEnabled: s.pickupEnabled, sameDayEnabled: s.sameDayEnabled, nextDayEnabled: s.nextDayEnabled, sameDayCutoffHour: s.sameDayCutoffHour, minHoursBeforeSlot: s.minHoursBeforeSlot });
    this.slotRows.set(s.slots.map(id => { const [start, end] = id.split('-'); return { start, end }; }));
  }

  protected label(r: { start: string; end: string }): string { return r.start && r.end ? `${formatTime(r.start)} - ${formatTime(r.end)}` : ''; }
  protected setSlot(i: number, key: 'start' | 'end', value: string): void { this.slotRows.update(rows => rows.map((r, idx) => idx === i ? { ...r, [key]: value } : r)); }
  protected addSlot(): void { this.slotRows.update(rows => rows.length >= 8 ? rows : [...rows, { start: '10:00', end: '13:00' }]); }
  protected removeSlot(i: number): void { this.slotRows.update(rows => rows.filter((_, idx) => idx !== i)); }
  protected addPreset(p: { start: string; end: string }): void {
    if (this.slotRows().length < 8 && !this.slotRows().some(r => r.start === p.start && r.end === p.end)) this.slotRows.update(rows => [...rows, { start: p.start, end: p.end }]);
  }

  protected slotError(): string {
    const rows = this.slotRows();
    if (rows.length === 0) return 'Add at least one time slot.';
    if (rows.some(r => !r.start || !r.end)) return 'Choose a start and an end time for every slot.';
    if (rows.some(r => r.end <= r.start)) return 'The end time must be after the start time.';
    if (new Set(rows.map(r => r.start + r.end)).size !== rows.length) return 'The same time slot is listed twice.';
    return '';
  }

  protected saveSettings(): void {
    if (this.slotError()) { this.settingsFailed.set(true); this.settingsMessage.set(this.slotError()); return; }
    const v = this.settings.getRawValue();
    const slots = [...this.slotRows()].sort((a, b) => a.start.localeCompare(b.start)).map(r => `${r.start}-${r.end}`);
    this.api.savePickupSettings({ ...v, sameDayCutoffHour: Number(v.sameDayCutoffHour), minHoursBeforeSlot: Number(v.minHoursBeforeSlot), slots }).subscribe({
      next: s => { this.settingsFailed.set(false); this.settingsMessage.set('Pickup settings saved.'); this.applySettings(s); },
      error: e => { this.settingsFailed.set(true); this.settingsMessage.set(friendlyError(e)); },
    });
  }
}
