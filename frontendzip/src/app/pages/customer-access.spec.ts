import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ApiService } from '../core/api.service';
import { InvoiceView } from '../core/api.models';
import { Bill } from './bill';
import { Recover } from './recover';

const bill: InvoiceView = {
  documentTitle: 'Purchase Bill / Buyback Receipt', shopName: 'Phone Shop', shopAddress: 'Main Road, Agra', shopPhone: '9000000000', shopGstin: null,
  number: 'MB/2026-27/00001', issuedAt: '2026-12-10T08:00:00Z', reference: 'MB-2026-ABC234', customerName: 'Asha Verma', customerMobile: '9876543210', customerEmail: 'asha@example.com',
  city: 'Agra', device: 'Apple iPhone 13 (4GB/128GB)', condition: [{ label: 'Screen?', value: 'Minor scratches' }], amount: 15000,
  payments: [{ paidAt: '2026-12-10T08:00:00Z', method: 'Upi', reference: 'UPI-1', amount: 15000 }], collectedBy: 'Ravi', collectedAt: null, declaration: 'I confirm I am the owner.', idProof: 'PAN ABCDE1234F',
};

describe('Recover (forgotten reference number)', () => {
  async function setup(api: Partial<Record<'recoverStart' | 'recoverVerify', unknown>>) {
    await TestBed.configureTestingModule({ imports: [Recover], providers: [provideRouter([]), { provide: ApiService, useValue: api }] }).compileComponents();
    const f = TestBed.createComponent(Recover); await f.whenStable();
    const el = f.nativeElement as HTMLElement;
    const type = async (sel: string, v: string) => { const i = el.querySelector(sel) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await f.whenStable(); };
    const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await f.whenStable(); };
    return { el, type, submit };
  }

  it('does not call the server for an invalid mobile number', async () => {
    const api = { recoverStart: vi.fn(), recoverVerify: vi.fn() };
    const { type, submit, el } = await setup(api);
    await type('input[formControlName=mobile]', '12345'); await submit();
    expect(api.recoverStart).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Enter the 10-digit mobile number');
  });

  it('asks for a code, then lists the requests with links to track them and to the bill', async () => {
    const api = {
      recoverStart: vi.fn(() => of({ message: 'If this mobile number has a request with an email address, we have emailed a code.' })),
      recoverVerify: vi.fn(() => of({ mobile: '9876543210', requests: [{ reference: 'MB-2026-ABC234', device: 'Apple iPhone 13', status: 'Completed', createdAt: '2026-12-01T10:00:00Z', hasBill: true }] })),
    };
    const { type, submit, el } = await setup(api);
    await type('input[formControlName=mobile]', '98765 43210'); await submit();
    expect(api.recoverStart).toHaveBeenCalledWith('98765 43210');
    expect(el.textContent).toContain('emailed a code');
    await type('input[formControlName=code]', '042917'); await submit();
    expect(api.recoverVerify).toHaveBeenCalledWith('98765 43210', '042917');
    expect(el.textContent).toContain('MB-2026-ABC234');
    const links = Array.from(el.querySelectorAll('a')).map(a => a.getAttribute('href') ?? '');
    expect(links.some(h => h.startsWith('/track') && h.includes('reference=MB-2026-ABC234') && h.includes('mobile=9876543210'))).toBe(true);
    expect(links.some(h => h.startsWith('/bill'))).toBe(true);
  });

  it('shows the server message for a wrong code and stays on the code step', async () => {
    const api = {
      recoverStart: vi.fn(() => of({ message: 'sent' })),
      recoverVerify: vi.fn(() => throwError(() => new HttpErrorResponse({ status: 400, error: { title: 'Code not accepted', detail: 'That code is not correct or has expired. Please ask for a new one.' } }))),
    };
    const { type, submit, el } = await setup(api);
    await type('input[formControlName=mobile]', '9876543210'); await submit();
    await type('input[formControlName=code]', '111111'); await submit();
    expect(el.textContent).toContain('not correct or has expired');
    expect(el.querySelector('input[formControlName=code]')).toBeTruthy();
  });
});

describe('Bill page', () => {
  async function setup(inputs: Record<string, string>, api: unknown) {
    await TestBed.configureTestingModule({ imports: [Bill], providers: [provideRouter([]), { provide: ApiService, useValue: api }] }).compileComponents();
    const f = TestBed.createComponent(Bill);
    for (const [k, v] of Object.entries(inputs)) f.componentRef.setInput(k, v);
    await f.whenStable();
    return f.nativeElement as HTMLElement;
  }

  it('loads the bill from the private link in the email', async () => {
    const api = { invoiceByToken: vi.fn(() => of(bill)), invoiceByReference: vi.fn() };
    const el = await setup({ token: 'abc' }, api);
    expect(api.invoiceByToken).toHaveBeenCalledWith('abc');
    expect(el.textContent).toContain('MB/2026-27/00001'); expect(el.textContent).toContain('Minor scratches'); expect(el.textContent).toContain('Collected by: Ravi');
  });

  it('loads the bill with reference and mobile (from the tracking page)', async () => {
    const api = { invoiceByToken: vi.fn(), invoiceByReference: vi.fn(() => of(bill)) };
    await setup({ reference: 'MB-2026-ABC234', mobile: '9876543210' }, api);
    expect(api.invoiceByReference).toHaveBeenCalledWith('MB-2026-ABC234', '9876543210');
  });

  it('shows a friendly message when the bill is not found, and never calls the server without any proof', async () => {
    const api = { invoiceByToken: vi.fn(() => throwError(() => ({ status: 404 }))), invoiceByReference: vi.fn() };
    const el = await setup({ token: 'old' }, api);
    expect(el.textContent).toContain('could not find this bill');
    TestBed.resetTestingModule();
    const el2 = await setup({}, { invoiceByToken: vi.fn(), invoiceByReference: vi.fn() });
    expect(el2.textContent).toContain('could not find this bill');
  });
});
