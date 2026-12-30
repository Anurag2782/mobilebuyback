import { HttpClient } from '@angular/common/http';
import { Component, inject, input, linkedSignal, output, signal } from '@angular/core';
import { friendlyError } from '../core/api.service';
import { ArrivalCode } from './arrival-code';

/** "Reached customer's location", then the phone's IMEI (typed or scanned) and, if switched on, the arrival code. */
@Component({
  selector: 'app-agent-arrival',
  imports: [ArrivalCode],
  template: `
    @if (!isHere()) {
      <button type="button" class="btn btn--primary btn--lg btn--block" [disabled]="busy()" (click)="reached()">Reached Customer's Location</button>
    } @else {
      <app-arrival-code [pickupId]="pickupId()" />
      <label class="field"><span class="field__label">IMEI number <span class="muted">(dial *#06# on the phone)</span></span>
        <input class="input" inputmode="numeric" maxlength="20" [value]="imei()" (input)="imei.set($any($event.target).value)" /></label>
      <div class="actions">
        <button type="button" class="btn btn--secondary" [disabled]="busy()" (click)="save()">Save IMEI</button>
        @if (canScan) {
          <label class="btn btn--secondary">Scan barcode<input class="sr-only" type="file" accept="image/*" capture="environment" (change)="scan($any($event.target))" /></label>
        }
      </div>
    }
    @if (message()) { <p class="small" role="status">{{ message() }}</p> }
  `,
})
export class AgentArrival {
  readonly pickupId = input.required<number>();
  readonly arrived = input(false);
  readonly reachedNow = output<void>();
  private readonly http = inject(HttpClient);
  protected readonly isHere = linkedSignal(() => this.arrived());
  protected readonly busy = signal(false);
  protected readonly imei = signal('');
  protected readonly message = signal('');
  protected readonly canScan = 'BarcodeDetector' in globalThis;

  private url(part: string): string { return `/api/agent/pickups/${this.pickupId()}/${part}`; }

  protected reached(): void {
    this.busy.set(true); this.message.set('');
    this.http.post(this.url('arrived'), {}).subscribe({
      next: () => { this.busy.set(false); this.isHere.set(true); this.reachedNow.emit(); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected save(): void {
    this.busy.set(true); this.message.set('');
    this.http.put<{ imei: string }>(this.url('imei'), { imei: this.imei() }).subscribe({
      next: r => { this.busy.set(false); this.imei.set(r.imei); this.message.set('IMEI saved.'); },
      error: e => { this.busy.set(false); this.message.set(friendlyError(e)); },
    });
  }

  protected async scan(input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    try {
      const Detector = (globalThis as any).BarcodeDetector;
      const codes = await new Detector().detect(await createImageBitmap(file));
      const found = codes.map((c: { rawValue: string }) => c.rawValue.replace(/\D/g, '')).find((v: string) => v.length === 15);
      if (found) { this.imei.set(found); this.save(); }
      else this.message.set('No IMEI barcode found. Please type the number.');
    } catch {
      this.message.set('Scanning did not work on this phone. Please type the number.');
    }
  }
}
