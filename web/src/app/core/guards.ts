import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { safeReturnUrl } from './return-url';
import { Session } from './session';

/** For the pages. Without a user it opens the login page and keeps the address for afterwards. */
export const loggedIn: CanActivateFn = (_, state) => {
  if (inject(Session).user()) {
    return true;
  }

  const queryParams = state.url === '/' ? {} : { returnUrl: state.url };
  return inject(Router).createUrlTree(['/login'], { queryParams });
};

/** For the login page. A user who is logged in goes on to where they wanted to be. */
export const loggedOut: CanActivateFn = (route) =>
  inject(Session).user()
    ? inject(Router).parseUrl(safeReturnUrl(route.queryParamMap.get('returnUrl')))
    : true;
