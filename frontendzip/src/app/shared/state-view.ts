import { Component, input, output } from '@angular/core';

/** Reusable loading / error / empty message block. */
@Component({
  selector: 'app-state-view',
  template: `
    @switch (kind()) {
      @case ('loading') {
        <div class="state" role="status" aria-live="polite"><div><span class="spinner" aria-hidden="true"></span> {{ message() || 'Loading…' }}</div><div class="skel" aria-hidden="true"><span></span><span></span><span></span></div></div>
      }
      @case ('error') {
        <div class="state state--error" role="alert">
          <p>{{ message() || 'Something went wrong.' }}</p>
          <button type="button" class="btn btn--secondary" (click)="retry.emit()">Try again</button>
        </div>
      }
      @case ('empty') {
        <div class="state">{{ message() || 'Nothing to show yet.' }}</div>
      }
    }
  `,
})
export class StateView {
  readonly kind = input.required<'loading' | 'error' | 'empty'>();
  readonly message = input<string>('');
  readonly retry = output<void>();
}
