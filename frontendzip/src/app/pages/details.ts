import { Component, DestroyRef, inject, signal, computed } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { ApiService, friendlyError, problemOf } from '../core/api.service';
import { PickupOptions, PincodeCheck } from '../core/api.models';
import { SellFlow } from '../core/sell-flow';
import { SubmitPayload } from '../core/api.models';
import { MAX_PHOTOS, emailAddress, indianMobile, validatePhotos } from '../core/validators';
import { InrPipe } from '../shared/inr.pipe';
import { Stepper } from '../shared/stepper';
import { Icon } from '../shared/icon';

@Component({
  selector: 'app-details',
  imports: [ReactiveFormsModule, RouterLink, InrPipe, Stepper, Icon],
  template: `
    <div class="container page">
      <app-stepper [current]="4" />
      <a routerLink="/sell/estimate" class="back">← Back to estimate</a>
      <h1>Your details</h1>
      <div class="summarybar"><span>{{ flow.quote()?.brand }} {{ flow.quote()?.model }}<br /><span class="muted small">Indicative estimate</span></span><strong>{{ flow.quote()?.estimatedValue | inr }}</strong></div>

      <div class="split">
      <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <label class="field">
          <span class="field__label">Full name</span>
          <input class="input" formControlName="name" autocomplete="name" maxlength="100" />
          @if (show('name')) { <span class="field__error" role="alert">Please enter your name (at least 2 letters).</span> }
        </label>

        <label class="field">
          <span class="field__label">Mobile number</span>
          <input class="input" formControlName="mobile" type="tel" inputmode="tel" autocomplete="tel" placeholder="98765 43210" />
          @if (show('mobile')) { <span class="field__error" role="alert">Enter a valid 10-digit Indian mobile number.</span> }
        </label>
        <label class="field">
        <span class="field__label">Email address</span>
          <input class="input" formControlName="email" type="email" inputmode="email" autocomplete="email" maxlength="200" placeholder="name@example.com" />
          <span class="muted small">We email your reference number and, later, your bill here.</span>
          @if (show('email')) { <span class="field__error" role="alert">Enter a valid email address.</span> }
        </label>

        <label class="field">
          <span class="field__label">City / area</span>
          <input class="input" formControlName="city" autocomplete="address-level2" maxlength="100" />
          @if (show('city')) { <span class="field__error" role="alert">Please enter your city or area.</span> }
        </label>

        <fieldset class="question">
          <legend>How would you like to sell?</legend>
          <div class="options">
            <label class="option"><input type="radio" formControlName="method" value="shop" /><span>I will visit the shop</span></label>
            <label class="option"><input type="radio" formControlName="method" value="pickup" /><span>Home pickup: the shop collects the phone from my address</span></label>
          </div>
        </fieldset>

        @if (form.controls.method.value === 'pickup') {
          <div class="card pickup">
            <h2>Pickup details</h2>
            <label class="field"><span class="field__label">Pincode</span>
              <input class="input" formControlName="pincode" inputmode="numeric" maxlength="6" (blur)="checkPin()" />
              @if (pinResult(); as r) { <span [class]="r.serviceable ? 'pincode__msg pincode__msg--yes' : 'pincode__msg pincode__msg--no'">{{ r.message }}</span> }
            </label>
            <label class="field"><span class="field__label">Full address (house/flat, street, area)</span>
              <textarea class="input" rows="3" maxlength="300" formControlName="address"></textarea></label>
            <label class="field"><span class="field__label">Landmark <span class="muted">(optional)</span></span>
              <input class="input" formControlName="landmark" maxlength="100" /></label>

            <h3>Preferred pickup time</h3>
            @if (!pickupOptions()) { <p class="muted">Loading available times…</p> }
            @else if (!pickupOptions()!.enabled) { <div class="banner banner--warn">Home pickup is not available right now. Please choose "I will visit the shop".</div> }
            @else {
              @for (d of pickupOptions()!.days; track d.date) {
                <p class="strong">{{ d.label }} ({{ d.date }})</p>
                <div class="options">
                  @for (s of d.slots; track s.id) {
                    <label class="option"><input type="radio" formControlName="slot" [value]="d.date + '|' + s.id" /><span>{{ s.label }}</span></label>
                  }
                </div>
              }
              <p class="muted small">This is a request. The shop will call you to confirm the pickup.</p>
            }
          </div>
        }

        <div class="field">
          <span class="field__label">Photos of the phone <span class="muted">(optional · up to {{ maxPhotos }} · JPG, PNG or WebP · 5 MB each)</span></span>
          <label class="dropzone" for="photos"><app-icon name="camera" [size]="30" /><strong>Add photos</strong><span class="muted small">Front, back and any damage help the shop assess your phone faster</span></label>
          <input id="photos" class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" multiple (change)="addFiles($any($event.target))" />
          @if (previews().length) {
            <div class="photos">
              @for (p of previews(); track p.id) {
                <figure class="photo">
                  @if (p.url) { <img [src]="p.url" [alt]="'Preview of ' + p.name" /> }
                  <button type="button" class="photo__x" (click)="removeFile($index)" [attr.aria-label]="'Remove ' + p.name"><app-icon name="close" [size]="14" /></button>
                  <figcaption>{{ p.name }}</figcaption>
                </figure>
              }
            </div>
          }
          @for (e of photoErrors(); track e) { <span class="field__error" role="alert">{{ e }}</span> }
        </div>

        <label class="check">
          <input type="checkbox" formControlName="consent" />
          <span>I understand this is only an <strong>estimate</strong>, that the final price is decided after the shop inspects my phone,
            and I agree to the <a routerLink="/terms" target="_blank">terms and privacy notice</a>.</span>
        </label>
        @if (show('consent')) { <span class="field__error" role="alert">You need to accept this to continue.</span> }

        @if (errorMessage()) { <div class="banner banner--error" role="alert">{{ errorMessage() }}</div> }

        <button type="submit" class="btn btn--primary btn--lg btn--block" [disabled]="sending()">
          {{ sending() ? 'Submitting…' : 'Submit my request' }}
        </button>
      </form>
      <aside class="card sidecard">
        <h3>Your phone</h3>
        <p><strong>{{ flow.quote()?.brand }} {{ flow.quote()?.model }}</strong><br /><span class="muted small">{{ flow.variant()?.label }}</span></p>
        <p class="muted small" style="margin:.8rem 0 0">Indicative estimate</p>
        <div class="big">{{ flow.quote()?.estimatedValue | inr }}</div>
        <ul>
          <li><app-icon name="check" [size]="16" class="tick" /> The shop inspects your phone and makes the final offer</li>
          <li><app-icon name="check" [size]="16" class="tick" /> No obligation: you can refuse the offer</li>
          <li><app-icon name="lock" [size]="16" class="tick" /> We only use your details to handle this request</li>
        </ul>
      </aside>
      </div>
    </div>
  `,
})
export class Details {
  protected readonly flow = inject(SellFlow);
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  protected readonly maxPhotos = MAX_PHOTOS;

  protected readonly form = new FormGroup({
    name: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(2), Validators.maxLength(100)] }),
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, emailAddress] }),
    mobile: new FormControl('', { nonNullable: true, validators: [Validators.required, indianMobile] }),
    city: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(2), Validators.maxLength(100)] }),
    consent: new FormControl(false, { nonNullable: true, validators: [Validators.requiredTrue] }),
    method: new FormControl<'shop' | 'pickup'>('shop', { nonNullable: true }),
    pincode: new FormControl('', { nonNullable: true }),
    address: new FormControl('', { nonNullable: true }),
    landmark: new FormControl('', { nonNullable: true }),
    slot: new FormControl('', { nonNullable: true }),
  });

  protected readonly pickupOptions = signal<PickupOptions | null>(null);
  protected readonly pinResult = signal<PincodeCheck | null>(null);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.previews().forEach(p => p.url && URL.revokeObjectURL(p.url)));
    // Load the available pickup days/slots the first time the customer chooses home pickup.
    this.form.controls.method.valueChanges.subscribe(m => {
      if (m === 'pickup' && !this.pickupOptions()) {
        this.api.pickupOptions().subscribe({ next: o => this.pickupOptions.set(o), error: e => this.errorMessage.set(friendlyError(e)) });
      }
    });
  }

  protected checkPin(): void {
    const pin = this.form.controls.pincode.value.replace(/\D/g, '');
    this.pinResult.set(null);
    if (/^[1-9]\d{5}$/.test(pin)) this.api.checkPincode(pin).subscribe({ next: r => this.pinResult.set(r), error: () => undefined });
  }

  protected readonly files = signal<File[]>([]);
  protected readonly photoErrors = computed(() => validatePhotos(this.files()));
  protected readonly sending = signal(false);
  protected readonly errorMessage = signal('');

  protected show(name: 'name' | 'mobile' | 'email' | 'city' | 'consent'): boolean {
    const c = this.form.controls[name];
    return c.invalid && (c.touched || c.dirty);
  }

  /** Thumbnails of the chosen photos (browser-only temporary URLs, released when removed or when leaving the page). */
  protected readonly previews = signal<{ id: number; name: string; url: string }[]>([]);
  private nextId = 1;

  protected addFiles(input: HTMLInputElement): void {
    const added = Array.from(input.files ?? []);
    this.files.update(list => [...list, ...added]);
    this.previews.update(list => [...list, ...added.map(f => ({
      id: this.nextId++, name: f.name,
      url: f.type.startsWith('image/') && typeof URL.createObjectURL === 'function' ? URL.createObjectURL(f) : '',
    }))]);
    input.value = '';                                  // allow choosing the same file again
  }

  protected removeFile(i: number): void {
    const p = this.previews()[i];
    if (p?.url) URL.revokeObjectURL(p.url);
    this.files.update(list => list.filter((_, idx) => idx !== i));
    this.previews.update(list => list.filter((_, idx) => idx !== i));
  }

  protected submit(): void {
    this.errorMessage.set('');
    if (this.form.invalid || this.photoErrors().length) { this.form.markAllAsTouched(); return; }
    const variant = this.flow.variant();
    const optionIds = this.flow.optionIds();
    const quote = this.flow.quote();
    if (!variant || !optionIds || !quote) { this.router.navigate(['/sell']); return; }

    const v = this.form.getRawValue();
    let pickup: SubmitPayload['pickup'] = null;
    if (v.method === 'pickup') {
      const problems: string[] = [];
      const pin = v.pincode.replace(/\D/g, '');
      if (!/^[1-9]\d{5}$/.test(pin)) problems.push('Enter a valid 6-digit pincode for the pickup.');
      if (v.address.trim().length < 10) problems.push('Enter your full pickup address (at least 10 characters).');
      if (!v.slot) problems.push('Choose a pickup time.');
      if (this.pinResult() && !this.pinResult()!.serviceable) problems.push('Home pickup is not available at this pincode. Choose "I will visit the shop" instead.');
      if (problems.length) { this.errorMessage.set(problems.join(' ')); return; }
      const [date, slot] = v.slot.split('|');
      pickup = { addressLine: v.address.trim(), landmark: v.landmark.trim() || null, pincode: pin, date, slot };
    }
    this.sending.set(true);
    this.api.submit({
      customerName: v.name.trim(), mobile: v.mobile, email: v.email.trim(), city: v.city.trim(), variantId: variant.id, optionIds,
      expectedEstimate: quote.estimatedValue, consentAccepted: v.consent, pickup,
    }, this.files()).subscribe({
      next: s => { this.flow.contactMobile.set(v.mobile); this.flow.submission.set(s); this.sending.set(false); this.router.navigate(['/sell/done']); },
      error: (e: unknown) => {
        this.sending.set(false);
        if (e instanceof HttpErrorResponse && e.status === 409) {   // price changed: show the new estimate
          this.router.navigate(['/sell/estimate'], { queryParams: { updated: 1 } });
          return;
        }
        const reasons = problemOf(e)?.reasons;
        this.errorMessage.set(reasons?.length ? reasons.join(' ') : friendlyError(e));
      },
    });
  }
}
