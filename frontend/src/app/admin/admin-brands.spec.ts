import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminBrands } from './admin-brands';
import { BrandAdmin } from './management.models';

const brand = (o: Partial<BrandAdmin> = {}): BrandAdmin => ({ id: 1, name: 'Apple', slug: 'apple', isActive: true, imageUrl: null, sortOrder: 1, modelCount: 3, ...o });

async function setup(brands: BrandAdmin[], extra: Record<string, unknown> = {}) {
  const api = { brands: vi.fn(() => of(brands)), saveBrand: vi.fn(() => of(brand())), deleteBrand: vi.fn(() => of(undefined)), ...extra };
  await TestBed.configureTestingModule({ imports: [AdminBrands], providers: [{ provide: AdminManagementApi, useValue: api }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminBrands);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const click = async (text: string) => { (Array.from(el.querySelectorAll('button')).find(b => b.textContent?.trim() === text) as HTMLButtonElement).click(); await fixture.whenStable(); };
  const type = async (sel: string, v: string) => { const i = el.querySelector(sel) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { api, el, click, type, submit };
}

describe('AdminBrands', () => {
  afterEach(() => vi.unstubAllGlobals());

  it('lists brands with model counts and hidden status', async () => {
    const { el } = await setup([brand(), brand({ id: 2, name: 'Nokia', isActive: false, modelCount: 0 })]);
    expect(el.textContent).toContain('Apple');
    expect(el.textContent).toContain('Hidden');
    expect(el.querySelectorAll('tbody tr').length).toBe(2);
  });

  it('shows an empty message', async () => {
    const { el } = await setup([]);
    expect(el.textContent).toContain('No brands yet');
  });

  it('adds a brand and reloads the list', async () => {
    const { api, click, type, submit } = await setup([brand()]);
    await click('Add brand');
    await type('input[formControlName=name]', '  Samsung ');
    await submit();
    expect(api.saveBrand).toHaveBeenCalledWith(null, { name: '  Samsung ', sortOrder: 2, isActive: true });
    expect(api.brands).toHaveBeenCalledTimes(2);
  });

  it('does not save an empty name', async () => {
    const { api, click, submit, el } = await setup([brand()]);
    await click('Add brand');
    await submit();
    expect(api.saveBrand).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Enter the brand name.');
  });

  it('treats a name of only spaces as empty', async () => {
    const { api, click, type, submit } = await setup([brand()]);
    await click('Add brand');
    await type('input[formControlName=name]', '   ');
    await submit();
    expect(api.saveBrand).not.toHaveBeenCalled();
  });

  it('shows the server message when the brand already exists', async () => {
    const err = new HttpErrorResponse({ status: 409, error: { detail: 'A brand named "Apple" already exists.' } });
    const { click, type, submit, el } = await setup([brand()], { saveBrand: vi.fn(() => throwError(() => err)) });
    await click('Add brand'); await type('input[formControlName=name]', 'Apple'); await submit();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('already exists');
  });

  it('asks before deleting and only deletes when confirmed', async () => {
    const { api, click } = await setup([brand()]);
    vi.stubGlobal('confirm', vi.fn(() => false));
    await click('Delete');
    expect(api.deleteBrand).not.toHaveBeenCalled();
    vi.stubGlobal('confirm', vi.fn(() => true));
    await click('Delete');
    expect(api.deleteBrand).toHaveBeenCalledWith(1);
  });
});
