import { expect, failedRequest, loginFile, logins, password, test, type Role } from './fixtures';

// Ten login attempts a minute are allowed from one address. A run logs in three times: here for each role, and once in the test for a page address.
for (const role of Object.keys(logins) as Role[]) {
  test(`log in as ${role}`, async ({ page, expectConsoleError }) => {
    // The app asks who is logged in, and nobody is yet.
    expectConsoleError(failedRequest(401, '/api/auth/me'));

    await page.goto('/login');
    await page.getByLabel('Email').fill(logins[role]);
    await page.getByLabel('Password').fill(password);
    await page.getByRole('button', { name: 'Log in' }).click();

    await expect(page.getByRole('heading', { name: 'Dashboard' })).toBeVisible();
    await page.context().storageState({ path: loginFile(role) });
  });
}
