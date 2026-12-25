import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { Paged } from './admin.models';
import { PincodeAdmin, PincodeImportResult } from './management.models';

@Component({
  selector: 'app-admin-pincodes',
  imports: [FormsModule, StateView],
  template: `
    <h2>Service area (pincodes)</h2>
    <p class="muted">Customers can book home pickup only in these pincodes. Add them one by one, paste many, or upload an Excel/CSV file (column "Pincode", optional "Area").</p>
    @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }

    <div class="card">
      <h3>Add one</h3>
      <div class="pincode__row">
        <input class="input" placeholder="Pincode" maxlength="6" inputmode="numeric" [(ngModel)]="newPin" name="newPin" />
        <input class="input" placeholder="Area / city (optional)" maxlength="100" [(ngModel)]="newArea" name="newArea" />
        <button class="btn btn--primary" type="button" (click)="addOne()">Add</button>
      </div>
      <h3>Add many</h3>
      <textarea class="input" rows="3" placeholder="Paste pincodes separated by spaces, commas or new lines" [(ngModel)]="bulk" name="bulk"></textarea>
      <div class="actions"><button class="btn btn--secondary" type="button" (click)="addMany()">Add pasted pincodes</button>
        <label class="btn btn--secondary">Upload Excel/CSV<input type="file" accept=".xlsx,.csv" hidden (change)="upload($any($event.target))" /></label></div>
    </div>

    <label class="field"><span class="field__label">Search</span>
      <input class="input" type="search" placeholder="Pincode or area" [ngModel]="search()" (ngModelChange)="onSearch($event)" name="search" /></label>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (result(); as r) {
          @if (r.items.length === 0) { <app-state-view kind="empty" message="No pincodes yet." /> }
          @else {
            <p class="muted">{{ r.totalCount }} pincode(s)</p>
            <div class="table-wrap"><table class="list">
              <thead><tr><th>Pincode</th><th>Area</th><th>Pickup offered</th><th></th></tr></thead>
              <tbody>
                @for (p of r.items; track p.id) {
                  <tr [class.off]="!p.isActive"><td><strong>{{ p.pincode }}</strong></td><td>{{ p.area || '–' }}</td><td>{{ p.isActive ? 'Yes' : 'No' }}</td>
                    <td><div class="actions"><button class="btn btn--secondary btn--sm" type="button" (click)="toggle(p)">{{ p.isActive ? 'Turn off' : 'Turn on' }}</button>
                      <button class="btn btn--danger btn--sm" type="button" (click)="remove(p)">Delete</button></div></td></tr>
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
  `,
})
export class AdminPincodes implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected newPin = ''; protected newArea = ''; protected bulk = '';
  protected readonly search = signal('');
  protected readonly result = signal<Paged<PincodeAdmin> | null>(null);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal(''); protected readonly message = signal(''); protected readonly failed = signal(false);
  private page = 1; private timer: ReturnType<typeof setTimeout> | undefined;

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.pincodes(this.search(), this.page).subscribe({
      next: r => { this.result.set(r); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  protected onSearch(v: string): void { this.search.set(v); this.page = 1; clearTimeout(this.timer); this.timer = setTimeout(() => this.load(), 300); }
  protected go(p: number): void { this.page = p; this.load(); }
  private ok(m: string): void { this.failed.set(false); this.message.set(m); }
  private fail(e: unknown): void { this.failed.set(true); this.message.set(friendlyError(e)); }
  private summary(r: PincodeImportResult): string {
    return `${r.added} added, ${r.reactivated} switched back on, ${r.alreadyPresent} already in the list` + (r.invalid.length ? `, ${r.invalid.length} not valid (${r.invalid.slice(0, 5).join(', ')}${r.invalid.length > 5 ? '…' : ''})` : '') + '.';
  }

  protected addOne(): void {
    this.api.savePincode(null, { pincode: this.newPin, area: this.newArea.trim() || null, isActive: true }).subscribe({
      next: () => { this.ok('Pincode added.'); this.newPin = ''; this.newArea = ''; this.load(); }, error: e => this.fail(e) });
  }
  protected addMany(): void { this.api.bulkPincodes(this.bulk).subscribe({ next: r => { this.ok(this.summary(r)); this.bulk = ''; this.load(); }, error: e => this.fail(e) }); }
  protected upload(input: HTMLInputElement): void {
    const file = input.files?.[0]; input.value = '';
    if (file) this.api.importPincodes(file).subscribe({ next: r => { this.ok(this.summary(r)); this.load(); }, error: e => this.fail(e) });
  }
  protected toggle(p: PincodeAdmin): void { this.api.savePincode(p.id, { pincode: p.pincode, area: p.area, isActive: !p.isActive }).subscribe({ next: () => this.load(), error: e => this.fail(e) }); }
  protected remove(p: PincodeAdmin): void { if (confirm(`Delete pincode ${p.pincode}?`)) this.api.deletePincode(p.id).subscribe({ next: () => this.load(), error: e => this.fail(e) }); }
}
