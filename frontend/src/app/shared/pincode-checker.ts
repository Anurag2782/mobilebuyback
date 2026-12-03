import { Component, inject, output, signal } from '@angular/core';
import { ApiService, friendlyError } from '../core/api.service';
import { PincodeCheck } from '../core/api.models';

/** "Do you serve my area?" - the customer types a 6-digit pincode and gets an instant answer. */
@Component({
  selector: 'app-pincode-checker',
  template: `
    <div class="pincode">
      <label class="field__label" for="pin">Check home pickup in your area</label>
      <div class="pincode__row">
        <input id="pin" class="input" inputmode="numeric" maxlength="6" placeholder="Enter 6-digit pincode" autocomplete="postal-code"
               [value]="pin()" (input)="onInput($any($event.target).value)" (keyup.enter)="check()" />
        <button type="button" class="btn btn--secondary" (click)="check()" [disabled]="busy()">{{ busy() ? 'Checking…' : 'Check' }}</button>
      </div>
      @if (result(); as r) {
        <p [class]="r.serviceable ? 'pincode__msg pincode__msg--yes' : 'pincode__msg pincode__msg--no'" role="status">{{ r.message }}</p>
      }
      @if (error()) { <p class="field__error" role="alert">{{ error() }}</p> }
    </div>
  `,
})
export class PincodeChecker {
  private readonly api = inject(ApiService);
  readonly checked = output<PincodeCheck>();
  protected readonly pin = signal('');
  protected readonly result = signal<PincodeCheck | null>(null);
  protected readonly error = signal('');
  protected readonly busy = signal(false);

  protected onInput(v: string): void { this.pin.set(v.replace(/\D/g, '').slice(0, 6)); this.result.set(null); this.error.set(''); }

  protected check(): void {
    this.error.set('');
    if (!/^[1-9]\d{5}$/.test(this.pin())) { this.error.set('Enter a valid 6-digit pincode.'); return; }
    this.busy.set(true);
    this.api.checkPincode(this.pin()).subscribe({
      next: r => { this.busy.set(false); this.result.set(r); this.checked.emit(r); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }
}
