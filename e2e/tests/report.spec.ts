import { expect, test } from './fixtures';
import type { Page } from '@playwright/test';

/** Keeps the answer of the report back until the test lets it go. */
async function holdReport(page: Page): Promise<() => void> {
  let letGo = () => {};
  const held = new Promise<void>((resolve) => (letGo = resolve));
  await page.route('**/api/reports/monthly*', async (route) => {
    await held;
    await route.continue();
  });
  return letGo;
}

const sizeOf = async (page: Page) => {
  const box = (await page.locator('app-monthly-report .month').boundingBox())!;
  return { width: box.width, height: box.height };
};

test('the month of the address shows while the report loads', async ({ openAs }) => {
  const manager = await openAs('manager');
  const letGo = await holdReport(manager);

  await manager.goto('/reports/monthly?year=2026&month=3');
  await expect(manager.getByRole('heading', { name: 'March 2026' })).toBeVisible();
  await expect(manager.locator('app-monthly-report app-loading')).toHaveCount(1);
  const loading = await sizeOf(manager);

  letGo();
  await expect(manager.locator('app-monthly-report app-loading')).toHaveCount(0);
  await expect(manager.getByRole('heading', { name: 'March 2026' })).toBeVisible();
  expect(await sizeOf(manager)).toEqual(loading);
});

test('without a month in the address its place has the same size while the report loads', async ({
  openAs,
}) => {
  const manager = await openAs('manager');
  const letGo = await holdReport(manager);

  await manager.goto('/reports/monthly');
  await expect(manager.getByRole('button', { name: 'Previous month' })).toBeVisible();
  await expect(manager.locator('app-monthly-report h2')).toHaveCount(0);
  const loading = await sizeOf(manager);

  letGo();
  await expect(manager.locator('app-monthly-report h2')).toBeVisible();
  expect(await sizeOf(manager)).toEqual(loading);
});
