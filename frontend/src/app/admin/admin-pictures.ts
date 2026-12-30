import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { CatalogueImageMode } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { CatalogPicture } from '../shared/catalog-picture';
import { Pager } from '../shared/pager';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { BrandAdmin, DeviceAdmin } from './management.models';
import { preparePicture } from './prepare-picture';

interface Row { id: number; name: string; detail: string; imageUrl: string | null; }

@Component({
  selector: 'app-admin-pictures',
  imports: [CatalogPicture, Pager, StateView],
  template: `
    <h2>Pictures</h2>
    @if (message()) { <div class="banner banner--error" role="alert">{{ message() }}</div> }
    <fieldset class="card question">
      <legend>What customers see next to brands and models</legend>
      @for (o of options; track o.value) {
        <label class="option"><input type="radio" name="mode" [checked]="mode() === o.value" [disabled]="mode() === null || busy()" (change)="saveMode(o.value)" />
          <span><strong>{{ o.label }}</strong><br /><span class="muted small">{{ o.help }}</span></span></label>
      }
    </fieldset>

    <h3>Upload pictures</h3>
    <p class="muted">You can add pictures at any time. Customers see them only when “My uploaded pictures” is chosen. JPG, PNG or WebP, up to 2 MB.</p>
    <div class="actions">
      <button type="button" class="btn btn--sm" [class.btn--primary]="kind() === 'brands'" [class.btn--secondary]="kind() !== 'brands'" (click)="show('brands')">Brands</button>
      <button type="button" class="btn btn--sm" [class.btn--primary]="kind() === 'devices'" [class.btn--secondary]="kind() !== 'devices'" (click)="show('devices')">Models</button>
    </div>
    <label class="field"><span class="field__label">Search</span>
      <input class="input" type="search" [value]="search()" (input)="setSearch($any($event.target).value)" /></label>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="message()" (retry)="load()" /> }
      @default {
        <ul class="picrows">
          @for (r of rows(); track r.id) {
            <li class="card">
              <app-catalog-picture [kind]="kind() === 'brands' ? 'brand' : 'device'" [name]="r.name" [url]="r.imageUrl" />
              <div class="picrows__name"><strong>{{ r.name }}</strong><span class="muted small">{{ r.detail }}</span></div>
              <label class="btn btn--secondary btn--sm">{{ r.imageUrl ? 'Replace' : 'Upload' }}
                <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" [disabled]="busy()" [attr.aria-label]="'Picture for ' + r.name" (change)="upload(r, $any($event.target))" /></label>
              @if (r.imageUrl) { <button type="button" class="btn btn--danger btn--sm" [disabled]="busy()" (click)="remove(r)">Remove</button> }
            </li>
          } @empty { <li class="muted">Nothing found.</li> }
        </ul>
        <app-pager [total]="total()" [size]="pageSize" [page]="page()" (pageChange)="goTo($event)" />
      }
    }
  `,
})
export class AdminPictures implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly options: { value: CatalogueImageMode; label: string; help: string }[] = [
    { value: 'None', label: 'No pictures', help: 'Letters for brands and a phone icon for models, as before.' },
    { value: 'Static', label: 'Built-in artwork', help: 'A lettered tile for each brand and one phone drawing for every model.' },
    { value: 'Uploaded', label: 'My uploaded pictures', help: 'Your picture where there is one, built-in artwork where there is not.' },
  ];
  protected readonly pageSize = 25;
  protected readonly mode = signal<CatalogueImageMode | null>(null);
  protected readonly kind = signal<'brands' | 'devices'>('brands');
  protected readonly search = signal('');
  protected readonly page = signal(1);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly message = signal('');
  protected readonly busy = signal(false);
  private readonly brands = signal<BrandAdmin[]>([]);
  private readonly devices = signal<DeviceAdmin[]>([]);
  private readonly deviceTotal = signal(0);

  private readonly matches = computed(() => {
    const q = this.search().trim().toLowerCase();
    return this.brands().filter(b => b.name.toLowerCase().includes(q));
  });
  protected readonly total = computed(() => (this.kind() === 'brands' ? this.matches().length : this.deviceTotal()));
  protected readonly rows = computed<Row[]>(() => this.kind() === 'brands'
    ? this.matches().slice((this.page() - 1) * this.pageSize, this.page() * this.pageSize)
      .map(b => ({ id: b.id, name: b.name, detail: `${b.modelCount} models`, imageUrl: b.imageUrl }))
    : this.devices().map(d => ({ id: d.id, name: d.name, detail: d.brandName, imageUrl: d.imageUrl })));

  ngOnInit(): void {
    this.api.siteSettings().subscribe({ next: s => this.mode.set(s.imageMode), error: e => this.message.set(friendlyError(e)) });
    this.load();
  }

  load(): void {
    this.state.set('loading');
    const fail = (e: unknown) => { this.message.set(friendlyError(e)); this.state.set('error'); };
    if (this.kind() === 'brands') {
      this.api.brands().subscribe({ next: b => { this.brands.set(b); this.state.set('ready'); }, error: fail });
    } else {
      this.api.devicesPage({ search: this.search(), page: this.page(), pageSize: this.pageSize })
        .subscribe({ next: r => { this.devices.set(r.items); this.deviceTotal.set(r.totalCount); this.state.set('ready'); }, error: fail });
    }
  }

  protected show(kind: 'brands' | 'devices'): void { this.kind.set(kind); this.search.set(''); this.page.set(1); this.load(); }
  protected goTo(p: number): void { this.page.set(p); if (this.kind() === 'devices') this.load(); }
  private timer: ReturnType<typeof setTimeout> | undefined;
  protected setSearch(v: string): void {
    this.search.set(v);
    this.page.set(1);
    clearTimeout(this.timer);
    if (this.kind() === 'devices') this.timer = setTimeout(() => this.load(), 300);
  }

  protected saveMode(mode: CatalogueImageMode): void {
    const before = this.mode();
    this.mode.set(mode); this.busy.set(true); this.message.set('');
    this.api.saveSiteSettings({ imageMode: mode }).subscribe({
      next: () => this.busy.set(false),
      error: e => { this.busy.set(false); this.mode.set(before); this.message.set(friendlyError(e)); },
    });
  }

  protected async upload(row: Row, input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    this.busy.set(true); this.message.set('');
    const kind = this.kind();
    this.api.setPicture(kind, row.id, await preparePicture(file)).subscribe({
      next: r => this.apply(kind, row.id, r.imageUrl),
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected remove(row: Row): void {
    const kind = this.kind();
    this.busy.set(true); this.message.set('');
    this.api.removePicture(kind, row.id).subscribe({
      next: r => this.apply(kind, row.id, r.imageUrl),
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  private apply(kind: 'brands' | 'devices', id: number, imageUrl: string | null): void {
    this.busy.set(false);
    if (kind === 'brands') this.brands.update(list => list.map(b => (b.id === id ? { ...b, imageUrl } : b)));
    else this.devices.update(list => list.map(d => (d.id === id ? { ...d, imageUrl } : d)));
  }
}
