import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { SellFlow } from '../core/sell-flow';
import { MAX_PHOTOS, validatePhotos } from '../core/validators';
import { Icon } from './icon';

@Component({
  selector: 'app-photo-picker',
  imports: [Icon],
  template: `
    <div class="field">
      <span class="field__label">Photos of the phone <span class="muted">(front and back required · up to {{ max }} · JPG, PNG or WebP · 5 MB each)</span></span>
      <label class="dropzone" for="photos"><app-icon name="camera" [size]="30" /><strong>Add photos</strong><span class="muted small">Front, back and any damage</span></label>
      <input id="photos" class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" multiple (change)="add($any($event.target))" />
      @if (previews().length) {
        <div class="photos">
          @for (p of previews(); track $index) {
            <figure class="photo">
              @if (p.url) { <img [src]="p.url" [alt]="'Preview of ' + p.name" /> }
              <button type="button" class="photo__x" (click)="remove($index)" [attr.aria-label]="'Remove ' + p.name"><app-icon name="close" [size]="14" /></button>
              <figcaption>{{ p.name }}</figcaption>
            </figure>
          }
        </div>
      }
      @for (e of errors(); track e) { <span class="field__error" role="alert">{{ e }}</span> }
    </div>
  `,
})
export class PhotoPicker {
  private readonly flow = inject(SellFlow);
  protected readonly max = MAX_PHOTOS;
  protected readonly errors = computed(() => validatePhotos(this.flow.photos()));
  protected readonly previews = signal<{ name: string; url: string }[]>([]);

  constructor() {
    this.previews.set(this.flow.photos().map(f => this.preview(f)));
    inject(DestroyRef).onDestroy(() => this.previews().forEach(p => p.url && URL.revokeObjectURL(p.url)));
  }
  private preview(f: File): { name: string; url: string } {
    return { name: f.name, url: f.type.startsWith('image/') && typeof URL.createObjectURL === 'function' ? URL.createObjectURL(f) : '' };
  }
  protected add(input: HTMLInputElement): void {
    const added = Array.from(input.files ?? []);
    this.flow.photos.update(l => [...l, ...added]);
    this.previews.update(l => [...l, ...added.map(f => this.preview(f))]);
    input.value = '';
  }
  protected remove(i: number): void {
    const p = this.previews()[i];
    if (p?.url) URL.revokeObjectURL(p.url);
    this.flow.photos.update(l => l.filter((_, x) => x !== i));
    this.previews.update(l => l.filter((_, x) => x !== i));
  }
}
