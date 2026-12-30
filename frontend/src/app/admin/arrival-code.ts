import { Component, OnInit, inject, input, signal } from '@angular/core';
import { SaleChecks } from '../core/api.models';
import { OpsApi } from './ops-api';
import { OtpBox } from './otp-box';

@Component({
  selector: 'app-arrival-code',
  imports: [OtpBox],
  template: `@if (checks()?.otpRequired) { <app-otp-box [base]="base()" purpose="Arrival" [verified]="checks()!.arrivalVerified" (done)="load()" /> }`,
})
export class ArrivalCode implements OnInit {
  readonly pickupId = input.required<number>();
  private readonly api = inject(OpsApi);
  protected readonly checks = signal<SaleChecks | null>(null);
  protected base(): string { return OpsApi.pickupBase(this.pickupId()); }
  ngOnInit(): void { this.load(); }
  load(): void { this.api.checks(this.base()).subscribe({ next: c => this.checks.set(c), error: () => undefined }); }
}
