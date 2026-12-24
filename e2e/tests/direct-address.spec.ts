import { expect, failedRequest, logins, password, test } from './fixtures';

// The server knows none of these addresses. It answers with the app, and the app finds the page.
test('a page opens from its address', async ({ openAs, shop }) => {
  const order = await shop.newOrder();
  const manager = await openAs('manager');

  await manager.goto(`/work-orders/${order.id}`);
  await expect(manager.getByText(order.title)).toBeVisible();

  await manager.goto('/customers');
  await expect(manager.getByRole('heading', { name: 'Customers' })).toBeVisible();

  await manager.goto('/reports/monthly?year=2026&month=3');
  await expect(manager.getByRole('heading', { name: 'Monthly report' })).toBeVisible();

  await manager.reload();
  await expect(manager.getByRole('heading', { name: 'Monthly report' })).toBeVisible();
});

test('without a login a page address shows the login page, and the page after the login', async ({
  page,
  expectConsoleError,
}) => {
  expectConsoleError(failedRequest(401, '/api/auth/me'));

  await page.goto('/customers');

  await expect(page.getByRole('heading', { name: 'Log in' })).toBeVisible();
  await expect(page).toHaveURL(/\/login\?returnUrl=%2Fcustomers$/);
  await expect(page.getByRole('heading', { name: 'Customers' })).toHaveCount(0);

  // The third and last login of a run. Ten a minute are allowed.
  await page.getByLabel('Email').fill(logins.manager);
  await page.getByLabel('Password').fill(password);
  await page.getByRole('button', { name: 'Log in' }).click();

  await expect(page.getByRole('heading', { name: 'Customers' })).toBeVisible();
  await expect(page).toHaveURL(/\/customers$/);
});

test('the server never answers an api or file address with the app', async ({ request }) => {
  const api = await request.get('/api/no-such-page');
  expect(api.status()).toBe(401);
  expect(api.headers()['content-type']).toContain('application/problem+json');
  expect((await api.json()).code).toBe('auth.not_logged_in');

  for (const address of ['/missing.js', '/missing.css']) {
    const file = await request.get(address);
    expect(file.status(), address).toBe(404);
    expect(file.headers()['content-type'], address).not.toContain('text/html');
  }
});

test('the start page is never cached, and the files with a hash in the name are', async ({
  request,
}) => {
  const page = await request.get('/work-orders');
  expect(page.status()).toBe(200);
  expect(page.headers()['cache-control']).toBe('no-cache');
  expect(page.headers()['content-security-policy']).toContain("default-src 'self'");
  expect(page.headers()['x-content-type-options']).toBe('nosniff');

  const script = /src="(main-[^"]+\.js)"/.exec(await page.text())?.[1];
  expect(script, 'the script in index.html').toBeTruthy();
  const file = await request.get(`/${script}`);
  expect(file.status()).toBe(200);
  expect(file.headers()['cache-control']).toBe('public, max-age=31536000, immutable');
});
