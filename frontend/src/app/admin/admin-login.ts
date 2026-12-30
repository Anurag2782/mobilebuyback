import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { friendlyError } from '../core/api.service';
import { SITE } from '../core/site-config';
import { Icon } from '../shared/icon';
import { AdminAuth } from './admin-auth';

@Component({
  selector: 'app-admin-login',
  imports: [ReactiveFormsModule, Icon],
  template: `
    <div class="auth">
      <section class="auth__brand">
        <div class="logo"><img class="logo__image logo__image--wordmark" src="/logo3.webp" [alt]="site.shopName + ' - Buy, sell, trade, recycle'" /></div>
        <div>
          <h2>Store admin</h2>
          <p>Review buyback requests, make offers, confirm pickups and keep your prices up to date.</p>
          <ul>
            <li><span class="ico"><app-icon name="inbox" [size]="18" /></span> Manage customer requests</li>
            <li><span class="ico"><app-icon name="truck" [size]="18" /></span> Confirm home pickups</li>
            <li><span class="ico"><app-icon name="tag" [size]="18" /></span> Update phone prices and rules</li>
          </ul>
        </div>
        <small>Authorised staff only.</small>
      </section>
      <section class="auth__panel">
        <form class="auth__card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
          <div class="auth__mobile"><img class="logo__image logo__image--wordmark" src="/logo3.webp" [alt]="site.shopName + ' - Buy, sell, trade, recycle'" /></div>
          <h1>Welcome back</h1>
          <p class="muted">Sign in to your admin account.</p>
          <label class="field">
            <span class="field__label">Email</span>
            <span class="inputwrap"><app-icon class="lead" name="mail" [size]="18" /><input class="input" type="email" formControlName="email" autocomplete="username" placeholder="you@store.com" /></span>
            @if (invalid('email')) { <span class="field__error" role="alert">Enter your email address.</span> }
          </label>
          <label class="field">
            <span class="field__label">Password</span>
            <span class="inputwrap inputwrap--pw"><app-icon class="lead" name="lock" [size]="18" />
              <input class="input" [type]="show() ? 'text' : 'password'" formControlName="password" autocomplete="current-password" placeholder="Your password" />
              <button type="button" class="toggle" (click)="show.set(!show())" [attr.aria-label]="show() ? 'Hide password' : 'Show password'"><app-icon [name]="show() ? 'eyeoff' : 'eye'" [size]="18" /></button></span>
            @if (invalid('password')) { <span class="field__error" role="alert">Enter your password.</span> }
          </label>
          <button type="button" class="link forgot" (click)="forgot.set(!forgot())">Forgot your password?</button>
          @if (forgot()) {
            <div class="banner banner--info">
              <strong>Need a password reset?</strong>
              <p>Pickup agents: contact your store administrator. They can set a new password for you from the Pickup agents page.</p>
              <p class="small">If you manage this website and have forgotten your admin password, contact the person with server access. Details are in the Admin guide.</p>
            </div>
          }
          @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
          <button class="btn btn--primary btn--lg btn--block" type="submit" [disabled]="busy()">{{ busy() ? 'Signing in…' : 'Sign in' }}</button>
        </form>
      </section>
    </div>
  `,
})
export class AdminLogin {
  private readonly auth = inject(AdminAuth);
  private readonly router = inject(Router);
  protected readonly site = SITE;
  protected readonly show = signal(false);
  protected readonly forgot = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly form = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });

  protected invalid(n: 'email' | 'password'): boolean { const c = this.form.controls[n]; return c.invalid && (c.touched || c.dirty); }

  protected submit(): void {
    this.error.set('');
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    this.busy.set(true);
    const { email, password } = this.form.getRawValue();
    this.auth.login(email, password).subscribe({
      next: () => { this.busy.set(false); this.router.navigate(['/admin']); },
      error: e => { this.busy.set(false); this.error.set(friendlyError(e)); this.form.controls.password.reset(''); },
    });
  }
}
