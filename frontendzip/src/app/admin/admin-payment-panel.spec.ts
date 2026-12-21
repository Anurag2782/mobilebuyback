import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminApi } from './admin-api';
import { PaymentPanel } from './admin-payment-panel';
import { RequestDetail } from './admin.models';

const make = (o: Partial<RequestDetail> = {}): RequestDetail => ({
  id: 7, reference: 'MB-1', status: 'Accepted', customerName: 'A', customerMobile: '9876543210', customerEmail: null, inspectedAmount: null, canReopen: false, city: 'Agra', createdAt: '', consentAcceptedAt: '', consentVersion: 'v1',
  estimatedAmount: 16160, finalOfferAmount: 15000, finalOfferReason: null, finalOfferAt: null, internalNotes: null,
  quote: {} as RequestDetail['quote'], photos: [], history: [], payments: [], totalPaid: 0, allowedStatuses: ['Completed', 'Cancelled'], pickup: null, ...o,
});

async function setup(detail: RequestDetail) {
  const api = { addPayment: vi.fn(() => of(make({ totalPaid: 5000 }))) };
  await TestBed.configureTestingModule({ imports: [PaymentPanel], providers: [{ provide: AdminApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(PaymentPanel);
  fixture.componentRef.setInput('detail', detail);
  const updated = vi.fn();
  fixture.componentInstance.updated.subscribe(updated);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const type = async (sel: string, v: string) => { const i = el.querySelector(sel) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const method = async (v: string) => { const s = el.querySelector('select') as HTMLSelectElement; s.value = v; s.dispatchEvent(new Event('change')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, type, method, submit, updated };
}

describe('PaymentPanel', () => {
  it('pre-fills the amount with what is still unpaid', async () => {
    const { el } = await setup(make({ totalPaid: 4000 }));
    expect((el.querySelector('input[type=number]') as HTMLInputElement).value).toBe('11000');
    expect((el.textContent ?? '').replace(/\u00a0/g, ' ')).toContain('₹11,000');
  });

  it('records a cash payment', async () => {
    const { api, type, submit, updated } = await setup(make());
    await type('input[type=number]', '5000');
    await submit();
    expect(api.addPayment).toHaveBeenCalledWith(7, { amount: 5000, method: 'Cash', paymentReference: null, paidAt: null, notes: null });
    expect(updated).toHaveBeenCalledTimes(1);
  });

  it('requires a reference for UPI and bank transfer', async () => {
    const { api, el, method, submit, type } = await setup(make());
    await method('Upi');
    await submit();
    expect(api.addPayment).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Enter the UPI or bank reference number.');
    await type('input[maxlength="100"]', 'UPI-9001');
    await submit();
    expect(api.addPayment).toHaveBeenCalledWith(7, expect.objectContaining({ method: 'Upi', paymentReference: 'UPI-9001', amount: 15000 }));
  });

  it('blocks paying more than the remaining amount', async () => {
    const { api, type, submit } = await setup(make({ totalPaid: 4000 }));
    await type('input[type=number]', '12000');
    await submit();
    expect(api.addPayment).not.toHaveBeenCalled();
  });

  it('hides the form until the offer is accepted', async () => {
    const { el } = await setup(make({ status: 'OfferMade' }));
    expect(el.querySelector('form')).toBeNull();
    expect(el.textContent).toContain('after the customer accepts');
  });

  it('hides the form and lists payments once fully paid', async () => {
    const { el } = await setup(make({ totalPaid: 15000, payments: [{ id: 1, amount: 15000, method: 'Cash', paymentReference: null, paidAt: '2026-06-01T10:00:00Z', notes: null }] }));
    expect(el.querySelector('form')).toBeNull();
    expect((el.textContent ?? '').replace(/\u00a0/g, ' ')).toContain('₹15,000 · Cash');
  });
});
