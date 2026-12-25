import { Component, inject, signal } from '@angular/core';
import { friendlyError } from '../core/api.service';
import { InrPipe } from '../shared/inr.pipe';
import { AdminManagementApi } from './admin-management-api';
import { AdminApiImport } from './admin-api-import';
import { AdminStarter } from './admin-starter';
import { saveBlob } from './download';
import { ImportAction, ImportApply, ImportPreview } from './management.models';

const ACTION_TEXT: Record<ImportAction, string> = {
  Create: 'New', UpdatePrice: 'Price change', UpdateOther: 'Visibility change', Unchanged: 'No change', Error: 'Problem',
};

/** Add or update many phones and prices from an Excel/CSV sheet: download template, upload, review, apply. */
@Component({
  selector: 'app-admin-import',
  imports: [InrPipe, AdminStarter, AdminApiImport],
  template: `
    <h1>Phones: starter list, prices and publishing</h1>
    <app-admin-starter />
    <app-admin-api-import />

    <h2>Import / export prices (Excel)</h2>
    <p class="muted">Add many phones and base prices at once. 1) Download the template or export your current prices. 2) Edit it in Excel. 3) Upload it here and check the preview. 4) Click Apply.
      Columns: Brand, Model, RAM (GB), Storage (GB), Base buyback value, and optionally Release year and Active (Yes/No).</p>
    <div class="actions">
      <button class="btn btn--secondary" type="button" (click)="download('template')">Download empty template</button>
      <button class="btn btn--secondary" type="button" (click)="download('export')">Export current prices</button>
    </div>

    <div class="card">
      <h3>Upload your file (.xlsx or .csv)</h3>
      <input type="file" accept=".xlsx,.csv" (change)="choose($any($event.target))" />
      @if (busy()) { <p class="muted">Working…</p> }
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
    </div>

    @if (applied(); as a) {
      <div class="banner banner--success" role="status"><strong>Import finished.</strong>
        {{ a.created }} added, {{ a.updated }} updated, {{ a.unchanged }} unchanged ({{ a.newBrands }} new brand(s), {{ a.newModels }} new model(s)). Every price change is in the Pricing change history.</div>
    }

    @if (preview(); as p) {
      @for (e of p.fileErrors; track e) { <div class="banner banner--error" role="alert">{{ e }}</div> }
      @if (p.rows.length) {
        <h3>Preview: nothing has been changed yet</h3>
        <p><strong>{{ p.summary.created }}</strong> new · <strong>{{ p.summary.updated }}</strong> changes · {{ p.summary.unchanged }} unchanged ·
          <strong [class.err]="p.summary.errors">{{ p.summary.errors }}</strong> with problems · new brands: {{ p.summary.newBrands }}, new models: {{ p.summary.newModels }}</p>
        <div class="table-wrap"><table class="list">
          <thead><tr><th>Row</th><th>Phone</th><th>RAM / storage</th><th>Price</th><th>What will happen</th></tr></thead>
          <tbody>
            @for (r of p.rows; track r.rowNumber) {
              <tr [class.off]="r.action === 'Unchanged'">
                <td>{{ r.rowNumber }}</td><td>{{ r.brand }} {{ r.model }}</td><td>{{ r.ramGb ?? '?' }} GB / {{ r.storageGb ?? '?' }} GB</td>
                <td>@if (r.oldValue !== null && r.oldValue !== r.newValue) { <s>{{ r.oldValue | inr }}</s> → } {{ r.newValue | inr }}</td>
                <td><span [class]="r.action === 'Error' ? 'badge badge--bad' : r.action === 'Unchanged' ? 'badge' : 'badge badge--progress'">{{ text(r.action) }}</span>
                  @for (m of r.messages; track m) { <small class="err">{{ m }}</small> }</td>
              </tr>
            }
          </tbody></table></div>
        @if (p.summary.errors > 0) { <div class="banner banner--warn">Fix the rows with problems in your file and upload it again. Nothing is imported while any row has a problem.</div> }
        @else if (p.summary.created + p.summary.updated === 0) { <div class="banner banner--info">Everything in this file is already up to date.</div> }
        @else { <button class="btn btn--primary btn--lg" type="button" (click)="apply()" [disabled]="busy()">Apply {{ p.summary.created + p.summary.updated }} change(s)</button> }
      }
    }
  `,
})
export class AdminImport {
  private readonly api = inject(AdminManagementApi);
  protected readonly preview = signal<ImportPreview | null>(null);
  protected readonly applied = signal<ImportApply | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  private file: File | null = null;

  protected text(a: ImportAction): string { return ACTION_TEXT[a]; }

  protected download(kind: 'template' | 'export'): void {
    const call = kind === 'template' ? this.api.importTemplate() : this.api.importExport();
    call.subscribe({ next: b => saveBlob(b, kind === 'template' ? 'buyback-price-template.xlsx' : 'buyback-prices.xlsx'), error: e => this.error.set(friendlyError(e)) });
  }

  protected choose(input: HTMLInputElement): void {
    this.file = input.files?.[0] ?? null; input.value = '';
    this.preview.set(null); this.applied.set(null); this.error.set('');
    if (!this.file) return;
    this.busy.set(true);
    this.api.importPreview(this.file).subscribe({
      next: p => { this.busy.set(false); this.preview.set(p); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }

  protected apply(): void {
    if (!this.file) return;
    this.busy.set(true); this.error.set('');
    this.api.importApply(this.file).subscribe({
      next: a => { this.busy.set(false); this.applied.set(a); this.preview.set(null); this.file = null; },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }
}
