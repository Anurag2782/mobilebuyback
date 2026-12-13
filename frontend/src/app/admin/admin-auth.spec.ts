import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AdminAuth } from './admin-auth';
import { LoginResponse } from './admin.models';

const session = (minutes: number): LoginResponse => ({
  token: 'jwt-token', expiresAtUtc: new Date(Date.now() + minutes * 60_000).toISOString(), email: 'owner@shop.test', displayName: 'Owner', role: 'Admin' as const,
});

describe('AdminAuth', () => {
  let auth: AdminAuth;
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    auth = TestBed.inject(AdminAuth);
    http = TestBed.inject(HttpTestingController);
  });

  it('logs in, keeps the token and exposes it', () => {
    auth.login('owner@shop.test', 'pw').subscribe();
    const req = http.expectOne('/api/admin/auth/login');
    expect(req.request.body).toEqual({ email: 'owner@shop.test', password: 'pw' });
    req.flush(session(60));
    expect(auth.isLoggedIn()).toBe(true);
    expect(auth.token()).toBe('jwt-token');
    expect(sessionStorage.getItem('mbb_admin_session')).toContain('jwt-token');
  });

  it('logout forgets the token everywhere and tells the server', () => {
    auth.login('a@b.c', 'pw').subscribe();
    http.expectOne('/api/admin/auth/login').flush(session(60));
    auth.logout();
    const call = http.expectOne('/api/admin/auth/logout');
    expect(call.request.method).toBe('POST');
    expect(call.request.headers.get('Authorization')).toBe('Bearer jwt-token');
    call.flush(null, { status: 204, statusText: 'No Content' });
    expect(auth.isLoggedIn()).toBe(false);
    expect(auth.token()).toBeNull();
    expect(sessionStorage.getItem('mbb_admin_session')).toBeNull();
  });

  it('still logs out in the browser when the server call fails', () => {
    auth.session.set(session(60));
    auth.logout();
    http.expectOne('/api/admin/auth/logout').flush({}, { status: 500, statusText: 'Server Error' });
    expect(auth.isLoggedIn()).toBe(false);
  });

  it('makes no server call when nobody is logged in', () => {
    auth.logout();
    http.expectNone('/api/admin/auth/logout');
  });

  it('adopts a fresh login after a password change', () => {
    auth.adopt({ ...session(60), token: 'fresh-token' });
    expect(auth.token()).toBe('fresh-token');
    expect(sessionStorage.getItem('mbb_admin_session')).toContain('fresh-token');
  });

  it('treats an expired token as logged out', () => {
    auth.session.set(session(-5));
    expect(auth.isLoggedIn()).toBe(false);
    expect(auth.token()).toBeNull();
  });
});
