import { HttpClient } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { friendlyError, problemOf } from '../core/api.service';

/** "Become a Partner" and "For Internship". */
@Component({
  selector: 'app-enquiry',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <div class="container page">
      <h1>{{ partner() ? 'Become a Partner' : 'Internship application' }}</h1>
      @if (done()) {
        <div class="banner banner--info" role="status">Thank you. We have received your details and will contact you.</div>
        <a routerLink="/" class="btn btn--secondary">Back to home</a>
      } @else {
        <form [formGroup]="form" (ngSubmit)="send()" novalidate>
          <label class="field"><span class="field__label">Full name</span><input class="input" formControlName="name" maxlength="100" autocomplete="name" /></label>
          <label class="field"><span class="field__label">Mobile number</span><input class="input" type="tel" formControlName="mobile" autocomplete="tel" /></label>
          <label class="field"><span class="field__label">Email <span class="muted">(optional)</span></span><input class="input" type="email" formControlName="email" maxlength="200" /></label>
          <label class="field"><span class="field__label">City</span><input class="input" formControlName="city" maxlength="100" /></label>
          <label class="field"><span class="field__label">{{ partner() ? 'About your business' : 'About you: studies, skills and when you can start' }}</span>
            <textarea class="input" rows="5" formControlName="message" maxlength="1000"></textarea></label>
          @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
          <button type="submit" class="btn btn--primary btn--lg" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Send' }}</button>
        </form>
      }
    </div>
  `,
})
export class EnquiryPage {
  readonly type = input('partner');
  protected readonly partner = computed(() => this.type() !== 'internship');
  private readonly http = inject(HttpClient);
  protected readonly busy = signal(false);
  protected readonly done = signal(false);
  protected readonly error = signal('');
  private readonly field = () => new FormControl('', { nonNullable: true, validators: [Validators.required] });
  protected readonly form = new FormGroup({ name: this.field(), mobile: this.field(), email: new FormControl('', { nonNullable: true }), city: this.field(), message: this.field() });

  protected send(): void {
    if (this.form.invalid) { this.error.set('Please fill in your name, mobile number, city and a few words.'); return; }
    this.busy.set(true); this.error.set('');
    this.http.post('/api/enquiries', { type: this.partner() ? 'Partner' : 'Internship', ...this.form.getRawValue() }).subscribe({
      next: () => { this.busy.set(false); this.done.set(true); },
      error: e => { this.busy.set(false); this.error.set(problemOf(e)?.errors?.['enquiry']?.join(' ') ?? friendlyError(e)); },
    });
  }
}
