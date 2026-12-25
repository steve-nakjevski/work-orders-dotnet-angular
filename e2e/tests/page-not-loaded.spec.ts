import { expect, test } from './fixtures';

test('a page whose file is missing says so, and Reload opens it', async ({
  openAs,
  expectConsoleError,
}) => {
  // The browser reports the file, and the app reports the page.
  expectConsoleError(/Failed to load resource: net::ERR_FAILED/);
  expectConsoleError(/Failed to fetch dynamically imported module/);

  const manager = await openAs('manager');
  await manager.goto('/dashboard');
  await expect(manager.getByRole('heading', { name: 'Dashboard' })).toBeVisible();

  let pageLoads = 0;
  manager.on('load', () => pageLoads++);
  await manager.route('**/*.js', (route) => route.abort());
  await manager.getByRole('link', { name: 'Customers' }).click();

  await expect(
    manager.getByText('This page could not be loaded. Reload to try again.'),
  ).toBeVisible();
  await expect(manager).toHaveURL(/\/customers$/);
  expect(pageLoads).toBe(0);

  await manager.unroute('**/*.js');
  await manager.getByRole('button', { name: 'Reload' }).click();

  await expect(manager.getByRole('heading', { name: 'Customers' })).toBeVisible();
  await expect(manager).toHaveURL(/\/customers$/);
});
