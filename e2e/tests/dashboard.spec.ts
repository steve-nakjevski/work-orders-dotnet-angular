import { expect, test, type Role } from './fixtures';

// No other test changes these two numbers, because the orders of the tests have no due date.
for (const role of ['manager', 'technician'] as Role[]) {
  for (const name of ['Overdue', 'Due this week']) {
    test(`"${name}" of the ${role} opens a list with that many orders`, async ({ openAs }) => {
      const page = await openAs(role);
      await page.goto('/');

      const card = page.getByRole('link', { name: new RegExp(`^${name}: \\d+ orders?$`) });
      const count = Number((await card.textContent())!.match(/\d+/)![0]);
      await card.click();

      await expect(page.getByRole('heading', { name: 'Work orders', level: 1 })).toBeVisible();
      if (count > 0) {
        await expect(page.getByText(new RegExp(`^\\s*1 – \\d+ of ${count}\\s*$`))).toBeVisible();
      } else {
        await expect(page.getByText('No work orders match these filters.')).toBeVisible();
      }
    });
  }
}
