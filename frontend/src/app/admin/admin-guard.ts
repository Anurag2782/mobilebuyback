import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AdminAuth } from './admin-auth';

export const adminGuard: CanActivateFn = () => {
  const auth = inject(AdminAuth);
  if (auth.isLoggedIn()) return true;
  auth.logout();                                       // clear any expired token
  return inject(Router).createUrlTree(['/admin/login']);
};
