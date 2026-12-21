import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { AdminManagementApi } from './admin-management-api';
import { BrandVisibility, ImportApply, StarterPreview } from './management.models';

/**
 * A one-time head start: a built-in list of popular phones (India) with ESTIMATED base prices, so the owner does not type hundreds of rows.
 * Everything is added HIDDEN from customers. The owner reviews/edits the prices (Excel export/import or the Phones and prices screens),
 * then shows each brand to customers with one click. Phones already in the catalogue are never touched.
 */
@Component({
  selector: 'app-admin-starter',
  imports: [FormsModule, InrPipe],
  template: `
    <section class="card">
      <h2>1. Start with a ready-made list of phones</h2>
      <p>Adds about 500 popular phone versions (Apple, Samsung, Xiaomi, Redmi, Poco, OnePlus, Realme, Oppo, Vivo, iQOO, Google, Nothing, Motorola) so you do not have to type them in.
        The base prices are <strong>rough estimates</strong> worked out from each phone's launch price and age. They are <strong>not market prices</strong>: please check them before you show anything to customers.</p>
      <ul class="small muted">
        <li>Everything is added <strong>hidden</strong>. Customers see nothing until you choose to show a brand (step 3).</li>
        <li>Phones you already have are skipped: your own prices are never changed. You can run this again later to add only the missing phones.</li>
        <li>Very new phones (2026 launches) may be missing: add them by hand or in Excel.</li>
      </ul>
      <label class="field"><span class="field__label">Price level: {{ percent }}% <span class="muted small">(100% = as calculated, lower = more careful, higher = more generous)</span></span>
        <input class="input" type="number" inputmode="numeric" min="50" max="150" step="5" [(ngModel)]="percent" name="percent" /></label>
      <button class="btn btn--secondary" type="button" [disabled]="busy()" (click)="preview()">{{ busy() ? 'Working…' : 'Show me what would be added' }}</button>
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }

      @if (applied(); as a) {
        <div class="banner banner--success" role="status"><strong>Done.</strong> {{ a.created }} phone version(s) added ({{ a.newBrands }} new brand(s), {{ a.newModels }} new model(s)), all hidden.
          Next: check the prices (step 2) and show the brands (step 3).</div>
      }

      @if (pv(); as p) {
        <h3>Preview: nothing has been added yet</h3>
        <p><strong>{{ p.summary.created }}</strong> phone version(s) would be added ({{ p.summary.newBrands }} new brand(s), {{ p.summary.newModels }} new model(s)).
          @if (p.alreadyInCatalogue > 0) { {{ p.alreadyInCatalogue }} are already in your catalogue and will not be touched. }</p>
        @if (p.summary.errors > 0) { <div class="banner banner--error">The built-in list has a problem. Nothing can be added. Please tell the developer.</div> }
        @if (p.summary.created > 0) {
          <div class="table-wrap"><table class="list stack">
            <thead><tr><th>Brand</th><th>Versions</th><th>Cheapest</th><th>Dearest</th></tr></thead>
            <tbody>
              @for (b of byBrand(); track b.brand) {
                <tr><td data-label="Brand">{{ b.brand }}</td><td data-label="Versions">{{ b.count }}</td><td data-label="Cheapest">{{ b.min | inr }}</td><td data-label="Dearest">{{ b.max | inr }}</td></tr>
              }
            </tbody></table></div>
          <p class="muted small">A few examples:</p>
          <ul class="small">@for (r of samples(); track r.rowNumber) { <li>{{ r.brand }} {{ r.model }} {{ r.ramGb }}/{{ r.storageGb }} GB → {{ r.newValue | inr }}</li> }</ul>
          <button class="btn btn--primary btn--lg" type="button" [disabled]="busy()" (click)="apply()">Add {{ p.summary.created }} phone version(s), hidden from customers</button>
        } @else if (p.summary.errors === 0) { <div class="banner banner--info">Everything in the starter list is already in your catalogue.</div> }
      }
    </section>

    <section class="card">
      <h2>2. Check the prices</h2>
      <p>Click <strong>Export current prices</strong> below, fix any price in Excel, and upload the file again (your changes are previewed first and every change is recorded in the Pricing change history).
        You can also change one price at a time under <em>Phones and prices</em>. A price of 0 means "not buying online yet".</p>
    </section>

    <section class="card">
      <h2>3. Show phones to customers</h2>
      <p class="muted">When a brand's prices look right, click <strong>Show all</strong>. Versions with no price (0) stay hidden. You can hide a brand again at any time.</p>
      @if (vis().length === 0) { <p class="muted">There are no phones yet.</p> }
      @else {
        <div class="table-wrap"><table class="list stack">
          <thead><tr><th>Brand</th><th>Models</th><th>Shown</th><th>Hidden</th><th></th></tr></thead>
          <tbody>
            @for (b of vis(); track b.brandId) {
              <tr>
                <td data-label="Brand">{{ b.brand }}</td>
                <td data-label="Models">{{ b.models }}</td>
                <td data-label="Shown">{{ b.visible }} of {{ b.variants }}</td>
                <td data-label="Hidden">{{ b.hidden }}@if (b.hiddenWithoutPrice > 0) { <small>{{ b.hiddenWithoutPrice }} have no price</small> }</td>
                <td><div class="actions">
                  <button class="btn btn--secondary btn--sm" type="button" [disabled]="busy() || b.hidden === b.hiddenWithoutPrice" (click)="show(b, true)">Show all</button>
                  <button class="btn btn--secondary btn--sm" type="button" [disabled]="busy() || b.visible === 0" (click)="show(b, false)">Hide all</button>
                </div></td>
              </tr>
            }
          </tbody></table></div>
      }
      @if (visError()) { <div class="banner banner--error" role="alert">{{ visError() }}</div> }
    </section>
  `,
})
export class AdminStarter implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected percent = 100;
  protected readonly pv = signal<StarterPreview | null>(null);
  protected readonly applied = signal<ImportApply | null>(null);
  protected readonly vis = signal<BrandVisibility[]>([]);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly visError = signal('');

  protected readonly byBrand = computed(() => {
    const m = new Map<string, { brand: string; count: number; min: number; max: number }>();
    for (const r of this.pv()?.rows ?? []) {
      if (r.newValue === null) continue;
      const e = m.get(r.brand) ?? { brand: r.brand, count: 0, min: Infinity, max: 0 };
      e.count++; e.min = Math.min(e.min, r.newValue); e.max = Math.max(e.max, r.newValue); m.set(r.brand, e);
    }
    return [...m.values()];
  });
  protected readonly samples = computed(() => {
    const rows = (this.pv()?.rows ?? []).filter(r => r.newValue !== null);
    const pick = ['iPhone 13', 'iPhone 15 ', 'Galaxy S24 ', 'Redmi Note 13 Pro 5G', 'OnePlus 12', 'Pixel 8 '];
    return pick.map(n => rows.find(r => `${r.model} `.includes(n))).filter((r): r is NonNullable<typeof r> => !!r).slice(0, 6);
  });

  ngOnInit(): void { this.loadVisibility(); }

  private factor(): number | null {
    const p = Number(this.percent);
    if (!Number.isFinite(p) || p < 50 || p > 150) { this.error.set('Enter a price level between 50 and 150.'); return null; }
    return p / 100;
  }

  protected preview(): void {
    this.error.set(''); this.applied.set(null);
    const f = this.factor(); if (f === null) return;
    this.busy.set(true);
    this.api.starterPreview(f).subscribe({ next: r => { this.busy.set(false); this.pv.set(r); }, error: e => { this.busy.set(false); this.error.set(friendlyError(e)); } });
  }

  protected apply(): void {
    const f = this.factor(); if (f === null) return;
    this.busy.set(true); this.error.set('');
    this.api.starterApply(f).subscribe({
      next: r => { this.busy.set(false); this.applied.set(r); this.pv.set(null); this.loadVisibility(); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }

  private loadVisibility(): void { this.api.visibility().subscribe({ next: v => this.vis.set(v), error: e => this.visError.set(friendlyError(e)) }); }

  protected show(b: BrandVisibility, visible: boolean): void {
    this.busy.set(true); this.visError.set('');
    this.api.setVisibility(b.brandId, visible).subscribe({ next: v => { this.busy.set(false); this.vis.set(v); }, error: e => { this.busy.set(false); this.visError.set(friendlyError(e)); } });
  }
}
