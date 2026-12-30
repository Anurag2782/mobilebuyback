import { Component, OnInit, inject, input, signal, viewChild } from '@angular/core';
import { friendlyError } from '../core/api.service';
import { AdminManagementApi } from './admin-management-api';
import { BuySteps } from './buy-steps';
import { InspectionEvidenceSection } from './inspection-evidence';
import { Inspection } from './management.models';
import { OpsApi } from './ops-api';

/** The agent's step after the customer says yes: ID proof, then payment details and confirmation. */
@Component({
  selector: 'app-agent-buy',
  imports: [InspectionEvidenceSection, BuySteps],
  template: `
    @if (data(); as d) {
      <app-inspection-evidence mode="agent" [id]="pickupId()" [evidence]="d.evidence" [canEdit]="false" [canEditId]="d.canEditId" [showPhone]="false" (updated)="onUpdated($event)" />
    }
    @if (error()) { <div class="banner banner--error" role="alert">{{ error() }}</div> }
    <app-buy-steps [base]="base()" />
  `,
})
export class AgentBuy implements OnInit {
  readonly pickupId = input.required<number>();
  private readonly api = inject(AdminManagementApi);
  private readonly steps = viewChild(BuySteps);
  protected readonly data = signal<Inspection | null>(null);
  protected readonly error = signal('');
  protected base(): string { return OpsApi.pickupBase(this.pickupId()); }
  ngOnInit(): void {
    this.api.inspection('agent', this.pickupId()).subscribe({ next: d => this.data.set(d), error: e => this.error.set(friendlyError(e)) });
  }
  protected onUpdated(d: Inspection): void { this.data.set(d); this.steps()?.load(); }
}
