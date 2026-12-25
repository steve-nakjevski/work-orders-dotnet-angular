import { expect, test, type Page } from '@playwright/test';

const banner = 'Demo with sample data. Changes are not saved.';

const statusOf = (page: Page) => page.locator('header app-status-label');

// The demo runs without a server. A request other than for its own files, or an error in the
// console, fails the test.
test.beforeEach(({ page, baseURL }) => {
  page.on('request', (request) => {
    expect.soft(request.url(), 'a request').toContain(baseURL!);
    expect.soft(request.url(), 'a request').not.toContain('/api/');
  });
  page.on('console', (message) => expect.soft(message.type(), message.text()).not.toBe('error'));
  page.on('pageerror', (error) => expect.soft(error.message, 'an error').toBe(''));
});

test('a manager assigns an order, and the technician sees it', async ({ page }) => {
  await page.goto('./');
  await expect(page.getByText(banner)).toBeVisible();
  await expect(page.getByLabel('Password')).toHaveCount(0);
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();

  await page.getByRole('link', { name: 'Work orders' }).click();
  await expect(page.getByText('1 – 25 of 300')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Export to Excel' })).toBeDisabled();
  await expect(page.getByText('Works in the full version')).toBeVisible();

  await page.getByRole('link', { name: 'New order' }).click();
  // The list has a customer field too, so typing has to wait for the new page.
  await expect(page.getByRole('heading', { name: 'New work order' })).toBeVisible();
  await page.getByRole('combobox', { name: 'Customer' }).fill('Hair Salon');
  await page.getByRole('option', { name: 'Hair Salon Kamm und Schere' }).click();
  await page.getByLabel('Title').fill('Oven of the smoke test');
  await page.getByLabel('Appliance').fill('Oven');
  await page.getByRole('button', { name: 'Save' }).click();
  await expect(statusOf(page)).toHaveText('New');

  await page.getByRole('button', { name: 'Assign', exact: true }).click();
  const dialog = page.getByRole('dialog');
  await dialog.getByLabel('Technician').click();
  await page.getByRole('option', { name: 'Jonas Weber' }).click();
  await dialog.getByRole('button', { name: 'Assign' }).click();
  await expect(statusOf(page)).toHaveText('Assigned');

  await page.getByRole('button', { name: 'Log out' }).click();
  await page.getByRole('button', { name: 'Enter as technician' }).click();
  await page.getByRole('link', { name: 'Work orders' }).click();
  await page.getByRole('row', { name: 'Oven of the smoke test' }).getByRole('link').click();
  await expect(statusOf(page)).toHaveText('Assigned');
  await expect(page.getByRole('button', { name: 'Start' })).toBeVisible();
  await expect(page.getByText(banner)).toBeVisible();
});

test('a page address opens again after a reload, and the changes are gone', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  await page.getByRole('link', { name: 'Work orders' }).click();
  await page.getByRole('cell', { name: 'WO-000300' }).getByRole('link').click();
  const heading = page.getByRole('heading', { name: 'Work order WO-000300' });
  await expect(heading).toBeVisible();
  const note = page.getByText('A note of the smoke test');

  await page.getByLabel('New note').fill('A note of the smoke test');
  await page.getByRole('button', { name: 'Add note' }).click();
  await expect(note).toBeVisible();

  await page.reload();
  await expect(heading).toBeVisible();
  await expect(note).toHaveCount(0);
});

test('the banner links to the code and to nothing else', async ({ page }) => {
  await page.goto('./');

  const links = page.getByText(banner).getByRole('link');

  await expect(links).toHaveCount(1);
  await expect(links).toHaveText('See the code');
  await expect(links).toHaveAttribute(
    'href',
    'https://github.com/steve-nakjevski/work-orders-dotnet-angular',
  );
});

test('the banner covers nothing on a phone', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 700 });
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();

  for (const name of ['Dashboard', 'Work orders', 'Customers', 'Monthly report']) {
    await page.getByRole('button', { name: 'Menu' }).click();
    await page.getByRole('link', { name, exact: true }).click();
    await expect(page.getByRole('heading', { level: 1 })).toBeVisible();

    const above = (await page.getByText(banner).boundingBox())!;
    const app = (await page.locator('app-root header').boundingBox())!;
    expect(above.y + above.height, name).toBeLessThanOrEqual(app.y);
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow, `${name} is wider than the screen`).toBe(0);
  }
});
