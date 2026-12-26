import { expect, failedRequest, test } from './fixtures';

// The colour of the page in both themes.
const light = 'rgb(241, 245, 247)';
const dark = 'rgb(12, 26, 31)';

test('a saved dark theme is there before the app starts', async ({ page, expectConsoleError }) => {
  expectConsoleError(failedRequest(401, '/api/auth/me'));

  // The system is light, so only the saved choice can make the page dark.
  await page.emulateMedia({ colorScheme: 'light' });
  await page.addInitScript(() => localStorage.setItem('theme', 'dark'));

  let start = () => {};
  const held = new Promise<void>((resolve) => (start = resolve));
  await page.route('**/main-*.js', async (route) => {
    await held;
    await route.continue();
  });

  await page.goto('/login', { waitUntil: 'commit' });

  await expect(page.locator('html')).toHaveAttribute('data-theme', 'dark');
  await expect(page.locator('body')).toHaveCSS('background-color', dark);
  await expect(page.locator('app-root')).toBeEmpty();

  start();
  await expect(page.getByRole('heading', { name: 'Log in' })).toBeVisible();
  await expect(page.locator('body')).toHaveCSS('background-color', dark);
});

test('the app follows the system while it is open, until a theme is chosen', async ({ openAs }) => {
  const manager = await openAs('manager');
  const body = manager.locator('body');
  const theme = manager.getByRole('group', { name: 'Theme' });

  await manager.emulateMedia({ colorScheme: 'light' });
  await manager.goto('/dashboard');
  await expect(theme.getByRole('radio', { name: 'System' })).toBeChecked();
  await expect(body).toHaveCSS('background-color', light);

  await manager.emulateMedia({ colorScheme: 'dark' });
  await expect(body).toHaveCSS('background-color', dark);

  await theme.getByText('Light').click();
  await expect(body).toHaveCSS('background-color', light);

  await manager.reload();
  await expect(theme.getByRole('radio', { name: 'Light' })).toBeChecked();
  await expect(body).toHaveCSS('background-color', light);

  await theme.getByText('System').click();
  await expect(body).toHaveCSS('background-color', dark);

  await manager.emulateMedia({ colorScheme: 'light' });
  await expect(body).toHaveCSS('background-color', light);
});
