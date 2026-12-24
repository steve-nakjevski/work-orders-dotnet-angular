import { readFile } from 'node:fs/promises';
import { expect, test } from './fixtures';

test('the manager downloads the list as an Excel file', async ({ openAs, shop }) => {
  const order = await shop.newOrder();

  const manager = await openAs('manager');
  await manager.goto(`/work-orders?search=${encodeURIComponent(order.title)}`);
  await expect(manager.getByRole('cell', { name: order.title })).toBeVisible();

  const waiting = manager.waitForEvent('download');
  await manager.getByRole('button', { name: 'Export to Excel' }).click();
  const download = await waiting;

  expect(download.suggestedFilename()).toMatch(/^work-orders-\d{4}-\d{2}-\d{2}\.xlsx$/);
  // An xlsx file is a zip file, and a zip file starts with PK. What is in it is checked by the API tests.
  const content = await readFile(await download.path());
  expect(content.length).toBeGreaterThan(1000);
  expect(content.subarray(0, 2).toString('latin1')).toBe('PK');
  await expect(manager.getByRole('alert')).toHaveCount(0);
});
