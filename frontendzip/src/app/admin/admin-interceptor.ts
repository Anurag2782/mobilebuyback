import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AdminAuth } from './admin-auth';

const LOGIN_URL = '/api/admin/auth/login';

/** Adds the login token to /api/admin and /api/agent calls, and sends the admin to the login page if the token is rejected. */
export const adminInterceptor: HttpInterceptorFn = (req, next) => {
  if (!(req.url.startsWith('/api/admin') || req.url.startsWith('/api/agent')) || req.url === LOGIN_URL) return next(req);
  const auth = inject(AdminAuth);
  const router = inject(Router);
  const token = auth.token();
  const authed = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;
  return next(authed).pipe(catchError(err => {
    if (err?.status === 401) { auth.logout(); router.navigate(['/admin/login']); }
    return throwError(() => err);
  }));
};
