import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Pager } from '../shared/pager';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { DeviceAdmin, VariantAdmin } from './management.models';

@Component({
  selector: 'app-admin-variants',
  imports: [Pager, ReactiveFormsModule, StateView, InrPipe, DatePipe],
  template: `
    <div class="head-row"><h2>Versions and base buyback prices</h2><button type="button" class="btn btn--primary" (click)="startNew()">Add version</button></div>
    <p class="muted">The base buyback value is what the store will pay for this phone in perfect working condition. Customer estimates are calculated from it. A value of 0 means the store is not buying this version online yet.</p>
    @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }

    @if (editing() !== undefined) {
      <form class="card" [formGroup]="form" (ngSubmit)="save()" novalidate>
        <h3>{{ editing() === null ? 'New version' : 'Edit version' }}</h3>
        <div class="form-grid">
          <label class="field"><span class="field__label">Model</span>
            <select class="input" formControlName="deviceModelId">@for (d of devices(); track d.id) { <option [ngValue]="d.id">{{ d.brandName }} {{ d.name }}</option> }</select></label>
          <label class="field"><span class="field__label">Base buyback value (₹)</span>
            <input class="input" type="number" inputmode="decimal" step="0.01" min="0" formControlName="baseBuybackValue" />
            @if (form.controls.baseBuybackValue.touched && form.controls.baseBuybackValue.invalid) { <span class="field__error" role="alert">Enter an amount of 0 or more (at most 2 decimals).</span> }</label>
          <label class="field"><span class="field__label">RAM (GB)</span>
            <input class="input" type="number" formControlName="ramGb" min="1" max="64" />
            @if (form.controls.ramGb.touched && form.controls.ramGb.invalid) { <span class="field__error" role="alert">RAM must be 1 to 64 GB.</span> }</label>
          <label class="field"><span class="field__label">Storage (GB)</span>
            <input class="input" type="number" formControlName="storageGb" min="4" max="4096" />
            @if (form.controls.storageGb.touched && form.controls.storageGb.invalid) { <span class="field__error" role="alert">Storage must be 4 to 4096 GB.</span> }</label>
        </div>
        <label class="inline-check"><input type="checkbox" formControlName="isActive" /> Show this version to customers</label>
        <div class="actions"><button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save version' }}</button>
          <button class="btn btn--ghost" type="button" (click)="cancel()">Cancel</button></div>
      </form>
    }


    <label class="field"><span class="field__label">Search</span>
      <input class="input" type="search" [value]="search()" (input)="setSearch($any($event.target).value)" placeholder="Brand, model or storage" /></label>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (variants().length === 0) { <app-state-view kind="empty" message="No versions yet." /> }
        @else {
          <div class="table-wrap"><table class="list">
            <thead><tr><th>Phone</th><th>RAM / storage</th><th>Base buyback value</th><th>Price updated</th><th>Visible</th><th></th></tr></thead>
            <tbody>
              @for (v of variants(); track v.id) {
                <tr [class.off]="!v.isActive">
                  <td><strong>{{ v.brandName }} {{ v.modelName }}</strong></td><td>{{ v.ramGb }} GB / {{ v.storageGb }} GB</td>
                  <td>@if (v.baseBuybackValue > 0) { {{ v.baseBuybackValue | inr }} } @else { <span class="muted">Not buying yet</span> }</td>
                  <td>{{ v.baseValueUpdatedAt | date: 'dd MMM y' }}</td><td>{{ v.isActive ? 'Yes' : 'Hidden' }}</td>
                  <td><div class="actions">
                    <button type="button" class="btn btn--secondary btn--sm" (click)="edit(v)">Edit</button>
                    <button type="button" class="btn btn--danger btn--sm" (click)="remove(v)">Delete</button>
                  </div></td>
                </tr>
              }
            </tbody></table></div>
          <app-pager [total]="total()" [size]="pageSize" [page]="page()" (pageChange)="goTo($event)" />
        }
      }
    }
  `,
})
export class AdminVariants implements OnInit {
  protected readonly pageSize = 25;
  protected readonly page = signal(1);
  protected readonly total = signal(0);
  protected readonly search = signal('');
  private timer: ReturnType<typeof setTimeout> | undefined;
  protected setSearch(v: string): void {
    this.search.set(v);
    clearTimeout(this.timer);
    this.timer = setTimeout(() => { this.page.set(1); this.load(); }, 300);
  }
  protected goTo(p: number): void { this.page.set(p); this.load(); }
  private readonly api = inject(AdminManagementApi);
  protected readonly devices = signal<DeviceAdmin[]>([]);
  protected readonly variants = signal<VariantAdmin[]>([]);
  protected readonly filter = signal('');
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly busy = signal(false);
  protected readonly editing = signal<VariantAdmin | null | undefined>(undefined);
  protected readonly form = new FormGroup({
    deviceModelId: new FormControl(0, { nonNullable: true, validators: [Validators.min(1)] }),
    ramGb: new FormControl(4, { nonNullable: true, validators: [Validators.required, Validators.min(1), Validators.max(64)] }),
    storageGb: new FormControl(128, { nonNullable: true, validators: [Validators.required, Validators.min(4), Validators.max(4096)] }),
    baseBuybackValue: new FormControl(0, { nonNullable: true, validators: [Validators.required, Validators.min(0), Validators.max(10_000_000), (c) => Math.round(Number(c.value) * 100) / 100 === Number(c.value) ? null : { decimals: true }] }),
    isActive: new FormControl(true, { nonNullable: true }),
  });

  /** The model list for the form is loaded only when the form is opened (it can be long). */
  private withDevices(run: () => void): void {
    if (this.devices().length > 0) { run(); return; }
    this.api.devices().subscribe({ next: d => { this.devices.set(d); run(); }, error: e => this.message.set(friendlyError(e)) });
  }

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.state.set('loading');
    this.api.variantsPage({ search: this.search(), page: this.page(), pageSize: this.pageSize }).subscribe({
      next: r => { this.variants.set(r.items); this.total.set(r.totalCount); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected setFilter(v: string): void { this.filter.set(v); this.page.set(1); this.load(); }
  protected startNew(): void { this.withDevices(() => { this.message.set(''); this.form.reset({ deviceModelId: Number(this.filter()) || this.devices()[0]?.id || 0, ramGb: 4, storageGb: 128, baseBuybackValue: 0, isActive: true }); this.editing.set(null); }); }
  protected edit(v: VariantAdmin): void { this.withDevices(() => { this.message.set(''); this.form.reset({ deviceModelId: v.deviceModelId, ramGb: v.ramGb, storageGb: v.storageGb, baseBuybackValue: v.baseBuybackValue, isActive: v.isActive }); this.editing.set(v); }); }
  protected cancel(): void { this.editing.set(undefined); }

  protected save(): void {
    this.message.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    this.api.saveVariant(this.editing()?.id ?? null, this.form.getRawValue()).subscribe({
      next: () => { this.busy.set(false); this.editing.set(undefined); this.load(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected remove(v: VariantAdmin): void {
    if (!confirm(`Delete ${v.brandName} ${v.modelName} ${v.ramGb}/${v.storageGb} GB? This cannot be undone.`)) return;
    this.message.set('');
    this.api.deleteVariant(v.id).subscribe({ next: () => this.load(), error: e => this.message.set(friendlyError(e)) });
  }
}
