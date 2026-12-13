import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AdminAuth } from './admin-auth';

export const adminGuard: CanActivateFn = () => {
  const auth = inject(AdminAuth);
  if (auth.isLoggedIn()) return true;
  auth.logout();                                       // clear any expired token
  return inject(Router).createUrlTree(['/admin/login']);
};

/** Owner-only screens. A pickup agent who types such an address is sent to their own page. */
export const ownerGuard: CanActivateFn = () => {
  const auth = inject(AdminAuth);
  return auth.role() === 'Admin' ? true : inject(Router).createUrlTree(['/admin/my-pickups']);
};

/** The agent's own page. The owner is sent back to the dashboard. */
export const agentGuard: CanActivateFn = () => {
  const auth = inject(AdminAuth);
  return auth.role() === 'PickupAgent' ? true : inject(Router).createUrlTree(['/admin']);
};
