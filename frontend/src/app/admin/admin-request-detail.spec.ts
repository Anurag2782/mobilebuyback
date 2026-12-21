import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { StatusPanel } from './admin-status-panel';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { AdminApi } from './admin-api';
import { AdminRequestDetail } from './admin-request-detail';
import { RequestDetail } from './admin.models';

const detail: RequestDetail = {
  id: 7, reference: 'MB-2026-7KQ4XD', status: 'New', customerName: 'Asha Verma', customerMobile: '9876543210', customerEmail: null, inspectedAmount: null, canReopen: false, city: 'Agra',
  createdAt: '2026-06-01T10:00:00Z', consentAcceptedAt: '2026-06-01T10:00:00Z', consentVersion: '2026-06-v1',
  estimatedAmount: 16560, finalOfferAmount: null, finalOfferReason: null, finalOfferAt: null, internalNotes: 'Screen looks clean.',
  quote: {
    brandName: 'Apple', modelName: 'iPhone 13', ramGb: 4, storageGb: 128, baseValue: 18000, totalDeductions: 1440, totalBonuses: 0,
    finalEstimate: 16560, outcome: 'Estimated', pricingVersion: 3, calculatedAt: '2026-06-01T10:00:00Z',
    answers: [{ questionCode: 'screen', questionText: 'Screen condition?', optionCode: 'minor', optionLabel: 'Minor scratches' }],
    rules: [
      { ruleId: 1, ruleName: 'Screen - Minor scratches', kind: 'Deduction', valueKind: 'Percentage', ruleValue: 5, amount: 900, applied: true, note: null },
      { ruleId: 2, ruleName: 'Display - cracked', kind: 'Deduction', valueKind: 'Percentage', ruleValue: 20, amount: 0, applied: false, note: 'Not charged separately: overlaps' },
    ],
    warnings: [],
  },
  photos: [{ id: 5, originalFileName: 'front.jpg', contentType: 'image/jpeg', sizeBytes: 1000 }],
  history: [{ fromStatus: null, toStatus: 'New', note: 'Request submitted by customer', changedByAdminId: null, at: '2026-06-01T10:00:00Z' }],
  payments: [], totalPaid: 0, allowedStatuses: ['UnderReview', 'Rejected', 'Cancelled'], pickup: null,
};

async function setup() {
  URL.createObjectURL = vi.fn(() => 'blob:photo-1');
  URL.revokeObjectURL = vi.fn();
  const api = {
    request: vi.fn(() => of(detail)),
    photo: vi.fn(() => of(new Blob(['x'], { type: 'image/jpeg' }))),
    saveNotes: vi.fn(() => of(undefined)),
  };
  await TestBed.configureTestingModule({ imports: [AdminRequestDetail], providers: [provideRouter([]), { provide: AdminApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminRequestDetail);
  fixture.componentRef.setInput('id', '7');
  await fixture.whenStable();
  return { api, fixture, el: fixture.nativeElement as HTMLElement };
}

describe('AdminRequestDetail', () => {
  it('shows customer, the saved quote breakdown and the customer answers', async () => {
    const { api, el } = await setup();
    const text = (el.textContent ?? '').replace(/\u00a0/g, ' ');
    expect(api.request).toHaveBeenCalledWith(7);
    expect(text).toContain('MB-2026-7KQ4XD');
    expect(text).toContain('Asha Verma');
    expect(text).toContain('Screen - Minor scratches');
    expect(text).toContain('₹16,560');
    expect(text).toContain('Minor scratches');
    expect(text).toContain('Not charged separately: overlaps');
  });

  it('loads each photo through the authenticated API and shows it', async () => {
    const { api, el } = await setup();
    expect(api.photo).toHaveBeenCalledWith(7, 5);
    expect((el.querySelector('.thumbs img') as HTMLImageElement).getAttribute('src')).toBe('blob:photo-1');
  });

  it('saves internal notes', async () => {
    const { api, fixture, el } = await setup();
    const area = el.querySelector('textarea[aria-label="Internal notes"]') as HTMLTextAreaElement;
    expect(area.value).toBe('Screen looks clean.');
    area.value = 'Battery 86%. Frame straight.'; area.dispatchEvent(new Event('input'));
    (Array.from(el.querySelectorAll('button')).find(b => b.textContent?.includes('Save notes')) as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(api.saveNotes).toHaveBeenCalledWith(7, 'Battery 86%. Frame straight.');
    expect(el.textContent).toContain('Saved.');
  });

  it('shows the offer, status and payment sections', async () => {
    const { el } = await setup();
    expect(el.querySelector('app-offer-panel')).not.toBeNull();
    expect(el.querySelector('app-status-panel')).not.toBeNull();
    expect(el.querySelector('app-payment-panel')).not.toBeNull();
  });

  it('refreshes the page when a panel reports an updated request', async () => {
    const { fixture, el } = await setup();
    const panel = fixture.debugElement.query(By.directive(StatusPanel)).componentInstance as StatusPanel;
    panel.updated.emit({ ...detail, status: 'UnderReview', allowedStatuses: ['Rejected'] });
    await fixture.whenStable();
    expect(el.querySelector('.head .badge')?.textContent).toContain('Under review');
  });
});
