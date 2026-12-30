import { StaffSettings } from './staff-settings';
import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { Staff } from './management.models';

/** The owner creates logins for pickup agents, switches them off, or sets a new password for them. */
@Component({
  selector: 'app-admin-agents',
  imports: [ReactiveFormsModule, StateView, DatePipe, StaffSettings],
  template: `
    <app-staff-settings />
    <h2>Pickup agents</h2>
    <p class="muted">An agent logs in at the same address as you, but only sees the pickups you give to them. Give a pickup to an agent from the request's <em>Home pickup</em> box.</p>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        @if (agents().length === 0) { <app-state-view kind="empty" message="No agents yet. Add the first one below." /> }
        @else {
          <div class="table-wrap"><table class="list">
            <thead><tr><th>Agent</th><th>Login email</th><th>Open pickups</th><th>Last login</th><th>Status</th><th></th></tr></thead>
            <tbody>
              @for (a of agents(); track a.id) {
                <tr>
                  <td>{{ a.displayName }}<small>{{ a.phone ?? 'no phone' }}</small></td>
                  <td>{{ a.email }}</td>
                  <td>{{ a.openPickups }}</td>
                  <td>@if (a.lastLoginAt) { {{ a.lastLoginAt | date: 'dd MMM, h:mm a' }} } @else { never }</td>
                  <td><span [class]="'badge ' + (a.isActive ? 'badge--good' : 'badge--bad')">{{ a.isActive ? 'Active' : 'Switched off' }}</span></td>
                  <td><div class="actions">
                    <button class="btn btn--secondary btn--sm" type="button" (click)="toggle(a)">{{ a.isActive ? 'Switch off' : 'Switch on' }}</button>
                    <button class="btn btn--secondary btn--sm" type="button" (click)="resetFor.set(resetFor() === a.id ? null : a.id)">New password</button>
                  </div></td>
                </tr>
                @if (resetFor() === a.id) {
                  <tr><td colspan="6">
                    <form class="inline-form" (submit)="$event.preventDefault(); reset(a)">
                      <label class="field"><span class="field__label">New password for {{ a.displayName }} (10+ characters, a letter and a number)</span>
                        <input class="input" type="text" autocomplete="off" [formControl]="newPassword" /></label>
                      <button class="btn btn--primary btn--sm" type="submit">Save password</button>
                    </form>
                  </td></tr>
                }
              }
            </tbody></table></div>
        }
        @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }

        <h3>Add an agent</h3>
        <form class="card" [formGroup]="form" (ngSubmit)="create()" novalidate>
          <div class="form-grid">
            <label class="field"><span class="field__label">Name</span><input class="input" formControlName="displayName" autocomplete="off" /></label>
            <label class="field"><span class="field__label">Mobile (optional)</span><input class="input" type="tel" inputmode="tel" formControlName="phone" autocomplete="off" /></label>
            <label class="field"><span class="field__label">Login email</span><input class="input" type="email" formControlName="email" autocomplete="off" /></label>
            <label class="field"><span class="field__label">Password (10+ characters, a letter and a number)</span><input class="input" type="text" formControlName="password" autocomplete="off" /></label>
          </div>
          <p class="muted small">Tell the agent their email and password in person. They can change the password under Account.</p>
          <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Add agent' }}</button>
        </form>
      }
    }
  `,
})
export class AdminAgents implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly agents = signal<Staff[]>([]);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly message = signal(''); protected readonly failed = signal(false);
  protected readonly resetFor = signal<number | null>(null);
  protected readonly newPassword = new FormControl('', { nonNullable: true, validators: [Validators.required] });
  protected readonly form = new FormGroup({
    displayName: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(2)] }),
    phone: new FormControl('', { nonNullable: true }),
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
    password: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(10)] }),
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.agents().subscribe({
      next: a => { this.agents.set(a); this.state.set('ready'); },
      error: e => { this.error.set(friendlyError(e)); this.state.set('error'); },
    });
  }

  private done(text: string): void { this.failed.set(false); this.message.set(text); this.load(); }
  private fail(e: unknown): void { this.failed.set(true); this.message.set(friendlyError(e)); }

  protected create(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); this.fail(new Error('Please fill in the name, a valid email and a password of at least 10 characters.')); return; }
    const v = this.form.getRawValue();
    this.busy.set(true);
    this.api.createAgent({ displayName: v.displayName.trim(), email: v.email.trim(), phone: v.phone.trim() || null, password: v.password }).subscribe({
      next: a => { this.busy.set(false); this.form.reset(); this.done(`${a.displayName} can now log in.`); },
      error: e => { this.busy.set(false); this.fail(e); },
    });
  }

  protected toggle(a: Staff): void {
    this.api.updateAgent(a.id, { displayName: a.displayName, phone: a.phone, isActive: !a.isActive }).subscribe({
      next: r => this.done(`${r.displayName} is now ${r.isActive ? 'active' : 'switched off'}.`),
      error: e => this.fail(e),
    });
  }

  protected reset(a: Staff): void {
    this.api.resetAgentPassword(a.id, this.newPassword.value).subscribe({
      next: () => { this.newPassword.reset(''); this.resetFor.set(null); this.done(`New password saved for ${a.displayName}. They were signed out.`); },
      error: e => this.fail(e),
    });
  }
}
