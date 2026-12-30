import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { emailAddress } from '../core/validators';
import { AdminManagementApi } from './admin-management-api';
import { EmailTestResult } from './management.models';

/** Sends a test email so you can check the settings (Gmail on the server, or a local test mailbox on a laptop). */
@Component({
  selector: 'app-admin-email-test',
  imports: [ReactiveFormsModule],
  template: `
    <h2>Email check</h2>
    <p class="muted">Sends one test email. Use it after setting up Gmail (or a local test mailbox) to be sure the reference number, recovery code and bill emails will arrive.</p>
    <form class="card" [formGroup]="form" (ngSubmit)="send()" novalidate>
      <label class="field"><span class="field__label">Send a test email to</span>
        <input class="input" type="email" inputmode="email" autocomplete="off" formControlName="to" placeholder="you@example.com" />
        @if (to.invalid && to.touched) { <span class="field__error" role="alert">Enter a valid email address.</span> }</label>
      <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Sending…' : 'Send test email' }}</button>
      @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
      @if (result(); as r) {
        <div [class]="'banner ' + (r.sent ? 'banner--success' : 'banner--error')" role="status">
          @if (r.sent) { <strong>Sent.</strong> Check the mailbox (and the spam folder). } @else { <strong>Not sent.</strong> {{ r.error }} }
        </div>
        <dl class="kv">
          <dt>Mail server</dt><dd>{{ r.host }}:{{ r.port }} · {{ r.useSsl ? 'encrypted (Gmail style)' : 'no encryption (local test mailbox)' }}</dd>
          <dt>Set up</dt><dd>{{ r.configured ? 'yes' : 'no: add the Gmail address and app password' }}</dd>
          <dt>Website address in links</dt><dd>{{ r.publicBaseUrl ?? 'not set: links in emails cannot be built (Email:PublicBaseUrl)' }}</dd>
        </dl>
      }
    </form>
  `,
})
export class AdminEmailTest {
  private readonly api = inject(AdminManagementApi);
  protected readonly to = new FormControl('', { nonNullable: true, validators: [Validators.required, emailAddress] });
  protected readonly form = new FormGroup({ to: this.to });
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly result = signal<EmailTestResult | null>(null);

  protected send(): void {
    this.error.set(''); this.result.set(null);
    if (this.to.invalid) { this.to.markAsTouched(); return; }
    this.busy.set(true);
    this.api.sendTestEmail(this.to.value.trim()).subscribe({
      next: r => { this.busy.set(false); this.result.set(r); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); },
    });
  }
}
