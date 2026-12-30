import { Component, OnInit, inject, signal } from '@angular/core';
import { OtpSetting, StaffProfile } from '../core/api.models';
import { friendlyError } from '../core/api.service';
import { StaffCards } from '../shared/staff-cards';
import { OpsApi } from './ops-api';
import { preparePicture } from './prepare-picture';

@Component({
  selector: 'app-staff-settings',
  imports: [StaffCards],
  template: `
    @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
    <section class="card">
      <h2>ID cards (owner and agents)</h2>
      <p class="muted small">Name, ID number and photo are shown on each request, to you and to the customer while they track it.</p>
      @for (p of staff(); track p.id) {
        <div class="idrow">
          <app-staff-cards [people]="[p]" />
          <label class="field"><span class="field__label">Name</span><input #n class="input" maxlength="100" [value]="p.name" /></label>
          <label class="field"><span class="field__label">ID number</span><input #c class="input" maxlength="30" [value]="p.staffCode ?? ''" /></label>
          <div class="actions">
            <button type="button" class="btn btn--primary btn--sm" (click)="save(p, n.value, c.value)">Save</button>
            <label class="btn btn--secondary btn--sm">{{ p.photo ? 'Replace photo' : 'Add photo' }}
              <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" (change)="photo(p, $any($event.target))" /></label>
            @if (p.photo) { <button type="button" class="btn btn--danger btn--sm" (click)="remove(p)">Remove photo</button> }
          </div>
        </div>
      }
    </section>
    @if (otp(); as o) {
      <section class="card">
        <h2>One-time codes (OTP)</h2>
        <label class="inline-check"><input type="checkbox" [checked]="o.required" (change)="setOtp($any($event.target))" /> Ask for the customer's code when an agent arrives and before any payment</label>
        <p class="muted small">Codes are sent by: <strong>{{ o.channel === 'None' ? 'nothing yet (set up email or SMS on the server)' : o.channel }}</strong></p>
      </section>
    }
  `,
})
export class StaffSettings implements OnInit {
  private readonly api = inject(OpsApi);
  protected readonly staff = signal<StaffProfile[]>([]);
  protected readonly otp = signal<OtpSetting | null>(null);
  protected readonly error = signal('');
  private readonly fail = (e: unknown) => this.error.set(friendlyError(e));

  ngOnInit(): void {
    this.api.staff().subscribe({ next: s => this.staff.set(s), error: this.fail });
    this.api.otpSetting().subscribe({ next: o => this.otp.set(o), error: this.fail });
  }
  private apply(p: StaffProfile): void { this.error.set(''); this.staff.update(l => l.map(x => (x.id === p.id ? p : x))); }
  protected save(p: StaffProfile, name: string, code: string): void { this.api.saveStaff(p.id, name, code).subscribe({ next: r => this.apply(r), error: this.fail }); }
  protected remove(p: StaffProfile): void { this.api.staffPhoto(p.id, null).subscribe({ next: r => this.apply(r), error: this.fail }); }
  protected async photo(p: StaffProfile, input: HTMLInputElement): Promise<void> {
    const file = input.files?.[0];
    input.value = '';
    if (file) this.api.staffPhoto(p.id, await preparePicture(file, 400)).subscribe({ next: r => this.apply(r), error: this.fail });
  }
  protected setOtp(box: HTMLInputElement): void {
    this.api.saveOtpSetting(box.checked).subscribe({
      next: o => { this.error.set(''); this.otp.set(o); },
      error: e => { box.checked = !box.checked; this.fail(e); },
    });
  }
}
