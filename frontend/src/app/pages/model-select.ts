import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiService, friendlyError } from '../core/api.service';
import { Device } from '../core/api.models';
import { SellFlow } from '../core/sell-flow';
import { StateView } from '../shared/state-view';
import { Stepper } from '../shared/stepper';
import { Icon } from '../shared/icon';
import { CatalogPicture } from '../shared/catalog-picture';
import { PictureMode } from '../core/picture-mode';

@Component({
  selector: 'app-model-select',
  imports: [Stepper, StateView, RouterLink, Icon, CatalogPicture],
  template: `
    <div class="container page">
      <app-stepper [current]="1" />
      <a routerLink="/sell" class="back">← Change brand</a>
      <h1>Which model?</h1>
      @switch (status()) {
        @case ('loading') { <app-state-view kind="loading" message="Loading models…" /> }
        @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
        @default {
          @if (devices().length === 0) {
            <app-state-view kind="empty" message="No models are available for this brand right now." />
          } @else {
            @if (devices().length > 8) {
              <label class="field"><span class="field__label">Search models</span>
                <input class="input" type="search" placeholder="e.g. iPhone 13" [value]="filter()" (input)="filter.set($any($event.target).value)" />
              </label>
            }
            <div class="grid">
              @for (d of visible(); track d.id) {
                <button type="button" class="card choice" (click)="choose(d)">
                  @if (pictures() === 'None') { <span class="avatar"><app-icon name="phone" [size]="24" /></span> }
                  @else { <app-catalog-picture kind="device" [name]="d.name" [url]="d.imageUrl" /> }
                  <strong>{{ d.name }}</strong>
                  @if (d.releaseYear) { <small>{{ d.releaseYear }}</small> }
                </button>
              } @empty { <p class="muted">No model matches your search.</p> }
            </div>
          }
        }
      }
    </div>
  `,
})
export class ModelSelect implements OnInit {
  readonly id = input.required<string>();            // brand id from the URL
  private readonly api = inject(ApiService);
  protected readonly pictures = inject(PictureMode).mode;
  private readonly flow = inject(SellFlow);
  private readonly router = inject(Router);
  protected readonly devices = signal<Device[]>([]);
  protected readonly status = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly filter = signal('');
  protected readonly visible = computed(() => {
    const f = this.filter().trim().toLowerCase();
    return f ? this.devices().filter(d => d.name.toLowerCase().includes(f)) : this.devices();
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.status.set('loading');
    this.api.devices(Number(this.id())).subscribe({
      next: d => { this.devices.set(d); this.status.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.status.set('error'); },
    });
  }

  choose(d: Device): void { this.flow.chooseDevice(d); this.router.navigate(['/sell/model', d.id]); }
}
