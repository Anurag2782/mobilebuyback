import { Component, inject, signal } from '@angular/core';
import { AbstractControl, FormControl, FormGroup, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { Icon } from '../shared/icon';
import { AdminApi } from './admin-api';
import { AdminAuth } from './admin-auth';

/** Same rules as the backend PasswordPolicy: 10+ characters, at least one letter and one number. */
export function strongPassword(c: AbstractControl): ValidationErrors | null {
  const v = (c.value ?? '') as string;
  if (!v) return null;
  return v.length >= 10 && /[A-Za-z]/.test(v) && /\d/.test(v) ? null : { weak: true };
}

function matches(group: AbstractControl): ValidationErrors | null {
  return group.get('next')?.value === group.get('confirm')?.value ? null : { mismatch: true };
}

@Component({
  selector: 'app-admin-account',
  imports: [ReactiveFormsModule, Icon],
  template: `
    <h1>My account</h1>
    <div class="account">
      <section class="card">
        <div class="profile">
          <div class="avatar-lg">{{ initial() }}</div>
          <div><h2>{{ auth.session()?.displayName || 'Store owner' }}</h2><p class="muted">{{ auth.session()?.email }}</p></div>
        </div>
        <p class="muted small" style="margin:1rem 0 0">You are signed in. For your safety your session ends automatically after a while. Use Log out on shared computers.</p>
      </section>

      <form class="card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
        <h2>Change password</h2>
        <label class="field"><span class="field__label">Current password</span>
          <span class="inputwrap inputwrap--pw"><app-icon class="lead" name="lock" [size]="18" /><input class="input" [type]="show() ? 'text' : 'password'" formControlName="current" autocomplete="current-password" /></span></label>
        <label class="field"><span class="field__label">New password</span>
          <span class="inputwrap inputwrap--pw"><app-icon class="lead" name="lock" [size]="18" /><input class="input" [type]="show() ? 'text' : 'password'" formControlName="next" autocomplete="new-password" />
            <button type="button" class="toggle" (click)="show.set(!show())" [attr.aria-label]="show() ? 'Hide passwords' : 'Show passwords'"><app-icon [name]="show() ? 'eyeoff' : 'eye'" [size]="18" /></button></span>
          <ul class="rules">
            <li [class.met]="len()"><app-icon [name]="len() ? 'circlecheck' : 'circle'" [size]="16" /> At least 10 characters</li>
            <li [class.met]="letter()"><app-icon [name]="letter() ? 'circlecheck' : 'circle'" [size]="16" /> Contains a letter</li>
            <li [class.met]="digit()"><app-icon [name]="digit() ? 'circlecheck' : 'circle'" [size]="16" /> Contains a number</li>
          </ul>
          @if (form.controls.next.touched && form.controls.next.invalid) { <span class="field__error" role="alert">At least 10 characters, with a letter and a number.</span> }</label>
        <label class="field"><span class="field__label">Repeat new password</span>
          <span class="inputwrap inputwrap--pw"><app-icon class="lead" name="lock" [size]="18" /><input class="input" [type]="show() ? 'text' : 'password'" formControlName="confirm" autocomplete="new-password" /></span>
          @if (form.touched && form.errors?.['mismatch']) { <span class="field__error" role="alert">The passwords do not match.</span> }</label>
        @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
        <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Change password' }}</button>
      </form>
    </div>
  `,
})
export class AdminAccount {
  protected readonly auth = inject(AdminAuth);
  private readonly api = inject(AdminApi);
  protected readonly show = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly form = new FormGroup({
    current: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    next: new FormControl('', { nonNullable: true, validators: [Validators.required, strongPassword] }),
    confirm: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  }, { validators: matches });

  protected initial(): string { return (this.auth.session()?.displayName || this.auth.session()?.email || 'A').charAt(0).toUpperCase(); }
  protected len(): boolean { return this.form.controls.next.value.length >= 10; }
  protected letter(): boolean { return /[A-Za-z]/.test(this.form.controls.next.value); }
  protected digit(): boolean { return /\d/.test(this.form.controls.next.value); }

  protected submit(): void {
    this.message.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    const v = this.form.getRawValue();
    this.api.changePassword(v.current, v.next).subscribe({
      next: fresh => { this.auth.adopt(fresh); this.busy.set(false); this.failed.set(false); this.message.set('Password changed. Other sessions were signed out.'); this.form.reset(); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
