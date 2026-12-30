import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { CatalogueImageMode, SiteConfig } from './api.models';

/** The owner's choice of pictures. Stays "None" (the plain look) until the server says otherwise. */
@Injectable({ providedIn: 'root' })
export class PictureMode {
  readonly mode = signal<CatalogueImageMode>('None');

  constructor() {
    inject(HttpClient).get<SiteConfig>('/api/site-config').subscribe({
      next: c => this.mode.set(c?.imageMode ?? 'None'),
      error: () => undefined,
    });
  }
}
