import { TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { Router, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AdminAuth } from './admin-auth';
import { AdminLogin } from './admin-login';

async function setup(login: () => unknown) {
  await TestBed.configureTestingModule({
    imports: [AdminLogin], providers: [provideRouter([]), { provide: AdminAuth, useValue: { login } }],
  }).compileComponents();
  const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  const fixture = TestBed.createComponent(AdminLogin);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const type = (sel: string, v: string) => { const i = el.querySelector(sel) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { el, fixture, type, submit, navigate };
}

describe('AdminLogin', () => {
  it('shows the shop logo in desktop and mobile login branding', async () => {
    const { el } = await setup(vi.fn());
    const desktopLogo = el.querySelector('.auth__brand .logo__image') as HTMLImageElement | null;
    const mobileLogo = el.querySelector('.auth__mobile .logo__image') as HTMLImageElement | null;
    expect(desktopLogo?.getAttribute('src')).toBe('/logo3.webp');
    expect(desktopLogo?.alt).toContain('Recell Hub');
    expect(mobileLogo?.getAttribute('src')).toBe('/logo3.webp');
    expect(mobileLogo?.alt).toContain('Recell Hub');
  });

  it('does not call the server when fields are empty', async () => {
    const login = vi.fn();
    const { el, submit } = await setup(login);
    await submit();
    expect(login).not.toHaveBeenCalled();
    expect(el.textContent).toContain('Enter your email address.');
  });

  it('directs pickup agents to their admin for password resets without exposing the server command', async () => {
    const { el, fixture } = await setup(vi.fn());
    (el.querySelector('.forgot') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(el.textContent).toContain('contact your store administrator');
    expect(el.textContent).toContain('Pickup agents page');
    expect(el.textContent).not.toContain('reset-admin-password.sh');
  });

  it('goes to the dashboard after a successful login', async () => {
    const login = vi.fn(() => of({}));
    const { type, submit, navigate } = await setup(login);
    type('input[type=email]', 'owner@shop.test'); type('input[type=password]', 'secret-pw-1');
    await submit();
    expect(login).toHaveBeenCalledWith('owner@shop.test', 'secret-pw-1');
    expect(navigate).toHaveBeenCalledWith(['/admin']);
  });

  it('shows the server message and clears the password after a failed login', async () => {
    const err = new HttpErrorResponse({ status: 401, error: { detail: 'Invalid email or password, or the account is temporarily locked.' } });
    const { el, type, submit, navigate } = await setup(() => throwError(() => err));
    type('input[type=email]', 'owner@shop.test'); type('input[type=password]', 'wrong');
    await submit();
    expect(el.querySelector('[role=alert]')?.textContent).toContain('Invalid email or password');
    expect((el.querySelector('input[type=password]') as HTMLInputElement).value).toBe('');
    expect(navigate).not.toHaveBeenCalled();
  });
});
