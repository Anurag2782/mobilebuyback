import { Component, input } from '@angular/core';

/** Progress indicator for the sell flow. `current` is 1-based. */
@Component({
  selector: 'app-stepper',
  template: `
    <ol class="stepper" aria-label="Progress">
      @for (s of steps; track s; let i = $index) {
        <li [class.done]="i + 1 < current()" [class.active]="i + 1 === current()" [attr.aria-current]="i + 1 === current() ? 'step' : null">
          <span class="dot">{{ i + 1 }}</span><span class="label">{{ s }}</span>
        </li>
      }
    </ol>
  `,
})
export class Stepper {
  readonly current = input.required<number>();
  protected readonly steps = ['Phone', 'Condition', 'Estimate', 'Your details'];
}
