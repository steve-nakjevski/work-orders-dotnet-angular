import { Routes } from '@angular/router';
import { loggedIn, loggedOut } from './core/guards';
import { NotFound } from './layout/not-found';
import { Shell } from './layout/shell';
import { Login } from './login/login';

const title = (page: string) => `${page} - Repair Shop`;

export const routes: Routes = [
  { path: 'login', component: Login, canActivate: [loggedOut], title: title('Log in') },
  {
    path: '',
    component: Shell,
    canActivate: [loggedIn],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'work-orders' },
      {
        path: 'work-orders',
        loadComponent: () => import('./work-orders/work-order-list').then((m) => m.WorkOrderList),
        title: title('Work orders'),
      },
      {
        path: 'work-orders/:id',
        loadComponent: () =>
          import('./work-orders/work-order-detail').then((m) => m.WorkOrderDetail),
        title: title('Work order'),
      },
      { path: '**', component: NotFound, title: title('Page not found') },
    ],
  },
];
