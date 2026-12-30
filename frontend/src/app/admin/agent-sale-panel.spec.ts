import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AgentSalePanel } from './agent-sale-panel';
import { AgentBuy } from './agent-id-proof';
import { Component, input } from '@angular/core';

/** The ID and payment step has its own requests; these tests cover the sale panel itself. */
@Component({ selector: 'app-agent-buy', template: '' })
class NoBuyStep { readonly pickupId = input.required<number>(); }
import { AgentSale } from './management.models';

const sale = (o: Partial<AgentSale> = {}): AgentSale => ({
  requestId: 7, reference: 'MB-1', status: 'UnderReview', canBuy: true, estimatedAmount: 16160, inspectedAmount: 14200, inspectionCompleted: true,
  finalOfferAmount: null, finalOfferReason: null, maxOffer: null, totalPaid: 0, payments: [], allowedStatuses: ['Accepted', 'Rejected', 'Cancelled'],
  billNumber: null, billEmailed: false, billEmailError: null, customerEmail: 'asha@example.com', canReopen: false, reopenUntil: null, ...o,
});

async function setup(first: AgentSale, extra: Record<string, unknown> = {}) {
  const stub = {
    agentSale: vi.fn(() => of(first)), agentSaleOffer: vi.fn(() => of(sale({ status: 'OfferMade', finalOfferAmount: 14200 }))),
    agentSaleStatus: vi.fn(() => of(sale({ status: 'Accepted', finalOfferAmount: 14200 }))), agentSalePayment: vi.fn(() => of(sale({ status: 'Accepted', finalOfferAmount: 14200, totalPaid: 14200 }))),
    agentSaleBill: vi.fn(() => of(sale({ status: 'Completed', billNumber: 'MB/2026-27/00001', billEmailed: true }))), ...extra,
  };
  TestBed.overrideComponent(AgentSalePanel, { remove: { imports: [AgentBuy] }, add: { imports: [NoBuyStep] } });
  await TestBed.configureTestingModule({ imports: [AgentSalePanel], providers: [{ provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  const f = TestBed.createComponent(AgentSalePanel);
  f.componentRef.setInput('pickupId', 5);
  await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  const button = (t: string) => (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes(t));
  const type = async (name: string, v: string) => { const i = el.querySelector(`[name=${name}]`) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await f.whenStable(); };
  const click = async (t: string) => { button(t)!.click(); await f.whenStable(); };
  return { stub, el, f, button, type, click };
}

describe('AgentSalePanel: buying the phone at the door', () => {
  it('shows nothing about prices when the owner has switched agent buying off', async () => {
    const { el, stub } = await setup(sale({ canBuy: false, estimatedAmount: 0, inspectedAmount: null, allowedStatuses: [] }));
    expect(el.textContent).toContain('has not allowed agents to buy'); expect(el.textContent).not.toContain('Online estimate'); expect(el.querySelector('input')).toBeNull();
    expect(stub.agentSaleOffer).not.toHaveBeenCalled();
  });

  it('asks to finish the inspection before an offer can be made', async () => {
    const { el, button } = await setup(sale({ inspectionCompleted: false, inspectedAmount: null }));
    expect(el.textContent).toContain('Complete the inspection above'); expect(button('Make offer')).toBeUndefined();
  });

  it('starts the offer at the inspected value and needs a reason only when the agent offers something else', async () => {
    const { el, stub, type, click, button } = await setup(sale());
    expect((el.querySelector('[name=offer]') as HTMLInputElement).value).toBe('14200');
    expect(el.textContent).toContain('Inspected value'); expect(el.textContent).toContain('(optional)');
    await type('offer', '13000'); expect(el.textContent).toContain('required: the offer is not the inspected value');
    await type('reason', 'Customer agreed to less for the scratches');
    await click('Make offer');
    expect(stub.agentSaleOffer).toHaveBeenCalledWith(5, 13000, 'Customer agreed to less for the scratches');
    expect(button('Customer agrees')).toBeTruthy();
  });

  it('mentions the limit the owner set for the agent', async () => {
    const { el } = await setup(sale({ maxOffer: 20000 }));
    expect(el.textContent).toContain('The most you can offer on your own is');
  });

  it('records that the customer agrees, and a refusal needs a reason', async () => {
    const { stub, click, button, type } = await setup(sale({ status: 'OfferMade', finalOfferAmount: 14200 }));
    expect(button('Customer says no')!.disabled).toBe(true);
    await type('declineNote', 'Wants more money'); expect(button('Customer says no')!.disabled).toBe(false);
    await click('Customer agrees');
    expect(stub.agentSaleStatus).toHaveBeenCalledWith(5, 'Accepted', null);
  });

  it('takes a cash payment for the rest of the amount', async () => {
    const { el, stub, click } = await setup(sale({ status: 'Accepted', finalOfferAmount: 14200, totalPaid: 4200 }));
    expect((el.querySelector('[name=payAmount]') as HTMLInputElement).value).toBe('10000');
    expect(el.querySelector('[name=payRef]')).toBeNull();                     // no reference for cash
    await click('Record payment');
    expect(stub.agentSalePayment).toHaveBeenCalledWith(5, { amount: 10000, method: 'Cash', paymentReference: null, paidAt: null, notes: null });
  });

  it('asks for a payment reference for UPI and sends it', async () => {
    const { el, stub, click, type, f } = await setup(sale({ status: 'Accepted', finalOfferAmount: 14200, totalPaid: 0 }));
    const sel = el.querySelector('[name=payMethod]') as HTMLSelectElement; sel.value = 'Upi'; sel.dispatchEvent(new Event('change')); await f.whenStable();
    expect(el.querySelector('[name=payRef]')).toBeTruthy();
    await type('payRef', 'UPI-DEMO-001');
    await click('Record payment');
    expect(stub.agentSalePayment).toHaveBeenCalledWith(5, { amount: 14200, method: 'Upi', paymentReference: 'UPI-DEMO-001', paidAt: null, notes: null });
  });

  it('offers to complete the purchase once it is paid in full', async () => {
    const { el, click, stub } = await setup(sale({ status: 'Accepted', finalOfferAmount: 14200, totalPaid: 14200 }));
    expect(el.textContent).toContain('Paid in full'); expect(el.querySelector('[name=payAmount]')).toBeNull();
    await click('Complete the purchase');
    expect(stub.agentSaleStatus).toHaveBeenCalledWith(5, 'Completed', null);
  });

  it('after completion shows the bill number and sends it (unchanged address sends nothing extra)', async () => {
    const { el, click, stub } = await setup(sale({ status: 'Completed', finalOfferAmount: 14200, totalPaid: 14200, billNumber: 'MB/2026-27/00001', billEmailError: 'The email server refused the message.' }));
    expect(el.textContent).toContain('Purchase complete'); expect(el.textContent).toContain('MB/2026-27/00001'); expect(el.textContent).toContain('Bill not sent');
    await click('Email the bill');
    expect(stub.agentSaleBill).toHaveBeenCalledWith(5, null);
  });
});
