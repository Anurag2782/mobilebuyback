import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ApiService } from '../core/api.service';
import { Quote } from '../core/api.models';
import { SellFlow } from '../core/sell-flow';
import { Estimate } from './estimate';

const baseQuote: Quote = {
  variantId: 1, brand: 'Apple', model: 'iPhone 13', ramGb: 4, storageGb: 128, outcome: 'Estimated', baseValue: 18000,
  deductions: [{ question: 'Screen', label: 'Minor scratches', amount: 900 }], bonuses: [{ question: 'Warranty', label: 'Active', amount: 500 }],
  totalDeductions: 900, totalBonuses: 500, estimatedValue: 17600, warnings: [], ineligibleReasons: [],
  deductionCapApplied: false, bonusCapApplied: false, disclaimer: 'Indicative only.',
};

async function render(calc: () => unknown) {
  await TestBed.configureTestingModule({
    imports: [Estimate],
    providers: [provideRouter([]), { provide: ApiService, useValue: { calculate: calc } }],
  }).compileComponents();
  const flow = TestBed.inject(SellFlow);
  flow.variant.set({ id: 1, ramGb: 4, storageGb: 128, label: 'x' });
  flow.optionIds.set([1]);
  const fixture = TestBed.createComponent(Estimate);
  await fixture.whenStable();
  return { fixture, el: fixture.nativeElement as HTMLElement, flow };
}

describe('Estimate page', () => {
  it('shows the server estimate and how it was worked out', async () => {
    const { el, flow } = await render(() => of(baseQuote));
    const text = (el.textContent ?? '').replace(/\u00a0/g, ' ');
    expect(text).toContain('₹17,600');
    expect(text).toContain('Minor scratches');
    expect(text).toContain('Indicative only.');
    expect(flow.quote()).toEqual(baseQuote);
  });

  it('shows a manual inspection warning when needed', async () => {
    const { el } = await render(() => of({ ...baseQuote, outcome: 'ManualReviewRequired', warnings: ['Check battery in person.'] }));
    expect(el.textContent).toContain('Manual inspection needed');
    expect(el.textContent).toContain('Check battery in person.');
  });

  it('shows reasons, no price and no continue button for an ineligible phone', async () => {
    const { el } = await render(() => of({ ...baseQuote, outcome: 'Ineligible', estimatedValue: null, ineligibleReasons: ['iCloud lock must be removed.'] }));
    expect(el.textContent).toContain('iCloud lock must be removed.');
    expect(el.querySelector('.price')).toBeNull();
    expect(el.textContent).not.toContain('Continue: submit my request');
  });

  it('shows an error with a retry button when the server fails', async () => {
    const { el } = await render(() => throwError(() => new Error('boom')));
    expect(el.querySelector('[role="alert"]')).not.toBeNull();
    expect(el.textContent).toContain('Try again');
  });
});
