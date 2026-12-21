import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminApi } from './admin-api';
import { StatusPanel } from './admin-status-panel';
import { RequestDetail } from './admin.models';

const make = (o: Partial<RequestDetail> = {}): RequestDetail => ({
  id: 7, reference: 'MB-1', status: 'New', customerName: 'A', customerMobile: '9876543210', customerEmail: null, inspectedAmount: null, canReopen: false, city: 'Agra', createdAt: '', consentAcceptedAt: '', consentVersion: 'v1',
  estimatedAmount: 1000, finalOfferAmount: null, finalOfferReason: null, finalOfferAt: null, internalNotes: null,
  quote: {} as RequestDetail['quote'], photos: [], history: [], payments: [], totalPaid: 0, allowedStatuses: ['UnderReview', 'Rejected', 'Cancelled'], pickup: null, ...o,
});

async function setup(detail: RequestDetail) {
  const api = { changeStatus: vi.fn(() => of(make({ status: 'UnderReview' }))) };
  await TestBed.configureTestingModule({ imports: [StatusPanel], providers: [{ provide: AdminApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(StatusPanel);
  fixture.componentRef.setInput('detail', detail);
  const updated = vi.fn();
  fixture.componentInstance.updated.subscribe(updated);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const choose = async (v: string) => { const s = el.querySelector('select') as HTMLSelectElement; s.value = v; s.dispatchEvent(new Event('change')); await fixture.whenStable(); };
  const note = async (v: string) => { const t = el.querySelector('textarea') as HTMLTextAreaElement; t.value = v; t.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, choose, note, submit, updated };
}

describe('StatusPanel', () => {
  it('offers only the statuses the server allows', async () => {
    const { el } = await setup(make());
    const options = Array.from(el.querySelectorAll('option')).map(o => o.textContent?.trim());
    expect(options).toEqual(['Choose…', 'Under review', 'Rejected', 'Cancelled']);
  });

  it('changes status without a note when none is required', async () => {
    const { api, choose, submit, updated } = await setup(make());
    await choose('UnderReview');
    await submit();
    expect(api.changeStatus).toHaveBeenCalledWith(7, 'UnderReview', null);
    expect(updated).toHaveBeenCalledTimes(1);
  });

  it('insists on a reason for Rejected and Cancelled', async () => {
    const { api, el, choose, note, submit } = await setup(make());
    await choose('Rejected');
    await submit();
    expect(api.changeStatus).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Please write the reason.');
    await note('Phone reported stolen');
    await submit();
    expect(api.changeStatus).toHaveBeenCalledWith(7, 'Rejected', 'Phone reported stolen');
  });

  it('does nothing until a status is chosen', async () => {
    const { api, submit } = await setup(make());
    await submit();
    expect(api.changeStatus).not.toHaveBeenCalled();
  });

  it('shows a closed message when no changes are possible', async () => {
    const { el } = await setup(make({ status: 'Completed', allowedStatuses: [] }));
    expect(el.querySelector('form')).toBeNull();
    expect(el.textContent).toContain('This request is closed');
  });
});
