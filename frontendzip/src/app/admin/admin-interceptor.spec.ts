import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AdminAuth } from './admin-auth';
import { adminInterceptor } from './admin-interceptor';

describe('adminInterceptor', () => {
  let http: HttpClient;
  let ctrl: HttpTestingController;
  let auth: AdminAuth;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(withInterceptors([adminInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    ctrl = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AdminAuth);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    auth.session.set({ token: 'T0KEN', expiresAtUtc: new Date(Date.now() + 600_000).toISOString(), email: 'a', displayName: 'A', role: 'Admin' as const });
  });

  it('adds the bearer token to admin API calls', () => {
    http.get('/api/admin/dashboard').subscribe();
    expect(ctrl.expectOne('/api/admin/dashboard').request.headers.get('Authorization')).toBe('Bearer T0KEN');
  });

  it('never sends the token to public endpoints', () => {
    http.get('/api/brands').subscribe();
    expect(ctrl.expectOne('/api/brands').request.headers.has('Authorization')).toBe(false);
  });

  it('does not attach a token to the login call itself', () => {
    http.post('/api/admin/auth/login', {}).subscribe({ error: () => undefined });
    const req = ctrl.expectOne('/api/admin/auth/login');
    expect(req.request.headers.has('Authorization')).toBe(false);
    req.flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(navigate).not.toHaveBeenCalled();              // a wrong password must not redirect
  });

  it('logs out and returns to the login page when the server rejects the token', () => {
    http.get('/api/admin/dashboard').subscribe({ error: () => undefined });
    ctrl.expectOne('/api/admin/dashboard').flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(auth.isLoggedIn()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/admin/login']);
  });
});
