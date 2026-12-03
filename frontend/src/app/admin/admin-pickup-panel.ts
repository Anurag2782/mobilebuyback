import { Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { PickupStatus } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { AdminManagementApi } from './admin-management-api';
import { PickupInfo } from './admin.models';

/** On a request that has home pickup: shows the address/time and lets the owner confirm, reschedule, complete or cancel. */
@Component({
  selector: 'app-pickup-panel',
  imports: [ReactiveFormsModule],
  template: `
    <section class="card">
      <h2>Home pickup <span [class]="'badge ' + cls(pickup().status)">{{ pickup().status }}</span></h2>
      <dl class="kv">
        <dt>Address</dt><dd>{{ pickup().addressLine }}<br />Pincode {{ pickup().pincode }}@if (pickup().landmark) { · {{ pickup().landmark }} }</dd>
        <dt>Customer asked for</dt><dd>{{ pickup().preferredDate }}, {{ pickup().preferredSlotLabel }}</dd>
        @if (pickup().confirmedDate) { <dt>Confirmed for</dt><dd><strong>{{ pickup().confirmedDate }}, {{ pickup().confirmedSlotLabel }}</strong></dd> }
        @if (pickup().adminNote) { <dt>Note</dt><dd>{{ pickup().adminNote }}</dd> }
      </dl>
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
  protected readonly busy = signal(false); protected readonly message = signal(''); protected readonly failed = signal(false);
  protected readonly form = new FormGroup({ date: new FormControl('', { nonNullable: true }), slot: new FormControl('', { nonNullable: true }), note: new FormControl('', { nonNullable: true }) });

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
