import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminApi } from './admin-api';
import { OfferPanel } from './admin-offer-panel';
import { RequestDetail, RequestStatus } from './admin.models';

const make = (o: Partial<RequestDetail> = {}): RequestDetail => ({
  id: 7, reference: 'MB-1', status: 'UnderReview', customerName: 'A', customerMobile: '9876543210', customerEmail: null, inspectedAmount: null, canReopen: false, city: 'Agra', createdAt: '', consentAcceptedAt: '', consentVersion: 'v1',
  estimatedAmount: 16160, finalOfferAmount: null, finalOfferReason: null, finalOfferAt: null, internalNotes: null,
  quote: {} as RequestDetail['quote'], photos: [], history: [], payments: [], totalPaid: 0, allowedStatuses: [], pickup: null, ...o,
});

async function setup(detail: RequestDetail) {
  const fresh = make({ status: 'OfferMade' as RequestStatus, finalOfferAmount: 15000 });
  const api = { setOffer: vi.fn(() => of(fresh)) };
  await TestBed.configureTestingModule({ imports: [OfferPanel], providers: [{ provide: AdminApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(OfferPanel);
  fixture.componentRef.setInput('detail', detail);
  const updated = vi.fn();
  fixture.componentInstance.updated.subscribe(updated);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const type = async (sel: string, v: string) => { const i = el.querySelector(sel) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, type, submit, updated, fixture };
}

describe('OfferPanel', () => {
  it('starts from the estimate when no offer exists', async () => {
    const { el } = await setup(make());
    expect((el.querySelector('input[type=number]') as HTMLInputElement).value).toBe('16160');
    expect(el.textContent).toContain('Make offer');
  });

  it('requires a reason when the offer differs from the estimate', async () => {
    const { api, el, type, submit } = await setup(make());
    await type('input[type=number]', '15000');
    expect(el.textContent).toContain('required: the offer is not equal to the estimate');
    await submit();
    expect(api.setOffer).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Please explain why the offer is different');
  });

  it('sends the offer and the reason, then reports the refreshed request', async () => {
    const { api, type, submit, updated } = await setup(make());
    await type('input[type=number]', '15000');
    await type('textarea', 'Battery weaker than described');
    await submit();
    expect(api.setOffer).toHaveBeenCalledWith(7, 15000, 'Battery weaker than described');
    expect(updated).toHaveBeenCalledTimes(1);
  });

  it('needs no reason when the offer equals the estimate', async () => {
    const { api, submit } = await setup(make());
    await submit();
    expect(api.setOffer).toHaveBeenCalledWith(7, 16160, null);
  });

  it('rejects zero and more than two decimals', async () => {
    const { api, type, submit, el } = await setup(make());
    await type('input[type=number]', '0');
    await submit();
    await type('input[type=number]', '100.123');
    await submit();
    expect(api.setOffer).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Enter an amount above zero');
  });

  it('locks the form once the offer was accepted', async () => {
    const { el } = await setup(make({ status: 'Accepted' }));
    expect(el.querySelector('form')).toBeNull();
    expect(el.textContent).toContain('can no longer be changed');
  });

  it('after inspection it starts from the inspected value and compares the offer with it', async () => {
    const { el, type, submit, api } = await setup(make({ inspectedAmount: 14200 }));
    expect((el.querySelector('input[type=number]') as HTMLInputElement).value).toBe('14200');
    expect(el.textContent).toContain('Inspected value');
    // an offer equal to the inspected value (even though it differs from the online estimate) needs no reason
    await submit();
    expect(api.setOffer).toHaveBeenCalledTimes(1);
    // a different offer needs a reason that names the inspected value
    await type('input[type=number]', '13000');
    expect(el.textContent).toContain('inspected value');
  });
});

