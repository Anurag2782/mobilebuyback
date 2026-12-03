import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { AdminAuth } from './admin-auth';
import { adminGuard } from './admin-guard';

describe('adminGuard', () => {
  const run = () => TestBed.runInInjectionContext(() => adminGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
  beforeEach(() => { sessionStorage.clear(); TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient()] }); });

  it('lets a logged-in admin through', () => {
    TestBed.inject(AdminAuth).session.set({ token: 't', expiresAtUtc: new Date(Date.now() + 60_000).toISOString(), email: 'a', displayName: 'A' });
    expect(run()).toBe(true);
  });

  it('redirects visitors without a valid token to the login page', () => {
    const result = run();
    expect(result instanceof UrlTree).toBe(true);
    expect(String(result)).toBe('/admin/login');
  });
});
