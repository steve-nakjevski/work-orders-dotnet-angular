import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideApi } from '../core/api';
import {
  answerToken,
  BlankPage,
  fail,
  LOGOUT_URL,
  settle,
  startLoggedIn,
  technician,
} from '../testing/http';
import { Page } from '../testing/page';
import { FirstField } from '../core/first-field';
import { Shell } from './shell';

@Component({ template: '<h1>Dashboard</h1>' })
class DashboardPage {}

@Component({ template: '<h1>Work orders</h1>' })
class OrdersPage {}

@Component({ template: '<h1>Customers</h1>' })
class CustomersPage {}

@Component({
  imports: [FirstField],
  template: '<h1>New customer</h1><input aria-label="Name" appFirstField />',
})
class FormPage {}

describe('Shell', () => {
  let http: HttpTestingController;
  let router: Router;
  let harness: RouterTestingHarness;
  let page: Page;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          {
            path: '',
            component: Shell,
            children: [
              { path: 'dashboard', component: DashboardPage },
              { path: 'work-orders', component: OrdersPage },
              { path: 'customers', component: CustomersPage },
              { path: 'customers/new', component: FormPage },
            ],
          },
        ]),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    await startLoggedIn();
    harness = await RouterTestingHarness.create('/work-orders');
    page = new Page(harness.fixture);
    document.body.appendChild(harness.fixture.nativeElement);
  });

  afterEach(() => {
    http.verify();
    harness.fixture.nativeElement.remove();
  });

  it('shows the app name, the user with the role, and the page', () => {
    expect(page.root.querySelector('header')?.textContent).toContain('Repair Shop');
    expect(page.root.querySelector('header')?.textContent).toContain('Mara Lind');
    expect(page.root.querySelector('header')?.textContent).toContain('Manager');
    expect(page.root.querySelector('main h1')?.textContent).toBe('Work orders');
  });

  it('names the role of a technician', async () => {
    await startLoggedIn(technician);
    await harness.fixture.whenStable();

    expect(page.root.querySelector('header')?.textContent).toContain('Timo Berg');
    expect(page.root.querySelector('header')?.textContent).toContain('Technician');
  });

  it('marks the link of the open page for screen readers', () => {
    const navigation = page.root.querySelector('nav');

    expect(navigation?.getAttribute('aria-label')).toBe('Main');
    expect(page.link('Work orders').getAttribute('href')).toBe('/work-orders');
    expect(page.link('Work orders').getAttribute('aria-current')).toBe('page');
  });

  const links = () =>
    Array.from(page.root.querySelectorAll('nav a')).map((a) => a.textContent?.trim());

  it('starts the menu with the dashboard', () => {
    expect(links()).toEqual(['Dashboard', 'Work orders', 'Customers', 'Monthly report']);
    expect(page.link('Dashboard').getAttribute('href')).toBe('/dashboard');
    expect(page.link('Dashboard').getAttribute('aria-current')).toBeNull();
  });

  it('has a link to the customers for a manager', () => {
    expect(page.link('Customers').getAttribute('href')).toBe('/customers');
  });

  it('has a link to the monthly report for a manager', () => {
    expect(page.link('Monthly report').getAttribute('href')).toBe('/reports/monthly');
  });

  it('has no link to the customers or the report for a technician', async () => {
    await startLoggedIn(technician);
    await harness.fixture.whenStable();

    expect(links()).toEqual(['Dashboard', 'Work orders']);
  });

  it('has the choice of the theme above Log out, inside the menu of a phone', () => {
    const menu = page.root.querySelector('#menu')!;
    const theme = menu.querySelector('fieldset')!;

    expect(theme.querySelector('legend')?.textContent?.trim()).toBe('Theme');
    expect(
      theme.compareDocumentPosition(page.button('Log out')) & Node.DOCUMENT_POSITION_FOLLOWING,
    ).toBeTruthy();
  });

  it('has a first button that jumps over the navigation to the content', async () => {
    const first = page.root.querySelector('button');

    expect(first?.textContent?.trim()).toBe('Skip to content');
    await page.click('Skip to content');

    expect(document.activeElement).toBe(page.root.querySelector('main'));
  });

  describe('the Menu button of a phone', () => {
    const expanded = () => page.button('Menu').getAttribute('aria-expanded');

    it('names the part it opens, and that part holds the links and Log out', () => {
      const menu = document.getElementById(page.button('Menu').getAttribute('aria-controls')!);

      expect(menu?.contains(page.root.querySelector('nav'))).toBe(true);
      expect(menu?.contains(page.button('Log out'))).toBe(true);
    });

    it('says that the menu is closed at first', () => {
      expect(expanded()).toBe('false');
    });

    it('opens the menu, and closes it again', async () => {
      await page.click('Menu');
      expect(expanded()).toBe('true');

      await page.click('Menu');
      expect(expanded()).toBe('false');
    });

    it('closes the menu when a page is chosen', async () => {
      await page.click('Menu');

      await harness.navigateByUrl('/customers');
      await settle();

      expect(expanded()).toBe('false');
    });

    // The router does nothing for the address it is on, so no navigation closes the menu here.
    it('closes the menu when the open page is chosen again', async () => {
      await page.click('Menu');

      page.link('Work orders').click();
      await settle();

      expect(expanded()).toBe('false');
    });

    // The test window is wide and hides the button, so the button can't take the focus there.
    it('closes the menu on Escape and gives the focus to the button', async () => {
      const focus = vi.spyOn(page.button('Menu'), 'focus');
      await page.click('Menu');

      page
        .link('Customers')
        .dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await harness.fixture.whenStable();

      expect(expanded()).toBe('false');
      expect(focus).toHaveBeenCalledOnce();
    });

    // Tab goes on to the page behind the open menu. The menu would cover what has the focus.
    it('closes the menu when the focus moves on to the page, and leaves the focus there', async () => {
      const focus = vi.spyOn(page.button('Menu'), 'focus');
      await page.click('Menu');

      page.button('Log out').dispatchEvent(
        new FocusEvent('focusout', {
          bubbles: true,
          relatedTarget: page.root.querySelector('main'),
        }),
      );
      await harness.fixture.whenStable();

      expect(expanded()).toBe('false');
      expect(focus).not.toHaveBeenCalled();
    });

    it('keeps the menu open while the focus moves inside it', async () => {
      await page.click('Menu');

      page
        .link('Dashboard')
        .dispatchEvent(
          new FocusEvent('focusout', { bubbles: true, relatedTarget: page.link('Work orders') }),
        );
      await harness.fixture.whenStable();

      expect(expanded()).toBe('true');
    });

    // The focus goes nowhere when the user changes to another window.
    it('keeps the menu open when the focus goes nowhere', async () => {
      await page.click('Menu');

      page.button('Log out').dispatchEvent(new FocusEvent('focusout', { bubbles: true }));
      await harness.fixture.whenStable();

      expect(expanded()).toBe('true');
    });

    it('leaves the focus alone on Escape while the menu is closed', async () => {
      const focus = vi.spyOn(page.button('Menu'), 'focus');

      page
        .link('Customers')
        .dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await harness.fixture.whenStable();

      expect(focus).not.toHaveBeenCalled();
    });

    const tap = (target: Element) =>
      target.dispatchEvent(new Event('pointerdown', { bubbles: true }));

    // A tap on plain text moves the focus nowhere on a phone, so no focusout closes the menu.
    it('closes the menu on a tap on the page, and leaves the focus alone', async () => {
      const focus = vi.spyOn(page.button('Menu'), 'focus');
      await page.click('Menu');

      tap(page.root.querySelector('main h1')!);
      await harness.fixture.whenStable();

      expect(expanded()).toBe('false');
      expect(focus).not.toHaveBeenCalled();
    });

    it('keeps the menu open on a tap inside the menu or on the bar', async () => {
      await page.click('Menu');

      tap(page.root.querySelector('.user')!);
      tap(page.root.querySelector('app-logo')!);
      await harness.fixture.whenStable();

      expect(expanded()).toBe('true');
    });

    // The button gets the tap first and the click after it. Only the click may count.
    it('closes the menu with the Menu button after a tap on it, and opens it again', async () => {
      await page.click('Menu');

      tap(page.button('Menu'));
      await page.click('Menu');
      expect(expanded()).toBe('false');

      tap(page.button('Menu'));
      await page.click('Menu');
      expect(expanded()).toBe('true');
    });
  });

  describe('focus', () => {
    it('moves to the heading of a new page', async () => {
      await harness.navigateByUrl('/customers');
      await settle();

      expect(document.activeElement?.textContent).toBe('Customers');
    });

    it('moves to the first field of a new page that has a form', async () => {
      await harness.navigateByUrl('/customers/new');
      await settle();

      expect(document.activeElement?.getAttribute('aria-label')).toBe('Name');
    });

    it('moves to the heading of the first page after the login', async () => {
      await harness.navigateByUrl('/login');

      await harness.navigateByUrl('/work-orders');
      await settle();

      expect(document.activeElement?.textContent).toBe('Work orders');
    });

    it('is left alone when the app opens on a page', () => {
      expect(document.activeElement).toBe(document.body);
    });

    it('stays where it is when only the filters in the address change', async () => {
      page.button('Log out').focus();

      await harness.navigateByUrl('/work-orders?status=new');
      await settle();

      expect(document.activeElement).toBe(page.button('Log out'));
    });
  });

  describe('Log out', () => {
    it('ends the login and opens the login page', async () => {
      await page.click('Log out');

      http.expectOne(LOGOUT_URL).flush(null, { status: 204, statusText: 'No Content' });
      await settle();

      expect(router.url).toBe('/login');
      answerToken();
    });

    it('opens the login page without an error when the login has already ended', async () => {
      await page.click('Log out');

      fail(http.expectOne(LOGOUT_URL), 401, { code: 'auth.not_logged_in' });
      await settle();
      await harness.fixture.whenStable();

      expect(router.url).toBe('/login');
      expect(page.alerts()).toEqual([]);
      answerToken();
    });

    it('says so when the server could not be reached, and can be tried again', async () => {
      await page.click('Log out');
      expect(page.button('Log out').disabled).toBe(true);

      http.expectOne(LOGOUT_URL).error(new ProgressEvent('error'));
      await settle();
      await harness.fixture.whenStable();

      expect(router.url).toBe('/work-orders');
      expect(page.alerts()).toEqual(['Logging out did not work. Try again.']);
      expect(page.button('Log out').disabled).toBe(false);

      await page.click('Log out');
      expect(page.alerts()).toEqual([]);
      http.expectOne(LOGOUT_URL).flush(null, { status: 204, statusText: 'No Content' });
      await settle();
      expect(router.url).toBe('/login');
      answerToken();
    });
  });
});
