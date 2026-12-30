import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Enquiry } from '../core/api.models';
import { friendlyError } from '../core/api.service';

@Component({
  selector: 'app-admin-enquiries',
  imports: [DatePipe],
  template: `
    <h2>Partner and internship forms</h2>
    @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
    @for (e of items(); track e.id) {
      <article class="card">
        <p><strong>{{ e.type }}: {{ e.name }}</strong> <span class="muted small">{{ e.createdAt | date: 'dd MMM y, h:mm a' }} · {{ e.city }}</span></p>
        <p><a [href]="'tel:' + e.mobile">{{ e.mobile }}</a> @if (e.email) { · <a [href]="'mailto:' + e.email">{{ e.email }}</a> }</p>
        <p>{{ e.message }}</p>
        @if (e.handled) { <span class="muted small">Handled</span> } @else { <button type="button" class="btn btn--secondary btn--sm" (click)="handled(e)">Mark handled</button> }
      </article>
    } @empty { <p class="muted">No forms received yet.</p> }
  `,
})
export class AdminEnquiries implements OnInit {
  private readonly http = inject(HttpClient);
  protected readonly items = signal<Enquiry[]>([]);
  protected readonly error = signal('');
  ngOnInit(): void {
    this.http.get<Enquiry[]>('/api/admin/enquiries').subscribe({ next: l => this.items.set(l), error: e => this.error.set(friendlyError(e)) });
  }
  protected handled(e: Enquiry): void {
    this.http.post(`/api/admin/enquiries/${e.id}/handled`, {}).subscribe({
      next: () => this.items.update(l => l.map(x => (x.id === e.id ? { ...x, handled: true } : x))),
      error: err => this.error.set(friendlyError(err)),
    });
  }
}
