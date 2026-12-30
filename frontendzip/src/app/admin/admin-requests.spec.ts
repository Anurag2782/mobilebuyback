import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AdminApi } from './admin-api';
import { AdminRequests } from './admin-requests';
import { Paged, RequestListItem } from './admin.models';

const item: RequestListItem = {
  id: 7, reference: 'MB-2026-7KQ4XD', customerName: 'Asha Verma', customerMobile: '9876543210', city: 'Agra', device: 'Apple iPhone 13 4/128GB',
  estimatedAmount: 16160, finalOfferAmount: null, status: 'New', outcome: 'ManualReviewRequired', photoCount: 2, createdAt: '2026-06-01T10:00:00Z', hasPickup: false,
};
const page = (items: RequestListItem[], p = 1, total = items.length): Paged<RequestListItem> => ({ items, page: p, pageSize: 20, totalCount: total, totalPages: Math.ceil(total / 20) });

async function setup(result: Paged<RequestListItem>, status?: string) {
  const requests = vi.fn(() => of(result));
  await TestBed.configureTestingModule({ imports: [AdminRequests], providers: [provideRouter([]), { provide: AdminApi, useValue: { requests } }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminRequests);
  if (status) fixture.componentRef.setInput('status', status);
  await fixture.whenStable();
  return { requests, fixture, el: fixture.nativeElement as HTMLElement };
}

describe('AdminRequests', () => {
  it('lists requests with status, estimate and inspection flag', async () => {
    const { el } = await setup(page([item]));
    const text = (el.textContent ?? '').replace(/\u00a0/g, ' ');
    expect(text).toContain('MB-2026-7KQ4XD');
    expect(text).toContain('Asha Verma');
    expect(text).toContain('₹16,160');
    expect(text).toContain('needs inspection');
    expect(el.querySelector('.badge')?.textContent).toContain('New');
  });

  it('pre-selects the status coming from a dashboard tile', async () => {
    const { requests } = await setup(page([item]), 'UnderReview');
    expect(requests).toHaveBeenCalledWith(expect.objectContaining({ status: 'UnderReview', page: 1 }));
  });

  it('ignores an unknown status in the URL', async () => {
    const { requests } = await setup(page([item]), 'Hacked');
    expect(requests).toHaveBeenCalledWith(expect.objectContaining({ status: '' }));
  });

  it('shows an empty message when nothing matches', async () => {
    const { el } = await setup(page([]));
    expect(el.textContent).toContain('No requests match these filters.');
  });

  it('pages forward with the Next button', async () => {
    const { requests, fixture, el } = await setup(page([item], 1, 45));
    expect(el.textContent).toContain('Page 1 of 3');
    const next = Array.from(el.querySelectorAll('button')).find(b => b.textContent?.trim() === 'Next') as HTMLButtonElement;
    next.click();
    await fixture.whenStable();
    expect(requests).toHaveBeenLastCalledWith(expect.objectContaining({ page: 2 }));
  });
});
