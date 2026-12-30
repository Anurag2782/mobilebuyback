import { Component, OnInit, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { Brand } from '../core/api.models';
import { SellFlow } from '../core/sell-flow';
import { StateView } from '../shared/state-view';
import { Stepper } from '../shared/stepper';
import { CatalogPicture } from '../shared/catalog-picture';
import { PictureMode } from '../core/picture-mode';

@Component({
  selector: 'app-brand-select',
  imports: [Stepper, StateView, CatalogPicture],
  template: `
    <div class="container page">
      <app-stepper [current]="1" />
      <h1>Which brand is your phone?</h1>
      @switch (status()) {
        @case ('loading') { <app-state-view kind="loading" message="Loading brands…" /> }
        @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
        @default {
          @if (brands().length === 0) {
            <app-state-view kind="empty" message="No brands are available right now. Please check back soon or contact the store." />
          } @else {
            <div class="grid">
              @for (b of brands(); track b.id) {
                <button type="button" class="card choice" (click)="choose(b)">@if (pictures() === 'None') { <span class="avatar">{{ b.name.charAt(0) }}</span> }
                  @else { <app-catalog-picture kind="brand" [name]="b.name" [url]="b.imageUrl" /> }
                  {{ b.name }}</button>
              }
            </div>
          }
        }
      }
    </div>
  `,
})
export class BrandSelect implements OnInit {
  private readonly api = inject(ApiService);
  protected readonly pictures = inject(PictureMode).mode;
  private readonly flow = inject(SellFlow);
  private readonly router = inject(Router);
  protected readonly brands = signal<Brand[]>([]);
  protected readonly status = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');

  ngOnInit(): void { this.flow.reset(); this.load(); }

  load(): void {
    this.status.set('loading');
    this.api.brands().subscribe({
      next: b => { this.brands.set(b); this.status.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.status.set('error'); },
    });
  }

  choose(b: Brand): void { this.flow.brand.set(b); this.router.navigate(['/sell/brand', b.id]); }
}
