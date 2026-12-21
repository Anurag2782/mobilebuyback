import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { notBlank } from '../core/validators';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { BrandAdmin } from './management.models';

@Component({
  selector: 'app-admin-brands',
  imports: [ReactiveFormsModule, StateView],
  template: `
    <div class="head-row"><h2>Brands</h2><button type="button" class="btn btn--primary" (click)="startNew()">Add brand</button></div>
    @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }

    @if (editing() !== undefined) {
      <form class="card" [formGroup]="form" (ngSubmit)="save()" novalidate>
        <h3>{{ editing() === null ? 'New brand' : 'Edit brand' }}</h3>
        <div class="form-grid">
          <label class="field"><span class="field__label">Brand name</span>
            <input class="input" formControlName="name" maxlength="100" />
            @if (form.controls.name.touched && form.controls.name.invalid) { <span class="field__error" role="alert">Enter the brand name.</span> }</label>
          <label class="field"><span class="field__label">Display order</span>
            <input class="input" type="number" formControlName="sortOrder" min="0" max="10000" /></label>
        </div>
        <label class="inline-check"><input type="checkbox" formControlName="isActive" /> Show this brand to customers</label>
        <div class="actions"><button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save brand' }}</button>
          <button class="btn btn--ghost" type="button" (click)="cancel()">Cancel</button></div>
      </form>
    }

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (brands().length === 0) { <app-state-view kind="empty" message="No brands yet. Add your first brand." /> }
        @else {
          <div class="table-wrap"><table class="list">
            <thead><tr><th>Brand</th><th>Models</th><th>Visible</th><th></th></tr></thead>
            <tbody>
              @for (b of brands(); track b.id) {
                <tr [class.off]="!b.isActive">
                  <td><strong>{{ b.name }}</strong></td><td>{{ b.modelCount }}</td><td>{{ b.isActive ? 'Yes' : 'Hidden' }}</td>
                  <td class="actions">
                    <button type="button" class="btn btn--secondary btn--sm" (click)="edit(b)">Edit</button>
                    <button type="button" class="btn btn--danger btn--sm" (click)="remove(b)">Delete</button>
                  </td>
                </tr>
              }
            </tbody></table></div>
        }
      }
    }
  `,
})
export class AdminBrands implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly brands = signal<BrandAdmin[]>([]);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly message = signal('');
  protected readonly busy = signal(false);
  /** undefined = form closed, null = adding a new brand, otherwise the brand being edited. */
  protected readonly editing = signal<BrandAdmin | null | undefined>(undefined);
  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required, notBlank, Validators.maxLength(100)] }),
    sortOrder: new FormControl(0, { nonNullable: true }),
    isActive: new FormControl(true, { nonNullable: true }),
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.brands().subscribe({
      next: b => { this.brands.set(b); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected startNew(): void { this.message.set(''); this.form.reset({ name: '', sortOrder: this.brands().length + 1, isActive: true }); this.editing.set(null); }
  protected edit(b: BrandAdmin): void { this.message.set(''); this.form.reset({ name: b.name, sortOrder: b.sortOrder, isActive: b.isActive }); this.editing.set(b); }
  protected cancel(): void { this.editing.set(undefined); }

  protected save(): void {
    this.message.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    this.api.saveBrand(this.editing()?.id ?? null, this.form.getRawValue()).subscribe({
      next: () => { this.busy.set(false); this.editing.set(undefined); this.load(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected remove(b: BrandAdmin): void {
    if (!confirm(`Delete the brand "${b.name}"? This cannot be undone.`)) return;
    this.message.set('');
    this.api.deleteBrand(b.id).subscribe({ next: () => this.load(), error: e => this.message.set(friendlyError(e)) });
  }
}
