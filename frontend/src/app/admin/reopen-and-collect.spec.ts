import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { AdminApi } from './admin-api';
import { AdminManagementApi } from './admin-management-api';
import { AdminAuth } from './admin-auth';
import { AgentPickups } from './agent-pickups';
import { AgentSalePanel } from './agent-sale-panel';
import { StatusPanel } from './admin-status-panel';
import { AgentPickup, AgentSale } from './management.models';
import { RequestDetail } from './admin.models';

// ------------------------------------------------------------ agent: "Mark phone collected" validations
const pickup = { id: 5, addressLine: 'x', landmark: null, pincode: '244901', preferredDate: '2026-12-11', preferredSlotId: 'a', preferredSlotLabel: '10 AM', status: 'Confirmed' as const,
  confirmedDate: '2026-12-11', confirmedSlotId: 'a', confirmedSlotLabel: '10 AM', adminNote: null, confirmedAt: null, assignedAgentId: 3, assignedAgentName: 'Ravi', collectedByName: null, collectedAt: null };
const item = (o: Partial<AgentPickup> = {}): AgentPickup => ({ pickup, requestId: 9, reference: 'MB-1', customerName: 'Asha', customerMobile: '9876543210', device: 'iPhone 13',
  requestStatus: 'UnderReview', inspectionDone: true, arrived: false, collectBlockedReason: null, ...o });

async function agentSetup(items: AgentPickup[], extra: Record<string, unknown> = {}) {
  const stub = { agentPickups: vi.fn(() => of(items)), agentComplete: vi.fn(() => of(pickup)), agentClosePickup: vi.fn(() => of(pickup)), ...extra };
  await TestBed.configureTestingModule({ imports: [AgentPickups], providers: [provideRouter([]), { provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  TestBed.inject(AdminAuth).session.set({ token: 't', expiresAtUtc: new Date(Date.now() + 60_000).toISOString(), email: 'a', displayName: 'Ravi', role: 'PickupAgent' });
  const f = TestBed.createComponent(AgentPickups); await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  const button = (t: string) => (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes(t));
  return { stub, el, f, button };
}

describe('agent: Mark phone collected is validated', () => {
  it('is disabled, with the reason shown, until the inspection is complete', async () => {
    const { el, button } = await agentSetup([item({ inspectionDone: false, collectBlockedReason: 'Complete the inspection first: answers, phone photos and ID proof.' })]);
    expect(button('Mark phone collected')!.disabled).toBe(true);
    expect(el.textContent).toContain('Not yet: Complete the inspection first');
  });

  it('is enabled when nothing blocks it', async () => {
    const { el, button } = await agentSetup([item()]);
    expect(button('Mark phone collected')!.disabled).toBe(false);
    expect(el.textContent).not.toContain('Not yet:');
  });

  it('asks to finish the purchase first when agents buy and the customer has not agreed', async () => {
    const { el, button } = await agentSetup([item({ collectBlockedReason: "Finish the purchase first: make the offer and get the customer's agreement." })]);
    expect(button('Mark phone collected')!.disabled).toBe(true); expect(el.textContent).toContain('Finish the purchase first');
  });

  it('after the customer says no there is no collect button, only a way to close the pickup', async () => {
    const { el, button, stub, f } = await agentSetup([item({ requestStatus: 'Rejected', collectBlockedReason: 'The customer declined' })]);
    expect(button('Mark phone collected')).toBeUndefined();
    expect(el.textContent).toContain('The customer said no.');
    button('Close this pickup')!.click(); await f.whenStable();
    expect(stub.agentClosePickup).toHaveBeenCalledWith(5, null);
  });

  it('shows the server message if collecting is refused anyway', async () => {
    const err = new HttpErrorResponse({ status: 409, error: { title: 'Action not allowed', detail: 'x', errors: { pickup: ['Complete the inspection first: answers, phone photos and ID proof.'] } } });
    const { el, button, f } = await agentSetup([item()], { agentComplete: vi.fn(() => throwError(() => err)) });
    button('Mark phone collected')!.click(); await f.whenStable();
    (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes('Yes, I collected'))!.click(); await f.whenStable();
    expect(el.querySelector('.banner--error')).toBeTruthy();
  });
});

// ------------------------------------------------------------ agent: reopen a rejected offer
const sale = (o: Partial<AgentSale> = {}): AgentSale => ({
  requestId: 9, reference: 'MB-1', status: 'Rejected', canBuy: true, estimatedAmount: 16160, inspectedAmount: 14200, inspectionCompleted: true, finalOfferAmount: 14200, finalOfferReason: null,
  maxOffer: null, totalPaid: 0, payments: [], allowedStatuses: [], billNumber: null, billEmailed: false, billEmailError: null, customerEmail: null, canReopen: true, reopenUntil: '2026-12-14T10:00:00Z', ...o });

async function saleSetup(s: AgentSale) {
  const stub = { agentSale: vi.fn(() => of(s)), agentSaleReopen: vi.fn(() => of(sale({ status: 'UnderReview', canReopen: false }))) };
  await TestBed.configureTestingModule({ imports: [AgentSalePanel], providers: [{ provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  const f = TestBed.createComponent(AgentSalePanel); f.componentRef.setInput('pickupId', 5); await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  const button = (t: string) => (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes(t));
  const type = async (name: string, v: string) => { const i = el.querySelector(`[name=${name}]`) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await f.whenStable(); };
  return { stub, el, f, button, type };
}

describe('agent: reopening a rejected offer', () => {
  it('can reopen inside the allowed time, but only with a reason', async () => {
    const { el, button, type, stub, f } = await saleSetup(sale());
    expect(el.textContent).toContain('The customer said no.'); expect(el.textContent).toContain('You can reopen it until');
    expect(button('Reopen the offer')!.disabled).toBe(true);
    await type('reopenReason', "Tapped 'says no' by mistake");
    button('Reopen the offer')!.click(); await f.whenStable();
    expect(stub.agentSaleReopen).toHaveBeenCalledWith(5, "Tapped 'says no' by mistake");
  });

  it('cannot reopen after the time has passed: told to call the owner', async () => {
    const { el, button } = await saleSetup(sale({ canReopen: false }));
    expect(button('Reopen the offer')).toBeUndefined(); expect(el.textContent).toContain('Please call the owner');
  });
});

// ------------------------------------------------------------ owner: reopen a rejected request
const detail = (o: Partial<RequestDetail> = {}): RequestDetail => ({
  id: 7, reference: 'MB-1', status: 'Rejected', customerName: 'A', customerMobile: '9876543210', customerEmail: null, inspectedAmount: null, canReopen: true, city: 'Agra',
  createdAt: '2026-12-01T10:00:00Z', consentAcceptedAt: '2026-12-01T10:00:00Z', consentVersion: 'v1', estimatedAmount: 1000, finalOfferAmount: null, finalOfferReason: null, finalOfferAt: null,
  internalNotes: null, quote: {} as RequestDetail['quote'], photos: [], history: [], payments: [], totalPaid: 0, allowedStatuses: [], pickup: null, ...o } as RequestDetail);

describe('owner: reopening a rejected request', () => {
  async function ownerSetup(d: RequestDetail) {
    const api = { reopen: vi.fn(() => of(detail({ status: 'UnderReview', canReopen: false }))), changeStatus: vi.fn() };
    await TestBed.configureTestingModule({ imports: [StatusPanel], providers: [{ provide: AdminApi, useValue: api }] }).compileComponents();
    const f = TestBed.createComponent(StatusPanel); f.componentRef.setInput('detail', d);
    const updated = vi.fn(); f.componentInstance.updated.subscribe(updated);
    await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    return { api, el, f, updated, button: (t: string) => (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes(t)) };
  }

  it('shows a Reopen box for a rejected request, needs a reason, and reports the new state', async () => {
    const { api, el, f, updated, button } = await ownerSetup(detail());
    expect(el.textContent).toContain('you can reopen it'); expect(button('Reopen this request')!.disabled).toBe(true);
    const i = el.querySelector('input') as HTMLInputElement; i.value = 'Customer called back'; i.dispatchEvent(new Event('input')); await f.whenStable();
    button('Reopen this request')!.click(); await f.whenStable();
    expect(api.reopen).toHaveBeenCalledWith(7, 'Customer called back'); expect(updated).toHaveBeenCalledTimes(1);
  });

  it('shows no Reopen box for other requests', async () => {
    const { el, button } = await ownerSetup(detail({ status: 'Completed', canReopen: false }));
    expect(button('Reopen this request')).toBeUndefined(); expect(el.textContent).toContain('This request is closed');
  });
});
