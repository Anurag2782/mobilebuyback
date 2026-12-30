import { Component, OnInit, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { Variant } from '../core/api.models';
import { SellFlow } from '../core/sell-flow';
import { StateView } from '../shared/state-view';
import { Stepper } from '../shared/stepper';
import { CatalogPicture } from '../shared/catalog-picture';
import { PictureMode } from '../core/picture-mode';

@Component({
  selector: 'app-variant-select',
  imports: [Stepper, StateView, RouterLink, CatalogPicture],
  template: `
    <div class="container page">
      <app-stepper [current]="1" />
      @if (flow.device(); as d) { <a [routerLink]="['/sell/brand', d.brandId]" class="back">← Change model</a> }
      <div class="pagehead"><span class="pill">{{ flow.device()?.brandName }}</span><span class="pill">{{ flow.device()?.name }}</span></div>
      @if (pictures() !== 'None' && flow.device(); as d) { <app-catalog-picture kind="device" [name]="d.name" [url]="d.imageUrl" /> }
      <h1>Choose RAM and storage</h1>
      <p class="muted">Check Settings → About phone if you are not sure.</p>
      @switch (status()) {
        @case ('loading') { <app-state-view kind="loading" message="Loading versions…" /> }
        @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
        @default {
          @if (variants().length === 0) {
            <app-state-view kind="empty" message="No versions are available for this phone right now." />
          } @else {
            <div class="grid">
              @for (v of variants(); track v.id) {
                <button type="button" class="card choice" (click)="choose(v)">{{ v.label }}</button>
              }
            </div>
          }
        }
      }
    </div>
  `,
})
export class VariantSelect implements OnInit {
  readonly id = input.required<string>();            // device id from the URL
  protected readonly flow = inject(SellFlow);
  private readonly api = inject(ApiService);
  protected readonly pictures = inject(PictureMode).mode;
  private readonly router = inject(Router);
  protected readonly variants = signal<Variant[]>([]);
  protected readonly status = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');

  ngOnInit(): void { this.load(); }

  load(): void {
    this.status.set('loading');
    this.api.variants(Number(this.id())).subscribe({
      next: v => { this.variants.set(v); this.status.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.status.set('error'); },
    });
  }

  choose(v: Variant): void {
    this.flow.variant.set(v);
    this.flow.optionIds.set(null);
    this.flow.quote.set(null);
    this.router.navigate(['/sell/condition']);
  }
}
