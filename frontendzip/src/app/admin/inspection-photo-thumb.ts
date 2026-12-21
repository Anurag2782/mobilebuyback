import { Component, OnDestroy, OnInit, inject, input, output, signal } from '@angular/core';
import { AdminManagementApi } from './admin-management-api';
import { EvidencePhoto } from './management.models';

/** One small picture. The file is private, so it is fetched with the login token and shown from memory (never from a public address). */
@Component({
  selector: 'app-evidence-thumb',
  template: `
    <figure class="thumb">
      @if (url(); as u) { <button type="button" class="thumb__img" (click)="open(u)" [attr.aria-label]="'Open photo ' + photo().fileName"><img [src]="u" [alt]="photo().fileName" /></button> }
      @else if (failed()) { <div class="thumb__img thumb__img--empty">Could not load</div> }
      @else { <div class="thumb__img thumb__img--empty">Loading…</div> }
      <figcaption class="small muted">{{ photo().uploadedByName }}</figcaption>
      @if (canDelete()) { <button type="button" class="btn btn--secondary btn--sm" [disabled]="busy()" (click)="remove.emit(photo().id)">Delete</button> }
    </figure>
  `,
})
export class EvidenceThumb implements OnInit, OnDestroy {
  readonly mode = input.required<'admin' | 'agent'>();
  readonly id = input.required<number>();
  readonly photo = input.required<EvidencePhoto>();
  readonly canDelete = input(false);
  readonly busy = input(false);
  readonly remove = output<number>();
  private readonly api = inject(AdminManagementApi);
  protected readonly url = signal<string | null>(null);
  protected readonly failed = signal(false);

  ngOnInit(): void {
    this.api.inspectionPhoto(this.mode(), this.id(), this.photo().id).subscribe({
      next: blob => { if (typeof URL.createObjectURL === 'function') this.url.set(URL.createObjectURL(blob)); else this.failed.set(true); },
      error: () => this.failed.set(true),
    });
  }

  ngOnDestroy(): void { const u = this.url(); if (u && typeof URL.revokeObjectURL === 'function') URL.revokeObjectURL(u); }

  protected open(u: string): void { window.open(u, '_blank', 'noopener'); }
}
