import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AdminManagementApi } from './admin-management-api';
import { AdminEmailTest } from './admin-email-test';

async function setup(result: object) {
  const stub = { sendTestEmail: vi.fn(() => of(result)) };
  await TestBed.configureTestingModule({ imports: [AdminEmailTest], providers: [{ provide: AdminManagementApi, useValue: stub }] }).compileComponents();
  const f = TestBed.createComponent(AdminEmailTest); await f.whenStable();
  const el = f.nativeElement as HTMLElement;
  const submit = async (v: string) => { const i = el.querySelector('input') as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await f.whenStable(); };
  return { stub, el, submit };
}

describe('AdminEmailTest', () => {
  it('does not send for an invalid address', async () => {
    const { stub, el, submit } = await setup({});
    await submit('not-an-email');
    expect(stub.sendTestEmail).not.toHaveBeenCalled(); expect(el.textContent).toContain('valid email');
  });

  it('shows success and the settings used (never a password)', async () => {
    const { stub, el, submit } = await setup({ configured: true, sent: true, error: null, host: 'smtp.gmail.com', port: 587, useSsl: true, publicBaseUrl: 'http://localhost:4200' });
    await submit('me@example.com');
    expect(stub.sendTestEmail).toHaveBeenCalledWith('me@example.com');
    expect(el.textContent).toContain('Sent.'); expect(el.textContent).toContain('smtp.gmail.com:587'); expect(el.textContent).toContain('http://localhost:4200');
  });

  it('shows why a test email failed and what is missing', async () => {
    const { el, submit } = await setup({ configured: false, sent: false, error: 'Email is not set up on the server yet', host: 'smtp.gmail.com', port: 587, useSsl: true, publicBaseUrl: null });
    await submit('me@example.com');
    expect(el.textContent).toContain('Not sent.'); expect(el.textContent).toContain('not set up'); expect(el.textContent).toContain('Email:PublicBaseUrl');
  });
});
