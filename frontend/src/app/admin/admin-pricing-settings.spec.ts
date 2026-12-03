import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminPricingSettings } from './admin-pricing-settings';
import { PricingSettings } from './management.models';

const settings: PricingSettings = { maxDeductionPercent: 70, maxDeductionAmount: null, maxBonusPercent: 10, maxBonusAmount: 1000, minimumEstimateAmount: 0, percentageBonusesEnabled: true, pricingVersion: 4, disclaimer: 'Indicative only.' };

async function setup() {
  const api = { settings: vi.fn(() => of(settings)), saveSettings: vi.fn(() => of({ ...settings, pricingVersion: 5 })) };
  await TestBed.configureTestingModule({ imports: [AdminPricingSettings], providers: [{ provide: AdminManagementApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminPricingSettings);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const type = async (name: string, v: string) => { const i = el.querySelector(`[formControlName=${name}]`) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, type, submit };
}

describe('AdminPricingSettings', () => {
  it('shows the current limits and pricing version', async () => {
    const { el } = await setup();
    expect(el.textContent).toContain('Current pricing version: 4');
    expect((el.querySelector('[formControlName=maxDeductionPercent]') as HTMLInputElement).value).toBe('70');
    expect((el.querySelector('[formControlName=maxBonusAmount]') as HTMLInputElement).value).toBe('1000');
  });

  it('saves changed limits and shows the new version', async () => {
    const { api, el, type, submit } = await setup();
    await type('maxDeductionPercent', '60');
    await type('maxDeductionAmount', '');
    await submit();
    expect(api.saveSettings).toHaveBeenCalledWith({ maxDeductionPercent: 60, maxDeductionAmount: null, maxBonusPercent: 10, maxBonusAmount: 1000, minimumEstimateAmount: 0, percentageBonusesEnabled: true, disclaimer: 'Indicative only.' });
    expect(el.textContent).toContain('Limits saved.');
    expect(el.textContent).toContain('Current pricing version: 5');
  });

  it('will not save a deduction limit above 100%', async () => {
    const { api, type, submit } = await setup();
    await type('maxDeductionPercent', '150');
    await submit();
    expect(api.saveSettings).not.toHaveBeenCalled();
  });

  it('requires a disclaimer', async () => {
    const { api, type, submit } = await setup();
    await type('disclaimer', '  ');
    await submit();
    expect(api.saveSettings).not.toHaveBeenCalled();
  });
});
