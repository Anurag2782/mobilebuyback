import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AdminAuth } from './admin-auth';

export const adminGuard: CanActivateFn = async () => {
  const auth = inject(AdminAuth);
  const router = inject(Router);                        // inject() only works BEFORE the first await
  if (auth.isLoggedIn()) return true;
  if (await auth.restoreFromOtherTabs()) return true;   // opened in a new tab: borrow the login from another open tab
  auth.clear();                                         // forget any expired token (only in this tab)
  return router.createUrlTree(['/admin/login']);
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
