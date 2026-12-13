import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AdminAccount } from './admin-account';
import { AdminApi } from './admin-api';
import { AdminAuth } from './admin-auth';

const fresh = { token: 'new-token', expiresAtUtc: '2030-01-01T00:00:00Z', email: 'owner@shop.test', displayName: 'Owner', role: 'Admin' as const };

async function setup(changePassword: () => unknown) {
  const auth = { session: signal(fresh), adopt: vi.fn() };
  await TestBed.configureTestingModule({ imports: [AdminAccount], providers: [{ provide: AdminAuth, useValue: auth }, { provide: AdminApi, useValue: { changePassword } }] }).compileComponents();
  const fixture = TestBed.createComponent(AdminAccount);
  await fixture.whenStable();
  const el = fixture.nativeElement as HTMLElement;
  const type = async (name: string, v: string) => { const i = el.querySelector(`[formControlName=${name}]`) as HTMLInputElement; i.value = v; i.dispatchEvent(new Event('input')); await fixture.whenStable(); };
  const submit = async () => { (el.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit')); await fixture.whenStable(); };
  return { auth, el, type, submit };
}

describe('AdminAccount password change', () => {
  it('changes the password and adopts the fresh login', async () => {
    const change = vi.fn(() => of(fresh));
    const { auth, el, type, submit } = await setup(change);
    await type('current', 'OldPassw0rd99'); await type('next', 'NewPassw0rd99'); await type('confirm', 'NewPassw0rd99');
    await submit();
    expect(change).toHaveBeenCalledWith('OldPassw0rd99', 'NewPassw0rd99');
    expect(auth.adopt).toHaveBeenCalledWith(fresh);
    expect(el.textContent).toContain('Password changed.');
  });

  it('does not call the server when the two new passwords differ', async () => {
    const change = vi.fn();
    const { el, type, submit } = await setup(change);
    await type('current', 'OldPassw0rd99'); await type('next', 'NewPassw0rd99'); await type('confirm', 'Different99999');
    await submit();
    expect(change).not.toHaveBeenCalled();
    expect(el.textContent).toContain('do not match');
  });

  it('does not call the server for a weak new password', async () => {
    const change = vi.fn();
    const { type, submit } = await setup(change);
    await type('current', 'OldPassw0rd99'); await type('next', 'short1'); await type('confirm', 'short1');
    await submit();
    expect(change).not.toHaveBeenCalled();
  });

  it('shows the server message when the current password is wrong', async () => {
    const err = new HttpErrorResponse({ status: 400, error: { errors: { currentPassword: ['Current password is incorrect.'] } } });
    const { auth, el, type, submit } = await setup(() => throwError(() => err));
    await type('current', 'wrong'); await type('next', 'NewPassw0rd99'); await type('confirm', 'NewPassw0rd99');
    await submit();
    expect(el.textContent).toContain('Current password is incorrect.');
    expect(auth.adopt).not.toHaveBeenCalled();
  });
});
