import { expect, statusOf, test } from './fixtures';

test('an order goes from new to closed', async ({ openAs, shop }) => {
  const customer = await shop.newCustomer();
  const title = shop.unique('Dishwasher does not drain');

  // The manager creates the order in the form and assigns it.
  const manager = await openAs('manager');
  await manager.goto('/work-orders/new');
  await manager.getByRole('combobox', { name: 'Customer' }).fill(customer.name);
  await manager.getByRole('option', { name: customer.name }).click();
  await manager.getByLabel('Title').fill(title);
  await manager.getByLabel('Appliance').fill('Dishwasher');
  await manager.getByRole('button', { name: 'Save' }).click();

  await expect(manager.getByText(title)).toBeVisible();
  await expect(statusOf(manager)).toHaveText('New');
  const address = new URL(manager.url()).pathname;
  expect(address).toMatch(/^\/work-orders\/[0-9a-f-]{36}$/);

  await manager.getByRole('button', { name: 'Assign', exact: true }).click();
  const assign = manager.getByRole('dialog');
  await assign.getByLabel('Technician').click();
  await manager.getByRole('option', { name: 'Jonas Weber' }).click();
  await assign.getByRole('button', { name: 'Assign' }).click();
  await expect(statusOf(manager)).toHaveText('Assigned');

  // The technician starts it, writes down the work and completes it.
  const technician = await openAs('technician');
  await technician.goto(address);
  await technician.getByRole('button', { name: 'Start' }).click();
  await expect(statusOf(technician)).toHaveText('In progress');

  await technician.getByRole('button', { name: 'Add labour' }).click();
  const line = technician.getByRole('dialog');
  await line.getByLabel('Description').fill('Cleaned the drain pump');
  await line.getByLabel('Quantity').fill('1.5');
  await line.getByLabel('Unit price').fill('60');
  await line.getByRole('button', { name: 'Add' }).click();
  await expect(technician.getByText('Cleaned the drain pump')).toBeVisible();
  await expect(technician.locator('.totals .total')).toContainText('90.00');

  await technician.getByRole('button', { name: 'Complete' }).click();
  await expect(statusOf(technician)).toHaveText('Completed');

  // The manager closes it. After that nothing can be done with it.
  await manager.reload();
  await expect(statusOf(manager)).toHaveText('Completed');
  await manager.getByRole('button', { name: 'Close', exact: true }).click();
  await manager.getByRole('dialog').getByRole('button', { name: 'Close order' }).click();
  await expect(statusOf(manager)).toHaveText('Closed');
  await expect(manager.getByRole('button', { name: 'Reopen' })).toHaveCount(0);
});
