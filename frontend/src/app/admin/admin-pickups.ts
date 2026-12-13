import { Component, OnInit, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, FormsModule, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { PickupStatus } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { Paged } from './admin.models';
import { PickupListItem } from './management.models';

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
            <div class="table-wrap"><table class="list stack">
              <thead><tr><th>Customer</th><th>Phone</th><th>Address</th><th>Customer wanted</th><th>Confirmed</th><th>Agent</th><th>Status</th><th></th></tr></thead>
              <tbody>
                @for (x of r.items; track x.pickup.id) {
                  <tr>
                    <td data-label="Customer">{{ x.customerName }}<small>{{ x.customerMobile }}</small></td>
                    <td data-label="Phone">{{ x.device }}<small>{{ x.reference }}</small></td>
                    <td data-label="Address">{{ x.pickup.addressLine }}<small>{{ x.pickup.pincode }}@if (x.pickup.landmark) { · {{ x.pickup.landmark }} }</small></td>
                    <td data-label="Customer wanted">{{ x.pickup.preferredDate }}<small>{{ x.pickup.preferredSlotLabel }}</small></td>
                    <td data-label="Confirmed">@if (x.pickup.confirmedDate) { {{ x.pickup.confirmedDate }}<small>{{ x.pickup.confirmedSlotLabel }}</small> } @else { – }</td>
                    <td data-label="Agent">@if (x.pickup.collectedByName) { {{ x.pickup.collectedByName }}<small>collected</small> } @else if (x.pickup.assignedAgentName) { {{ x.pickup.assignedAgentName }} } @else { <span class="muted">–</span> }</td>
                    <td data-label="Status"><span [class]="'badge ' + cls(x.pickup.status)">{{ x.pickup.status }}</span></td>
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
        <label class="field"><span class="field__label">Same-day only before (hour, 0-23, India time)</span><input class="input" type="number" min="0" max="23" formControlName="sameDayCutoffHour" /></label>
        <label class="field"><span class="field__label">Minimum notice for a same-day slot (hours)</span><input class="input" type="number" min="0" max="12" formControlName="minHoursBeforeSlot" /></label>
      </div>
      <label class="field"><span class="field__label">Time slots (one per line, like 10:00-13:00)</span>
        <textarea class="input" rows="4" formControlName="slots"></textarea></label>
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
    sameDayCutoffHour: new FormControl(15, { nonNullable: true }), minHoursBeforeSlot: new FormControl(2, { nonNullable: true }), slots: new FormControl('', { nonNullable: true }),
  });

  ngOnInit(): void {
    const s = this.statusFilter();
    if ((STATUSES as string[]).includes(s)) this.status.set(s as PickupStatus);
    this.api.pickupSettings().subscribe({ next: s => this.settings.reset({ ...s, slots: s.slots.join('\n') }) });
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

  protected saveSettings(): void {
    const v = this.settings.getRawValue();
    this.api.savePickupSettings({ ...v, sameDayCutoffHour: Number(v.sameDayCutoffHour), minHoursBeforeSlot: Number(v.minHoursBeforeSlot),
      slots: v.slots.split('\n').map(s => s.trim()).filter(s => s) }).subscribe({
      next: s => { this.settingsFailed.set(false); this.settingsMessage.set('Pickup settings saved.'); this.settings.reset({ ...s, slots: s.slots.join('\n') }); },
      error: e => { this.settingsFailed.set(true); this.settingsMessage.set(friendlyError(e)); },
    });
  }
}
