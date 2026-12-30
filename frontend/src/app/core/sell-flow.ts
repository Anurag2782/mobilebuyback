import { Injectable, signal } from '@angular/core';
import { Brand, Device, Question, Quote, Submission, Variant } from './api.models';

/** Holds the customer's progress between pages. Cleared when they start over. */
@Injectable({ providedIn: 'root' })
export class SellFlow {
  readonly brand = signal<Brand | null>(null);
  readonly device = signal<Device | null>(null);
  readonly variant = signal<Variant | null>(null);
  readonly questions = signal<Question[] | null>(null);
  readonly optionIds = signal<number[] | null>(null);
  /** Photos of the phone, added before the estimate and sent with the request. */
  readonly photos = signal<File[]>([]);
  readonly quote = signal<Quote | null>(null);
  readonly submission = signal<Submission | null>(null);
  /** The mobile number just used, so "Track my request" can be pre-filled. */
  readonly contactMobile = signal('');

  /** Changing the phone invalidates everything chosen after it. */
  chooseDevice(device: Device): void {
    this.device.set(device);
    this.variant.set(null);
    this.optionIds.set(null);
    this.quote.set(null);
    this.submission.set(null);
    this.photos.set([]);
  }

  reset(): void {
    this.brand.set(null); this.device.set(null); this.variant.set(null);
    this.optionIds.set(null); this.quote.set(null); this.submission.set(null); this.contactMobile.set(''); this.photos.set([]);
    // questions are kept: they rarely change and saving a request makes the next one faster
  }
}
