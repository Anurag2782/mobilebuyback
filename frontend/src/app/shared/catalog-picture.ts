import { Component, computed, input, linkedSignal } from '@angular/core';

/** A brand or model picture: the owner's upload when there is one, otherwise the built-in artwork. */
@Component({
  selector: 'app-catalog-picture',
  template: `
    @if (src(); as s) { <img class="catpic__photo" [src]="s" alt="" loading="lazy" (error)="failed.set(true)" /> }
    @else if (kind() === 'brand') { <span class="catpic__brand" aria-hidden="true">{{ name().charAt(0) }}</span> }
    @else { <img class="catpic__art" src="/catalog/phone.svg" alt="" loading="lazy" /> }
  `,
  host: { class: 'catpic' },
})
export class CatalogPicture {
  readonly kind = input.required<'brand' | 'device'>();
  readonly name = input('');
  readonly url = input<string | null>(null);
  protected readonly failed = linkedSignal({ source: this.url, computation: () => false });
  protected readonly src = computed(() => (this.failed() ? null : this.url()));
}
