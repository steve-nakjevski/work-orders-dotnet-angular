import { expect, failedRequest, test } from './fixtures';

test("a technician can't open an order of another technician", async ({
  openAs,
  shop,
  expectConsoleError,
}) => {
  const order = await shop.newOrder('Lena Hoffmann');
  // The API answers 404, the same as for an order that doesn't exist.
  expectConsoleError(failedRequest(404, `/api/work-orders/${order.id}`));

  const jonas = await openAs('technician');
  await jonas.goto(`/work-orders/${order.id}`);

  await expect(jonas.getByRole('heading', { name: 'Work order not found' })).toBeVisible();
  await expect(jonas.getByText('It does not exist, or it is not assigned to you.')).toBeVisible();
  await expect(jonas.getByText(order.title)).toHaveCount(0);
});

test('a technician sees an own order in the list, and not the one of a colleague', async ({
  openAs,
  shop,
}) => {
  const mine = await shop.newOrder('Jonas Weber');
  const notMine = await shop.newOrder('Lena Hoffmann');

  const jonas = await openAs('technician');
  await jonas.goto(`/work-orders?search=${encodeURIComponent(mine.title)}`);
  await expect(jonas.getByRole('cell', { name: mine.title })).toBeVisible();

  await jonas.goto(`/work-orders?search=${encodeURIComponent(notMine.title)}`);
  await expect(jonas.getByRole('heading', { name: 'Work orders' })).toBeVisible();
  await expect(jonas.getByText(notMine.title)).toHaveCount(0);
});
