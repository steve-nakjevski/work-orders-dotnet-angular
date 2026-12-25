import { Routes } from '@angular/router';
import { loggedIn, loggedOut, managerOnly } from './core/guards';
import { NotFound } from './layout/not-found';
import { pageOnDemand } from './layout/page-on-demand';
import { Shell } from './layout/shell';
import { Login } from './login/login';

const title = (page: string) => `${page} - Repair Shop`;
const orderForm = pageOnDemand(() =>
  import('./work-orders/work-order-form').then((m) => m.WorkOrderForm),
);
const customerForm = pageOnDemand(() =>
  import('./customers/customer-form').then((m) => m.CustomerForm),
);

export const routes: Routes = [
  { path: 'login', component: Login, canActivate: [loggedOut], title: title('Log in') },
  {
    path: '',
    component: Shell,
    canActivate: [loggedIn],
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        loadComponent: pageOnDemand(() => import('./dashboard/dashboard').then((m) => m.Dashboard)),
        title: title('Dashboard'),
      },
      {
        path: 'work-orders',
        loadComponent: pageOnDemand(() =>
          import('./work-orders/work-order-list').then((m) => m.WorkOrderList),
        ),
        title: title('Work orders'),
      },
      {
        path: 'work-orders/new',
        canMatch: [managerOnly],
        loadComponent: orderForm,
        title: title('New work order'),
      },
      // Without this a technician's address would go on to the details page and ask for an order.
      { path: 'work-orders/new', component: NotFound, title: title('Page not found') },
      {
        path: 'work-orders/:id/edit',
        canMatch: [managerOnly],
        loadComponent: orderForm,
        title: title('Edit work order'),
      },
      {
        path: 'work-orders/:id',
        loadComponent: pageOnDemand(() =>
          import('./work-orders/work-order-detail').then((m) => m.WorkOrderDetail),
        ),
        title: title('Work order'),
      },
      {
        path: 'customers',
        canMatch: [managerOnly],
        loadComponent: pageOnDemand(() =>
          import('./customers/customer-list').then((m) => m.CustomerList),
        ),
        title: title('Customers'),
      },
      {
        path: 'customers/new',
        canMatch: [managerOnly],
        loadComponent: customerForm,
        title: title('New customer'),
      },
      {
        path: 'customers/:id/edit',
        canMatch: [managerOnly],
        loadComponent: customerForm,
        title: title('Edit customer'),
      },
      {
        path: 'reports/monthly',
        canMatch: [managerOnly],
        loadComponent: pageOnDemand(() =>
          import('./reports/monthly-report').then((m) => m.MonthlyReport),
        ),
        title: title('Monthly report'),
      },
      { path: '**', component: NotFound, title: title('Page not found') },
    ],
  },
];
