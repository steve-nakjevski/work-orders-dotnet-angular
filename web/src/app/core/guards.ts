import { inject } from '@angular/core';
import { CanActivateFn, CanMatchFn, Router } from '@angular/router';
import { safeReturnUrl } from './return-url';
import { Session } from './session';

/** For the pages. Without a user it opens the login page and keeps the address for afterwards. */
export const loggedIn: CanActivateFn = (_, state) => {
  if (inject(Session).user()) {
    return true;
  }

  return inject(Router).createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};

/** For the login page. A user who is logged in goes on to where they wanted to be. */
export const loggedOut: CanActivateFn = (route) =>
  inject(Session).user()
    ? inject(Router).parseUrl(safeReturnUrl(route.queryParamMap.get('returnUrl')))
    : true;

/**
 * For the pages of a manager. For anyone else the route is not there, so the address ends at the
 * "not found" page and the page behind it is never loaded.
 */
export const managerOnly: CanMatchFn = () => inject(Session).user()?.role === 'manager';
