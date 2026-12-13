import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { InvoicePanel } from './admin-invoice-panel';
import { InvoiceAdmin } from './management.models';

const issued = (o: Partial<InvoiceAdmin> = {}): InvoiceAdmin => ({
  issued: true, number: 'MB/2026-27/00001', issuedAt: '2026-12-10T08:00:00Z', amount: 15000, customerEmail: 'asha@example.com',
  emailedAt: null, emailedTo: null, emailError: null, invoice: null, ...o,
});

async function setup(first: InvoiceAdmin, api: Record<string, unknown> = {}, status = 'Completed') {
  const stub = { invoice: vi.fn(() => of(first)), issueInvoice: vi.fn(() => of(issued())), sendInvoice: vi.fn(() => of(issued({ emailedAt: '2026-12-10T09:00:00Z', emailedTo: 'asha@example.com' }))), ...api };
  await TestBed.configureTestingModule({ imports: [InvoicePanel], providers: [{ provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  const f = TestBed.createComponent(InvoicePanel);
  f.componentRef.setInput('requestId', 7); f.componentRef.setInput('status', status);
  await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  const button = (t: string) => (Array.from(el.querySelectorAll('button')) as HTMLButtonElement[]).find(b => b.textContent!.includes(t))!;
  return { stub, el, button, f };
}

describe('InvoicePanel', () => {
  it('offers to create the bill only when the request is Completed and there is none', async () => {
    const a = await setup({ ...issued(), issued: false, number: null }); expect(a.button('Create the bill now')).toBeTruthy();
    TestBed.resetTestingModule();
    const b = await setup({ ...issued(), issued: false, number: null }, {}, 'Accepted'); expect(b.button('Create the bill now')).toBeUndefined();
  });

  it('shows the number, the email address and that nothing was sent yet', async () => {
    const { el } = await setup(issued());
    expect(el.textContent).toContain('MB/2026-27/00001'); expect(el.textContent).toContain('Not sent yet');
    expect((el.querySelector('input[type=email]') as HTMLInputElement).value).toBe('asha@example.com');
  });

  it('sends without an address when the saved one is unchanged', async () => {
    const { stub, button } = await setup(issued());
    button('Email the bill').click();
    expect(stub.sendInvoice).toHaveBeenCalledWith(7, null);
  });

  it('sends a corrected address when the owner types a new one', async () => {
    const { stub, button, el, f } = await setup(issued());
    const i = el.querySelector('input[type=email]') as HTMLInputElement; i.value = 'asha.new@example.com'; i.dispatchEvent(new Event('input')); await f.whenStable();
    button('Email the bill').click();
    expect(stub.sendInvoice).toHaveBeenCalledWith(7, 'asha.new@example.com');
  });

  it('shows why an email failed', async () => {
    const { el } = await setup(issued({ emailError: 'The email server refused the message. Check the Gmail address and app password.', emailedTo: 'asha@example.com' }));
    expect(el.textContent).toContain('Not sent'); expect(el.textContent).toContain('app password');
  });
});
