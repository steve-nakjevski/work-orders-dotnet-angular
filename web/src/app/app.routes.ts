import { Routes } from '@angular/router';
import { loggedIn, loggedOut } from './core/guards';
import { NotFound } from './layout/not-found';
import { Shell } from './layout/shell';
import { Login } from './login/login';
import { WorkOrderList } from './work-orders/work-order-list';

const title = (page: string) => `${page} - Work Orders`;

export const routes: Routes = [
  { path: 'login', component: Login, canActivate: [loggedOut], title: title('Log in') },
  {
    path: '',
    component: Shell,
    canActivate: [loggedIn],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'work-orders' },
      { path: 'work-orders', component: WorkOrderList, title: title('Work orders') },
      { path: '**', component: NotFound, title: title('Page not found') },
    ],
  },
];
