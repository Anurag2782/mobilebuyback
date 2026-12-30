import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminVariants } from './admin-variants';
import { DeviceAdmin, VariantAdmin } from './management.models';

const device: DeviceAdmin = { id: 5, brandId: 1, brandName: 'Apple', name: 'iPhone 13', slug: 'iphone-13', releaseYear: 2021, description: null, isActive: true, variantCount: 2, imageUrl: null };
const variant = (o: Partial<VariantAdmin> = {}): VariantAdmin => ({ id: 9, deviceModelId: 5, modelName: 'iPhone 13', brandName: 'Apple', ramGb: 4, storageGb: 128, baseBuybackValue: 30000, baseValueUpdatedAt: '2026-06-01T10:00:00Z', isActive: true, ...o });

async function setup(variants: VariantAdmin[], extra: Record<string, unknown> = {}) {
  const api = { devices: vi.fn(() => of([device])), variantsPage: vi.fn(() => of({ items: variants, page: 1, pageSize: 25, totalCount: variants.length, totalPages: 1 })), saveVariant: vi.fn(() => of(variant())), deleteVariant: vi.fn(() => of(undefined)), ...extra };
  await TestBed.configureTestingModule({ imports: [AdminVariants], providers: [{ provide: AdminManagementApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminVariants);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const click = async (text: string) => { (Array.from(el.querySelectorAll('button')).find(b => b.textContent?.trim() === text) as HTMLButtonElement).click(); await fixture.whenStable(); };
  const type = async (name: string, v: string) => { const i = el.querySelector(`input[formControlName=${name}]`) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, click, type, submit };
}

describe('AdminVariants', () => {
  it('shows prices in rupees and flags versions with no price', async () => {
    const { el } = await setup([variant(), variant({ id: 10, storageGb: 256, baseBuybackValue: 0 })]);
    const text = (el.textContent ?? '').replace(/\u00a0/g, ' ');
    expect(text).toContain('₹30,000');
    expect(text).toContain('Not buying yet');
  });

  it('saves a new version with its base price', async () => {
    const { api, click, type, submit } = await setup([variant()]);
    await click('Add version');
    await type('baseBuybackValue', '28500');
    await submit();
    expect(api.saveVariant).toHaveBeenCalledWith(null, { deviceModelId: 5, ramGb: 4, storageGb: 128, baseBuybackValue: 28500, isActive: true });
  });

  it('blocks impossible RAM, storage and negative prices', async () => {
    const { api, click, type, submit, el } = await setup([variant()]);
    await click('Add version');
    await type('ramGb', '0'); await type('storageGb', '2'); await type('baseBuybackValue', '-5');
    await submit();
    expect(api.saveVariant).not.toHaveBeenCalled();
    expect(el.textContent).toContain('RAM must be 1 to 64 GB.');
    expect(el.textContent).toContain('Storage must be 4 to 4096 GB.');
  });

  it('rejects more than two decimals in the price', async () => {
    const { api, click, type, submit } = await setup([variant()]);
    await click('Add version');
    await type('baseBuybackValue', '100.555');
    await submit();
    expect(api.saveVariant).not.toHaveBeenCalled();
  });

  it('edits the price of an existing version', async () => {
    const { api, click, type, submit } = await setup([variant()]);
    await click('Edit');
    await type('baseBuybackValue', '27000');
    await submit();
    expect(api.saveVariant).toHaveBeenCalledWith(9, expect.objectContaining({ baseBuybackValue: 27000, ramGb: 4 }));
  });

  it('shows why a change was refused', async () => {
    const err = new HttpErrorResponse({ status: 409, error: { detail: 'Customers already have requests for this version.' } });
    const { click, submit, el } = await setup([variant()], { saveVariant: vi.fn(() => throwError(() => err)) });
    await click('Edit'); await submit();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('already have requests');
  });
});
