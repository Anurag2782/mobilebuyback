import { Component, OnInit, inject, signal } from '@angular/core';
import { Pager } from '../shared/pager';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { notBlank } from '../core/validators';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { BrandAdmin, DeviceAdmin } from './management.models';

@Component({
  selector: 'app-admin-models',
  imports: [Pager, ReactiveFormsModule, StateView],
  template: `
    <div class="head-row"><h2>Models</h2><button type="button" class="btn btn--primary" (click)="startNew()" [disabled]="brands().length === 0">Add model</button></div>
    @if (state() === 'ready' && brands().length === 0) { <div class="banner banner--warn">Add a brand first (Brands tab).</div> }
    @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }

    @if (editing() !== undefined) {
      <form class="card" [formGroup]="form" (ngSubmit)="save()" novalidate>
        <h3>{{ editing() === null ? 'New model' : 'Edit model' }}</h3>
        <div class="form-grid">
          <label class="field"><span class="field__label">Brand</span>
            <select class="input" formControlName="brandId">@for (b of brands(); track b.id) { <option [ngValue]="b.id">{{ b.name }}</option> }</select></label>
          <label class="field"><span class="field__label">Model name</span>
            <input class="input" formControlName="name" maxlength="150" placeholder="e.g. Galaxy S23" />
            @if (form.controls.name.touched && form.controls.name.invalid) { <span class="field__error" role="alert">Enter the model name.</span> }</label>
          <label class="field"><span class="field__label">Release year <span class="muted">(optional)</span></span>
            <input class="input" type="number" formControlName="releaseYear" /></label>
          <label class="field wide"><span class="field__label">Description <span class="muted">(optional)</span></span>
            <input class="input" formControlName="description" maxlength="1000" /></label>
        </div>
        <label class="inline-check"><input type="checkbox" formControlName="isActive" /> Show this model to customers</label>
        <div class="actions"><button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save model' }}</button>
          <button class="btn btn--ghost" type="button" (click)="cancel()">Cancel</button></div>
      </form>
    }

    <label class="field"><span class="field__label">Show models of</span>
      <select class="input" [value]="filter()" (change)="setFilter($any($event.target).value)">
        <option value="">All brands</option>@for (b of brands(); track b.id) { <option [value]="b.id">{{ b.name }}</option> }</select></label>

    <label class="field"><span class="field__label">Search</span>
      <input class="input" type="search" [value]="search()" (input)="setSearch($any($event.target).value)" placeholder="Brand or model" /></label>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (devices().length === 0) { <app-state-view kind="empty" message="No models yet." /> }
        @else {
          <div class="table-wrap"><table class="list">
            <thead><tr><th>Model</th><th>Brand</th><th>Versions</th><th>Visible</th><th></th></tr></thead>
            <tbody>
              @for (d of devices(); track d.id) {
                <tr [class.off]="!d.isActive">
                  <td><strong>{{ d.name }}</strong>@if (d.releaseYear) { <small>{{ d.releaseYear }}</small> }</td><td>{{ d.brandName }}</td><td>{{ d.variantCount }}</td><td>{{ d.isActive ? 'Yes' : 'Hidden' }}</td>
                  <td><div class="actions">
                    <button type="button" class="btn btn--secondary btn--sm" (click)="edit(d)">Edit</button>
                    <button type="button" class="btn btn--danger btn--sm" (click)="remove(d)">Delete</button>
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
export class AdminModels implements OnInit {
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
  protected readonly brands = signal<BrandAdmin[]>([]);
  protected readonly devices = signal<DeviceAdmin[]>([]);
  protected readonly filter = signal('');
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly busy = signal(false);
  protected readonly editing = signal<DeviceAdmin | null | undefined>(undefined);
  protected readonly form = new FormGroup({
    brandId: new FormControl(0, { nonNullable: true, validators: [Validators.min(1)] }),
    name: new FormControl('', { nonNullable: true, validators: [Validators.required, notBlank, Validators.maxLength(150)] }),
    releaseYear: new FormControl<number | null>(null),
    description: new FormControl('', { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
  });

  ngOnInit(): void {
    this.api.brands().subscribe({ next: b => this.brands.set(b), error: e => { this.error.set(friendlyError(e)); this.state.set('error'); } });
    this.load();
  }

  load(): void {
    this.state.set('loading');
    this.api.devicesPage({ brandId: this.filter() ? Number(this.filter()) : undefined, search: this.search(), page: this.page(), pageSize: this.pageSize }).subscribe({
      next: r => { this.devices.set(r.items); this.total.set(r.totalCount); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected setFilter(v: string): void { this.filter.set(v); this.page.set(1); this.load(); }
  protected startNew(): void { this.message.set(''); this.form.reset({ brandId: Number(this.filter()) || this.brands()[0]?.id || 0, name: '', releaseYear: null, description: '', isActive: true }); this.editing.set(null); }
  protected edit(d: DeviceAdmin): void { this.message.set(''); this.form.reset({ brandId: d.brandId, name: d.name, releaseYear: d.releaseYear, description: d.description ?? '', isActive: d.isActive }); this.editing.set(d); }
  protected cancel(): void { this.editing.set(undefined); }

  protected save(): void {
    this.message.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.api.saveDevice(this.editing()?.id ?? null, { ...v, releaseYear: v.releaseYear === null ? null : Number(v.releaseYear), description: v.description.trim() || null }).subscribe({
      next: () => { this.busy.set(false); this.editing.set(undefined); this.load(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected remove(d: DeviceAdmin): void {
    if (!confirm(`Delete the model "${d.name}"? This cannot be undone.`)) return;
    this.message.set('');
    this.api.deleteDevice(d.id).subscribe({ next: () => this.load(), error: e => this.message.set(friendlyError(e)) });
  }
}
