import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { AdminManagementApi } from './admin-management-api';
import { ApiCataloguePreview, ImportApply } from './management.models';

/** Find phones through a free phone-data service (FonoAPI). Same rules as the starter list: preview first, new phones only, all hidden. */
@Component({
  selector: 'app-admin-api-import',
  imports: [FormsModule, InrPipe],
  template: `
    <section class="card">
      <h2>Find more phones online</h2>
      <p>Type the names of phones you want. We look them up (with release dates, storage sizes and launch prices) in a free phone-data service and work out <strong>rough</strong> buyback prices.
        Nothing is shown to customers: new phones are added <strong>hidden</strong>, and phones you already have are never changed.</p>
      <label class="field"><span class="field__label">Phone names <span class="muted small">(separate with commas, up to 10)</span></span>
        <input class="input" [(ngModel)]="brandText" name="brands" placeholder="Galaxy S25, iPhone 16, Redmi Note 14" /></label>
      <label class="field"><span class="field__label">Price level: {{ percent }}% <span class="muted small">(100% = as calculated)</span></span>
        <input class="input" type="number" inputmode="numeric" min="50" max="150" step="5" [(ngModel)]="percent" name="apiPercent" /></label>
      <button class="btn btn--secondary" type="button" [disabled]="busy()" (click)="preview()">{{ busy() ? 'Looking up… this can take a minute' : 'Look up and show me what would be added' }}</button>
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }

      @if (applied(); as a) {
        <div class="banner banner--success" role="status"><strong>Done.</strong> {{ a.created }} phone version(s) added ({{ a.newBrands }} new brand(s), {{ a.newModels }} new model(s)), all hidden.
          Check the prices, then show the brand under “Show phones to customers” above.</div>
      }

      @if (pv(); as p) {
        <h3>Preview: nothing has been added yet</h3>
        <p><strong>{{ p.preview.summary.created }}</strong> phone version(s) would be added.
          @if (p.preview.alreadyInCatalogue > 0) { {{ p.preview.alreadyInCatalogue }} are already in your catalogue and will not be touched. }
          @if (p.notImported.length > 0) { {{ p.notImported.length }} phone(s) could not be used. }</p>
        @if (p.preview.summary.errors > 0) { <div class="banner banner--error">Some rows have problems, so nothing can be added. Try different phone names.</div> }
        @if (samples().length) {
          <p class="muted small">A few examples to check against what you know:</p>
          <ul class="small">@for (r of samples(); track r.rowNumber) { <li>{{ r.brand }} {{ r.model }} {{ r.ramGb }}/{{ r.storageGb }} GB → @if (r.newValue) { {{ r.newValue | inr }} } @else { <strong>price needed</strong> }</li> }</ul>
        }
        @if (needPrice() > 0) { <div class="banner banner--info">{{ needPrice() }} phone version(s) have no launch price in the service. They will be added <strong>hidden with price 0</strong>: open “Versions and base prices”, type the price, and they can then be shown.</div> }
        @if (p.notImported.length > 0) {
          <details class="small"><summary>Phones left out</summary>
            <ul>@for (n of p.notImported.slice(0, 50); track n) { <li>{{ n }}</li> }</ul></details>
        }
        @if (p.preview.summary.created > 0 && p.preview.summary.errors === 0) {
          <button class="btn btn--primary btn--lg" type="button" [disabled]="busy()" (click)="apply()">Add {{ p.preview.summary.created }} phone version(s), hidden from customers</button>
        }
      }
    </section>
  `,
})
export class AdminApiImport {
  private readonly api = inject(AdminManagementApi);
  protected brandText = '';
  protected percent = 100;
  protected readonly pv = signal<ApiCataloguePreview | null>(null);
  protected readonly applied = signal<ImportApply | null>(null);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly samples = computed(() => (this.pv()?.preview.rows ?? []).filter(r => r.newValue !== null).slice(0, 6));
  protected readonly needPrice = computed(() => (this.pv()?.preview.rows ?? []).filter(r => r.newValue === 0).length);

  private input(): { brands: string[]; priceFactor: number } | null {
    const brands = this.brandText.split(',').map(b => b.trim()).filter(Boolean);
    const p = Number(this.percent);
    if (brands.length === 0 || brands.length > 10) { this.error.set('Type between 1 and 10 phone names.'); return null; }
    if (!Number.isFinite(p) || p < 50 || p > 150) { this.error.set('Enter a price level between 50 and 150.'); return null; }
    return { brands, priceFactor: p / 100 };
  }

  protected preview(): void {
    this.error.set(''); this.applied.set(null);
    const body = this.input(); if (!body) return;
    this.busy.set(true);
    this.api.apiCataloguePreview(body).subscribe({ next: r => { this.busy.set(false); this.pv.set(r); }, error: e => { this.busy.set(false); this.error.set(friendlyError(e)); } });
  }

  protected apply(): void {
    const body = this.input(); if (!body) return;
    this.busy.set(true); this.error.set('');
    this.api.apiCatalogueApply(body).subscribe({ next: r => { this.busy.set(false); this.applied.set(r); this.pv.set(null); }, error: e => { this.busy.set(false); this.error.set(friendlyError(e)); } });
  }
}
