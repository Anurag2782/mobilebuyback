import { FormControl, FormGroup } from '@angular/forms';
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminPricingRules, ruleFormProblems } from './admin-pricing-rules';
import { PricingRuleAdmin, QuestionAdmin } from './management.models';

const rule = (o: Partial<PricingRuleAdmin> = {}): PricingRuleAdmin => ({
  id: 1, conditionOptionId: 11, optionLabel: 'Minor scratches', questionText: 'Screen condition?', deviceModelId: null, deviceModelName: null,
  name: 'Screen - minor scratches', kind: 'Deduction', valueKind: 'Percentage', value: 5, overlapGroup: null, requiresConditionOptionId: null, requiresLabel: null,
  customerMessage: null, isActive: true, effectiveFrom: '2026-01-01T00:00:00Z', effectiveTo: null, updatedAt: '2026-01-01T00:00:00Z', ...o,
});
const questions: QuestionAdmin[] = [{ id: 1, code: 'screen', text: 'Screen condition?', helpText: null, category: 'Screen', selectionType: 'Single', showWhenOptionId: null, modelKeywords: null, isRequired: true, isActive: true, sortOrder: 1,
  options: [{ id: 11, questionId: 1, code: 'minor', label: 'Minor scratches', description: null, isActive: true, sortOrder: 1, ruleCount: 1 }, { id: 12, questionId: 1, code: 'icloud', label: 'iCloud lock', description: null, isActive: true, sortOrder: 2, ruleCount: 0 }] }];

async function setup(rules: PricingRuleAdmin[]) {
  const api = { questions: vi.fn(() => of(questions)), devices: vi.fn(() => of([])), rules: vi.fn(() => of(rules)), saveRule: vi.fn(() => of(rule())), deleteRule: vi.fn(() => of(undefined)) };
  await TestBed.configureTestingModule({ imports: [AdminPricingRules], providers: [{ provide: AdminManagementApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminPricingRules);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const click = async (text: string) => { (Array.from(el.querySelectorAll('button')).find(b => b.textContent?.trim() === text) as HTMLButtonElement).click(); await fixture.whenStable(); };
  const set = async (sel: string, v: string, evt = 'input') => { const i = el.querySelector(sel) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event(evt)); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, click, set, submit, fixture };
}

describe('ruleFormProblems', () => {
  const g = (v: Record<string, unknown>) => new FormGroup({ kind: new FormControl(v['kind']), valueKind: new FormControl(v['valueKind']), value: new FormControl(v['value']),
    customerMessage: new FormControl(v['customerMessage'] ?? ''), effectiveFrom: new FormControl(v['effectiveFrom'] ?? ''), effectiveTo: new FormControl(v['effectiveTo'] ?? '') });
  it('accepts a normal deduction', () => expect(ruleFormProblems(g({ kind: 'Deduction', valueKind: 'Percentage', value: 5 }))).toBeNull());
  it('needs a value above zero for deductions and bonuses', () => { expect(ruleFormProblems(g({ kind: 'Deduction', valueKind: 'Fixed', value: 0 }))).not.toBeNull(); expect(ruleFormProblems(g({ kind: 'Bonus', valueKind: 'Fixed', value: null }))).not.toBeNull(); });
  it('refuses percentages above 100 and extra decimals', () => { expect(ruleFormProblems(g({ kind: 'Deduction', valueKind: 'Percentage', value: 101 }))).not.toBeNull(); expect(ruleFormProblems(g({ kind: 'Deduction', valueKind: 'Fixed', value: 1.234 }))).not.toBeNull(); });
  it('needs a customer message for inspection and ineligible rules', () => { expect(ruleFormProblems(g({ kind: 'Ineligible', value: 0 }))).not.toBeNull(); expect(ruleFormProblems(g({ kind: 'ManualReview', value: 0, customerMessage: 'Check in person.' }))).toBeNull(); });
  it('needs the end date after the start date', () => expect(ruleFormProblems(g({ kind: 'Deduction', valueKind: 'Fixed', value: 5, effectiveFrom: '2026-05-01', effectiveTo: '2026-04-01' }))).not.toBeNull());
});

describe('AdminPricingRules', () => {
  it('describes each rule in plain words', async () => {
    const { el } = await setup([
      rule(), rule({ id: 2, kind: 'Bonus', valueKind: 'Fixed', value: 500, name: 'Warranty' }),
      rule({ id: 3, kind: 'ManualReview', value: 0, name: 'Swollen', customerMessage: 'Check battery.' }), rule({ id: 4, kind: 'Ineligible', value: 0, name: 'iCloud' }),
    ]);
    const text = (el.textContent ?? '').replace(/\u00a0/g, ' ');
    expect(text).toContain('− 5% of base');
    expect(text).toContain('+ ₹500');
    expect(text).toContain('Needs manual inspection');
    expect(text).toContain('Cannot be bought');
  });

  it('switches the form fields when the kind changes', async () => {
    const { el, click, set } = await setup([rule()]);
    await click('Add rule');
    expect(el.querySelector('input[formControlName=value]')).not.toBeNull();
    await set('select[formControlName=kind]', 'Ineligible', 'change');
    expect(el.querySelector('input[formControlName=value]')).toBeNull();
    expect(el.querySelector('input[formControlName=customerMessage]')).not.toBeNull();
  });

  it('will not save an ineligible rule without a customer message', async () => {
    const { api, el, click, set, submit } = await setup([rule()]);
    await click('Add rule');
    await set('input[formControlName=name]', 'iCloud lock');
    await set('select[formControlName=conditionOptionId]', '2: 12', 'change');
    await set('select[formControlName=kind]', 'Ineligible', 'change');
    await submit();
    expect(api.saveRule).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Write the message customers will see.');
  });

  it('saves a deduction with its value', async () => {
    const { api, click, set, submit } = await setup([rule()]);
    await click('Add rule');
    await set('input[formControlName=name]', 'Scratches');
    await set('select[formControlName=conditionOptionId]', '1: 11', 'change');
    await set('input[formControlName=value]', '7.5');
    await submit();
    expect(api.saveRule).toHaveBeenCalledWith(null, expect.objectContaining({ name: 'Scratches', kind: 'Deduction', valueKind: 'Percentage', value: 7.5, conditionOptionId: 11, isActive: true }));
  });

  it('refuses a percentage above 100', async () => {
    const { api, click, set, submit } = await setup([rule()]);
    await click('Add rule');
    await set('input[formControlName=name]', 'Too much');
    await set('select[formControlName=conditionOptionId]', '1: 11', 'change');
    await set('input[formControlName=value]', '150');
    await submit();
    expect(api.saveRule).not.toHaveBeenCalled();
  });

  it('turns a rule off with one click, keeping its other settings', async () => {
    const { api, click } = await setup([rule({ overlapGroup: 'display' })]);
    await click('Turn off');
    expect(api.saveRule).toHaveBeenCalledWith(1, expect.objectContaining({ isActive: false, overlapGroup: 'display', value: 5, kind: 'Deduction' }));
  });
});
