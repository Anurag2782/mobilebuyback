import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { StateView } from '../shared/state-view';
import { AdminManagementApi } from './admin-management-api';
import { InspectionRequirements } from './management.models';

/** The owner decides what the pickup agent must collect before an inspection can be completed. */
@Component({
  selector: 'app-admin-inspection-settings',
  imports: [ReactiveFormsModule, StateView],
  template: `
    <h2>Inspection requirements</h2>
    <p class="muted">What the pickup agent (or you) must collect at the customer's door before the inspection can be marked complete. The final offer cannot be made until the inspection is complete.
      Anything you switch off is optional: the agent can still add it.</p>

    @switch (state()) {
      @case ('loading') { <app-state-view kind="loading" /> }
      @case ('error') { <app-state-view kind="error" [message]="error()" (retry)="load()" /> }
      @default {
        <form class="card" [formGroup]="form" (ngSubmit)="save()" novalidate>
          <h3>Photos of the phone</h3>
          <label class="check"><input type="checkbox" formControlName="phonePhotosRequired" /> <span>Photos of the phone are required</span></label>
          <div class="form-grid">
            <label class="field"><span class="field__label">At least (when required)</span><input class="input" type="number" min="0" max="12" formControlName="minPhonePhotos" /></label>
            <label class="field"><span class="field__label">At most</span><input class="input" type="number" min="1" max="12" formControlName="maxPhonePhotos" /></label>
          </div>

          <h3>Pickup agents buying the phone</h3>
          <label class="check"><input type="checkbox" formControlName="agentCanBuy" /> <span>Agents can make the offer, take the payment and complete the purchase at the door <span class="muted small">(they then also see prices)</span></span></label>
          <label class="field"><span class="field__label">The most an agent may offer on their own (₹, leave empty for no limit)</span>
            <input class="input" type="number" inputmode="decimal" min="0" step="1" formControlName="agentMaxOffer" /></label>

          <label class="field"><span class="field__label">If the customer says no by mistake, an agent can reopen the offer for this many hours (0 = agents cannot; you can always reopen)</span>
            <input class="input" type="number" inputmode="numeric" min="0" max="720" step="1" formControlName="agentReopenHours" /></label>

          <h3>ID proof of the seller</h3>
          <label class="check"><input type="checkbox" formControlName="idTypeRequired" /> <span>ID type is required</span></label>
          <label class="check"><input type="checkbox" formControlName="idNumberRequired" /> <span>ID number is required <span class="muted small">(needs the ID type too)</span></span></label>
          <label class="check"><input type="checkbox" formControlName="idPhotoRequired" /> <span>A photo of the ID is required</span></label>
          <label class="field"><span class="field__label">Most photos of the ID</span><input class="input" type="number" min="1" max="4" formControlName="maxIdPhotos" /></label>
          <label class="field"><span class="field__label">ID types the agent can choose (one per line)</span>
            <textarea class="input" rows="7" formControlName="idTypesText"></textarea>
            <span class="muted small">Numbers are checked for Aadhaar, PAN, Voter ID, Passport and Driving licence. For Aadhaar only the last 4 digits are stored.</span></label>

          @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--success')" role="status">{{ message() }}</div> }
          <button class="btn btn--primary" type="submit" [disabled]="busy()">{{ busy() ? 'Saving…' : 'Save requirements' }}</button>
        </form>
        <p class="muted small">ID photos and numbers are personal data. Keep them only as long as the law and your own policy require, restrict who can see the admin area, and ask your legal adviser about the retention period.</p>
      }
    }
  `,
})
export class AdminInspectionSettings implements OnInit {
  private readonly api = inject(AdminManagementApi);
  protected readonly state = signal<'loading' | 'error' | 'ready'>('loading');
  protected readonly error = signal('');
  protected readonly busy = signal(false);
  protected readonly message = signal(''); protected readonly failed = signal(false);
  protected readonly form = new FormGroup({
    phonePhotosRequired: new FormControl(true, { nonNullable: true }),
    minPhonePhotos: new FormControl(2, { nonNullable: true, validators: [Validators.min(0), Validators.max(12)] }),
    maxPhonePhotos: new FormControl(8, { nonNullable: true, validators: [Validators.min(1), Validators.max(12)] }),
    idTypeRequired: new FormControl(true, { nonNullable: true }),
    idNumberRequired: new FormControl(true, { nonNullable: true }),
    idPhotoRequired: new FormControl(true, { nonNullable: true }),
    maxIdPhotos: new FormControl(2, { nonNullable: true, validators: [Validators.min(1), Validators.max(4)] }),
    idTypesText: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    agentCanBuy: new FormControl(true, { nonNullable: true }),
    agentMaxOffer: new FormControl<number | null>(null),
    agentReopenHours: new FormControl(24, { nonNullable: true, validators: [Validators.min(0), Validators.max(720)] }),
  });

  ngOnInit(): void { this.load(); }

  load(): void {
    this.state.set('loading');
    this.api.inspectionSettings().subscribe({ next: r => { this.fill(r); this.state.set('ready'); }, error: e => { this.error.set(friendlyError(e)); this.state.set('error'); } });
  }

  private fill(r: InspectionRequirements): void {
    this.form.setValue({
      phonePhotosRequired: r.phonePhotosRequired, minPhonePhotos: r.minPhonePhotos, maxPhonePhotos: r.maxPhonePhotos,
      idTypeRequired: r.idTypeRequired, idNumberRequired: r.idNumberRequired, idPhotoRequired: r.idPhotoRequired, maxIdPhotos: r.maxIdPhotos, idTypesText: r.idTypes.join('\n'),
      agentCanBuy: r.agentCanBuy, agentMaxOffer: r.agentMaxOffer, agentReopenHours: r.agentReopenHours,
    });
  }

  protected save(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); this.failed.set(true); this.message.set('Please check the numbers.'); return; }
    const v = this.form.getRawValue();
    this.busy.set(true); this.message.set('');
    this.api.saveInspectionSettings({
      phonePhotosRequired: v.phonePhotosRequired, minPhonePhotos: v.minPhonePhotos, maxPhonePhotos: v.maxPhonePhotos,
      idTypeRequired: v.idTypeRequired, idNumberRequired: v.idNumberRequired, idPhotoRequired: v.idPhotoRequired, maxIdPhotos: v.maxIdPhotos,
      idTypes: v.idTypesText.split('\n').map(t => t.trim()).filter(t => t.length > 0),
      agentReopenHours: Number(v.agentReopenHours), agentCanBuy: v.agentCanBuy, agentMaxOffer: v.agentMaxOffer === null || String(v.agentMaxOffer) === '' ? null : Number(v.agentMaxOffer),
    }).subscribe({
      next: r => { this.busy.set(false); this.fill(r); this.failed.set(false); this.message.set('Saved. It applies to inspections from now on.'); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
