import { Component, input } from '@angular/core';
import { StaffProfile } from '../core/api.models';

@Component({
  selector: 'app-staff-cards',
  template: `
    <div class="people">
      @for (p of people(); track p.id) {
        <div class="person">
          @if (p.photo) { <img [src]="p.photo" [alt]="'Photo of ' + p.name" /> } @else { <span class="person__none" aria-hidden="true">{{ p.name.charAt(0) }}</span> }
          <div><span class="muted small">{{ p.role }}</span><strong>{{ p.name }}</strong><span class="small">ID: {{ p.staffCode || 'not set' }}</span></div>
        </div>
      }
    </div>
  `,
})
export class StaffCards {
  readonly people = input.required<StaffProfile[]>();
}
