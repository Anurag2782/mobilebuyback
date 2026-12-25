import { Component, computed, input, model } from '@angular/core';

/** Previous / Next controls for a long table. Shows nothing when everything fits on one page. */
@Component({
  selector: 'app-pager',
  template: `
    @if (total() > size()) {
      <nav class="pager" aria-label="Pages">
        <button class="btn btn--secondary btn--sm" type="button" [disabled]="page() <= 1" (click)="page.set(page() - 1)">Previous</button>
        <span>{{ from() }}–{{ to() }} of {{ total() }}</span>
        <button class="btn btn--secondary btn--sm" type="button" [disabled]="page() >= pages()" (click)="page.set(page() + 1)">Next</button>
      </nav>
    }
  `,
})
export class Pager {
  readonly total = input.required<number>();
  readonly size = input(25);
  readonly page = model(1);
  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.total() / this.size())));
  protected readonly from = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.size() + 1));
  protected readonly to = computed(() => Math.min(this.total(), this.page() * this.size()));
}
