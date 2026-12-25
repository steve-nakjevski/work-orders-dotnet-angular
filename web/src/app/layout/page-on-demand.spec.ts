import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { BlankPage } from '../testing/http';
import { Page } from '../testing/page';
import { pageOnDemand, RELOAD } from './page-on-demand';

@Component({ template: '<h1>Customers</h1>' })
class CustomersPage {}

describe('a page that loads on demand', () => {
  const reload = vi.fn();
  const load = vi.fn<() => Promise<typeof CustomersPage>>();

  beforeEach(() => {
    reload.mockReset();
    load.mockReset();
    vi.spyOn(console, 'error').mockReturnValue(undefined);
    TestBed.configureTestingModule({
      providers: [
        { provide: RELOAD, useValue: reload },
        provideRouter([
          { path: '', component: BlankPage },
          { path: 'customers', loadComponent: pageOnDemand(load) },
        ]),
      ],
    });
  });

  afterEach(() => vi.restoreAllMocks());

  async function openCustomers(): Promise<Page> {
    const harness = await RouterTestingHarness.create('/');
    await harness.navigateByUrl('/customers?page=2');
    return new Page(harness.fixture);
  }

  it('opens when its file is there', async () => {
    load.mockResolvedValue(CustomersPage);

    expect((await openCustomers()).text).toBe('Customers');
  });

  it('says so when its file could not be loaded, at the address the user wanted', async () => {
    load.mockRejectedValue(new TypeError('Failed to fetch dynamically imported module'));

    const page = await openCustomers();

    expect(page.text).toContain('This page could not be loaded. Reload to try again.');
    expect(TestBed.inject(Router).url).toBe('/customers?page=2');
  });

  it('reloads only when the user asks for it', async () => {
    load.mockRejectedValue(new TypeError('Failed to fetch dynamically imported module'));

    const page = await openCustomers();
    expect(reload).not.toHaveBeenCalled();

    await page.click('Reload');
    expect(reload).toHaveBeenCalledTimes(1);
  });

  it('writes the error to the console, so a mistake in a page is not hidden', async () => {
    const error = new Error('A mistake in the page');
    load.mockRejectedValue(error);

    await openCustomers();

    expect(console.error).toHaveBeenCalledWith(error);
  });
});
