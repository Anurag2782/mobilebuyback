import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminPricingHistory } from './admin-pricing-history';
import { Paged } from './admin.models';
import { PricingAudit } from './management.models';

const entry = (o: Partial<PricingAudit> = {}): PricingAudit => ({ id: 1, pricingRuleId: 4, action: 'Updated', changedByAdminId: 1, at: '2026-06-01T10:00:00Z', beforeJson: '{"value":5}', afterJson: '{"value":7}', pricingVersionAfter: 3, ...o });
const page = (items: PricingAudit[], p = 1, total = items.length): Paged<PricingAudit> => ({ items, page: p, pageSize: 20, totalCount: total, totalPages: Math.ceil(total / 20) });

async function setup(result: Paged<PricingAudit>) {
  const audit = vi.fn(() => of(result));
  await TestBed.configureTestingModule({ imports: [AdminPricingHistory], providers: [{ provide: AdminManagementApi, useValue: { audit } }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminPricingHistory);
  await fixture.whenStable();
  return { audit, fixture, el: fixture.nativeElement as HTMLElement };
}

describe('AdminPricingHistory', () => {
  it('describes each change and shows before and after values', async () => {
    const { el } = await setup(page([entry(), entry({ id: 2, action: 'BaseValueChanged', pricingRuleId: null }), entry({ id: 3, action: 'SettingsChanged', pricingRuleId: null, beforeJson: null })]));
    expect(el.textContent).toContain('Rule changed');
    expect(el.textContent).toContain('Base price changed');
    expect(el.textContent).toContain('Limits changed');
    expect(el.querySelector('pre')?.textContent).toContain('"value": 5');
  });

  it('shows an empty message when nothing was changed yet', async () => {
    const { el } = await setup(page([]));
    expect(el.textContent).toContain('No pricing changes recorded yet.');
  });

  it('pages through older changes', async () => {
    const { audit, fixture, el } = await setup(page([entry()], 1, 45));
    expect(el.textContent).toContain('Page 1 of 3');
    (Array.from(el.querySelectorAll('button')).find(b => b.textContent?.trim() === 'Older') as HTMLButtonElement).click();
    await fixture.whenStable();
    expect(audit).toHaveBeenLastCalledWith(2);
  });
});
