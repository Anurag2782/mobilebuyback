import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { friendlyError } from '../core/api.service';
import { prepareImage } from '../core/image-compress';
import { AdminManagementApi } from './admin-management-api';
import { EvidenceKind, EvidencePhoto, Inspection, InspectionEvidence } from './management.models';
import { EvidenceThumb } from './inspection-photo-thumb';

/**
 * The proof collected at the customer's door: photos of the phone, and the seller's ID (type, number, photo).
 * What is compulsory is decided by the owner (Admin > Pickups and pincodes > Inspection requirements).
 * Photos are shrunk in the browser before upload; the ID number is checked for its type by the server.
 */
@Component({
  selector: 'app-inspection-evidence',
  imports: [FormsModule, DatePipe, NgTemplateOutlet, EvidenceThumb],
  template: `
    @let ev = evidence();
    @let rq = ev.requirements;
    <section class="evidence">
      @if (showPhone()) {
      <h3>Photos of the phone <span [class]="'badge ' + (rq.phonePhotosRequired ? 'badge--new' : 'badge--progress')">{{ rq.phonePhotosRequired ? 'Required' : 'Optional' }}</span></h3>
      <p class="muted small">{{ ev.phonePhotos.length }} added@if (rq.phonePhotosRequired) { · at least {{ rq.minPhonePhotos }} needed } · up to {{ rq.maxPhonePhotos }}. Show the front, back and any damage.</p>
      <div class="thumbs">
        @for (p of ev.phonePhotos; track p.id) {
          <app-evidence-thumb [mode]="mode()" [id]="id()" [photo]="p" [canDelete]="canEdit()" [busy]="busy()" (remove)="del($event)" />
        }
      </div>
      @if (canEdit() && ev.phonePhotos.length < rq.maxPhonePhotos) { <ng-container *ngTemplateOutlet="pickers; context: { kind: 'PhonePhoto' }" /> }

      }
      @if (showId()) {
      <h3>ID proof of the seller
        <span [class]="'badge ' + (rq.idTypeRequired || rq.idNumberRequired || rq.idPhotoRequired ? 'badge--new' : 'badge--progress')">{{ rq.idTypeRequired || rq.idNumberRequired || rq.idPhotoRequired ? 'Required' : 'Optional' }}</span></h3>
      @if (!canEditId()) { <p class="muted small">ID proof is taken after the customer accepts the final price.</p> }
      @if (ev.idNumber) { <p class="idsaved">Saved: <strong>{{ ev.idType }} {{ ev.idNumber }}</strong></p> }
      <div class="idgrid">
        <label class="field"><span class="field__label">ID type @if (rq.idTypeRequired) { <span class="muted small">(required)</span> }</span>
          <select class="input" [disabled]="!canEditId() || busy()" [ngModel]="idType()" (ngModelChange)="idType.set($event)" name="idType">
            <option value="">Choose…</option>
            @for (t of rq.idTypes; track t) { <option [value]="t">{{ t }}</option> }
          </select></label>
        <label class="field"><span class="field__label">ID number @if (rq.idNumberRequired) { <span class="muted small">(required)</span> }</span>
          <input class="input" type="text" autocomplete="off" autocapitalize="characters" spellcheck="false" maxlength="40" [disabled]="!canEditId() || busy()"
            [ngModel]="idNumber()" (ngModelChange)="idNumber.set($event)" name="idNumber" [placeholder]="hint()" /></label>
      </div>
      @if (isAadhaar()) { <p class="muted small">For privacy only the <strong>last 4 digits</strong> of an Aadhaar number are stored.</p> }
      @if (ev.idRecordedByName) { <p class="muted small">Recorded by {{ ev.idRecordedByName }} on {{ ev.idRecordedAt | date: 'dd MMM y, h:mm a' }}.</p> }
      @if (canEditId()) {
        <button type="button" class="btn btn--secondary" [disabled]="busy() || !idDirty()" (click)="saveId()">{{ busy() ? 'Saving…' : 'Save ID details' }}</button>
      }

      <p class="muted small" style="margin-top:1rem">Photo of the ID: {{ ev.idPhotos.length }} added@if (rq.idPhotoRequired) { · at least 1 needed } · up to {{ rq.maxIdPhotos }}. Make sure the number and name are readable.</p>
      <div class="thumbs">
        @for (p of ev.idPhotos; track p.id) {
          <app-evidence-thumb [mode]="mode()" [id]="id()" [photo]="p" [canDelete]="canEditId()" [busy]="busy()" (remove)="del($event)" />
        }
      </div>
      @if (canEditId() && ev.idPhotos.length < rq.maxIdPhotos) { <ng-container *ngTemplateOutlet="pickers; context: { kind: 'IdProof' }" /> }

      }
      @if (message()) { <div [class]="'banner ' + (failed() ? 'banner--error' : 'banner--info')" role="status">{{ message() }}</div> }
    </section>

    <ng-template #pickers let-kind="kind">
      <div class="actions picker">
        <label class="btn btn--secondary btn--lg" [class.is-disabled]="busy()">Take photo
          <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" capture="environment" [disabled]="busy()" (change)="onFiles($event, kind)" /></label>
        <label class="btn btn--secondary btn--lg" [class.is-disabled]="busy()">Choose from gallery
          <input class="sr-only" type="file" accept="image/jpeg,image/png,image/webp" multiple [disabled]="busy()" (change)="onFiles($event, kind)" /></label>
      </div>
    </ng-template>
  `,
})
export class InspectionEvidenceSection {
  readonly mode = input.required<'admin' | 'agent'>();
  readonly id = input.required<number>();
  readonly evidence = input.required<InspectionEvidence>();
  readonly canEdit = input(true);
  readonly canEditId = input(false);
  readonly showPhone = input(true);
  readonly showId = input(true);
  readonly updated = output<Inspection>();
  private readonly api = inject(AdminManagementApi);

  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly failed = signal(false);
  protected readonly idType = signal('');
  protected readonly idNumber = signal('');
  protected readonly isAadhaar = computed(() => /aadha/i.test(this.idType()));
  protected readonly hint = computed(() => {
    const t = this.idType().toLowerCase();
    return t.includes('aadha') ? '12 digits' : t === 'pan' ? 'ABCDE1234F' : t.includes('voter') ? 'ABC1234567' : t === 'passport' ? 'A1234567' : t.includes('driving') ? 'UP14 20110012345' : '';
  });
  protected readonly idDirty = computed(() => this.idType() !== (this.evidence().idType ?? '') || this.idNumber().trim() !== (this.evidence().idNumber ?? ''));

  constructor() {
    // Show the saved ID details, but only when they themselves change: uploading a photo must not wipe a number being typed.
    const savedType = computed(() => this.evidence().idType ?? '');
    const savedNumber = computed(() => this.evidence().idNumber ?? '');
    effect(() => this.idType.set(savedType()));
    effect(() => this.idNumber.set(savedNumber()));
  }

  protected async onFiles(event: Event, kind: EvidenceKind): Promise<void> {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? []);
    input.value = '';                                        // lets the same photo be chosen again
    if (files.length === 0) return;
    this.busy.set(true); this.failed.set(false); this.message.set('');
    let last: Inspection | null = null;
    let done = 0;
    try {
      for (const original of files) {
        this.message.set(`Uploading photo ${done + 1} of ${files.length}…`);
        const file = await prepareImage(original);
        last = await new Promise<Inspection>((res, rej) => this.api.uploadInspectionPhoto(this.mode(), this.id(), kind, file).subscribe({ next: res, error: rej }));
        done++; this.updated.emit(last);
      }
      this.message.set(`${done} photo(s) added.`);
    } catch (e) {
      this.failed.set(true); this.message.set((done > 0 ? `${done} added, then stopped: ` : '') + friendlyError(e));
    } finally { this.busy.set(false); }
  }

  protected del(photoId: number): void {
    this.busy.set(true); this.failed.set(false); this.message.set('');
    this.api.deleteInspectionPhoto(this.mode(), this.id(), photoId).subscribe({
      next: d => { this.busy.set(false); this.updated.emit(d); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }

  protected saveId(): void {
    this.busy.set(true); this.failed.set(false); this.message.set('');
    this.api.saveIdentity(this.mode(), this.id(), { idType: this.idType() || null, idNumber: this.idNumber().trim() || null }).subscribe({
      next: d => { this.busy.set(false); this.message.set('ID details saved.'); this.updated.emit(d); },
      error: e => { this.busy.set(false); this.failed.set(true); this.message.set(friendlyError(e)); },
    });
  }
}
