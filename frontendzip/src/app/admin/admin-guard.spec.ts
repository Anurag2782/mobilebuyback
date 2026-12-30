import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { AdminAuth } from './admin-auth';
import { adminGuard, agentGuard, ownerGuard } from './admin-guard';
import { LoginResponse } from './admin.models';

describe('adminGuard', () => {
  const run = () => TestBed.runInInjectionContext(() => adminGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
  beforeEach(() => { sessionStorage.clear(); TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient()] }); });

  it('lets a logged-in admin through', async () => {
    TestBed.inject(AdminAuth).session.set({ token: 't', expiresAtUtc: new Date(Date.now() + 60_000).toISOString(), email: 'a', displayName: 'A', role: 'Admin' as const });
    expect(await run()).toBe(true);
  });

  it('redirects visitors without a valid token to the login page', async () => {
    const result = await run();
    expect(result instanceof UrlTree).toBe(true);
    expect(String(result)).toBe('/admin/login');
  });
});

describe('role guards', () => {
  const owner = (g: typeof ownerGuard) => TestBed.runInInjectionContext(() => g({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot));
  const login = (role: 'Admin' | 'PickupAgent' | undefined) => {
    const s = { token: 't', expiresAtUtc: new Date(Date.now() + 60_000).toISOString(), email: 'a', displayName: 'A', role } as unknown as LoginResponse;
    TestBed.inject(AdminAuth).session.set(s);
  };
  beforeEach(() => { sessionStorage.clear(); TestBed.configureTestingModule({ providers: [provideRouter([]), provideHttpClient()] }); });

  it('lets the owner into owner screens and sends an agent to their own page', () => {
    login('Admin'); expect(owner(ownerGuard)).toBe(true);
    TestBed.inject(AdminAuth).session.set(null);
    login('PickupAgent');
    expect(String(owner(ownerGuard))).toBe('/admin/my-pickups');
  });

  it('lets only an agent into the agent page and sends the owner to the dashboard', () => {
    login('PickupAgent'); expect(owner(agentGuard)).toBe(true);
    login('Admin'); expect(String(owner(agentGuard))).toBe('/admin');
  });

  it('treats an old saved login without a role as the owner', () => {
    login(undefined);
    expect(TestBed.inject(AdminAuth).role()).toBe('Admin');
    expect(owner(ownerGuard)).toBe(true);
  });
});
