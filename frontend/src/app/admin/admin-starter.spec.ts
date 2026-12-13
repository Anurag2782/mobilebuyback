import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminStarter } from './admin-starter';
import { BrandVisibility, StarterPreview } from './management.models';

const vis = (o: Partial<BrandVisibility> = {}): BrandVisibility => ({ brandId: 1, brand: 'Apple', models: 10, variants: 30, visible: 0, hidden: 30, hiddenWithoutPrice: 0, ...o });
const row = (n: number, brand: string, model: string, price: number) => ({ rowNumber: n, brand, model, ramGb: 8, storageGb: 128, newValue: price, oldValue: null, action: 'Create' as const, messages: [] });
const preview = (o: Partial<StarterPreview> = {}): StarterPreview => ({
  fileErrors: [], alreadyInCatalogue: 0, totalInStarterList: 495,
  summary: { total: 3, created: 3, updated: 0, unchanged: 0, errors: 0, newBrands: 2, newModels: 3 },
  rows: [row(2, 'Apple', 'iPhone 13', 25100), row(3, 'Apple', 'iPhone 15', 34500), row(4, 'Samsung', 'Galaxy S24', 24700)], ...o,
});

async function setup(api: Record<string, unknown> = {}) {
  const stub = {
    visibility: vi.fn(() => of([vis()])), setVisibility: vi.fn(() => of([vis({ visible: 30, hidden: 0 })])),
    starterPreview: vi.fn(() => of(preview())), starterApply: vi.fn(() => of({ created: 3, updated: 0, unchanged: 0, newBrands: 2, newModels: 3 })), ...api,
  };
  await TestBed.configureTestingModule({ imports: [AdminStarter], providers: [{ provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  const f = TestBed.createComponent(AdminStarter); await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  const button = (t: string) => (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes(t))!;
  const setPercent = async (v: string) => { const i = el.querySelector('input[name=percent]') as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await f.whenStable(); };
  return { stub, el, button, setPercent, f };
}

describe('AdminStarter', () => {
  it('says plainly that the prices are estimates and that everything starts hidden', async () => {
    const { el } = await setup();
    expect(el.textContent).toContain('rough estimates'); expect(el.textContent).toContain('not market prices'); expect(el.textContent).toContain('hidden');
  });

  it('previews with the chosen price level and shows a summary per brand, without adding anything', async () => {
    const { stub, el, button, setPercent, f } = await setup();
    await setPercent('90'); button('Show me what would be added').click(); await f.whenStable();
    expect(stub.starterPreview).toHaveBeenCalledWith(0.9);
    expect(stub.starterApply).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Preview: nothing has been added yet');
    expect(el.textContent).toContain('3 phone version(s) would be added');
    expect(el.textContent).toContain('iPhone 13');
  });

  it('refuses a price level outside 50-150 without calling the server', async () => {
    const { stub, el, button, setPercent, f } = await setup();
    await setPercent('300'); button('Show me what would be added').click(); await f.whenStable();
    expect(stub.starterPreview).not.toHaveBeenCalled(); expect(el.textContent).toContain('between 50 and 150');
  });

  it('adds the phones only after the owner clicks the add button, then confirms they are hidden', async () => {
    const { stub, el, button, f } = await setup();
    button('Show me what would be added').click(); await f.whenStable();
    button('Add 3 phone version(s)').click(); await f.whenStable();
    expect(stub.starterApply).toHaveBeenCalledWith(1);
    expect(el.textContent).toContain('3 phone version(s) added'); expect(stub.visibility).toHaveBeenCalledTimes(2);
  });

  it('tells the owner when nothing is left to add, and shows how many were skipped', async () => {
    const { el, button, f } = await setup({ starterPreview: vi.fn(() => of(preview({ rows: [], alreadyInCatalogue: 495, summary: { total: 0, created: 0, updated: 0, unchanged: 0, errors: 0, newBrands: 0, newModels: 0 } }))) });
    button('Show me what would be added').click(); await f.whenStable();
    expect(el.textContent).toContain('already in your catalogue'); expect(el.textContent).toContain('495');
  });

  it('shows brands with how many versions customers can see and publishes a brand with one click', async () => {
    const { stub, el, button, f } = await setup();
    expect(el.textContent).toContain('Apple'); expect(el.textContent).toContain('0 of 30');
    button('Show all').click(); await f.whenStable();
    expect(stub.setVisibility).toHaveBeenCalledWith(1, true);
    expect(el.textContent).toContain('30 of 30');
  });

  it('does not offer to show versions that have no price', async () => {
    const { button } = await setup({ visibility: vi.fn(() => of([vis({ visible: 0, hidden: 5, hiddenWithoutPrice: 5, variants: 5 })])) });
    expect(button('Show all').disabled).toBe(true);
  });
});
