import { expect, test, type Locator, type Page } from '@playwright/test';

const banner = 'Demo with sample data. Changes are not saved.';

const statusOf = (page: Page) => page.locator('header app-status-label');

const numberIn = async (part: Locator) =>
  Number((await part.locator('.count').innerText()).match(/\d+/)?.[0]);

const expectList = (page: Page, total: number) =>
  expect(page.getByText(new RegExp(`^\\s*1 – \\d+ of ${total}\\s*$`))).toBeVisible();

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

test('the two columns of an order do not move each other', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 800 });
  const facts = page.locator('app-work-order-detail .facts');
  const history = page.locator('app-work-order-history');
  const lines = page.locator('app-work-order-lines');
  const notes = page.locator('app-work-order-notes');
  const box = async (part: Locator) => (await part.boundingBox())!;
  const height = async (part: Locator) => (await box(part)).height;
  const gap = async (above: Locator, below: Locator) =>
    Math.round((await box(below)).y - (await box(above)).y - (await height(above)));
  const open = async (status: string) => {
    await page.getByRole('link', { name: 'Work orders' }).click();
    await page.getByRole('combobox', { name: 'Status' }).click();
    await page.getByRole('option', { name: status, exact: true }).click();
    await page.keyboard.press('Escape');
    await expect(page.locator('tbody app-status-label').first()).toHaveText(status);
    await page.locator('tbody a').first().click();
    await expect(statusOf(page)).toHaveText(status);
  };

  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  await open('In progress');
  expect((await box(facts)).x, 'the data is right of the lines').toBeGreaterThan(
    (await box(lines)).x + (await box(lines)).width - 1,
  );
  const space = await gap(lines, notes);
  expect(await gap(facts, history)).toBe(space);

  // A long history: the notes stay right below the lines.
  for (let round = 1; round <= 6; round++) {
    await page.getByRole('button', { name: 'Wait for parts' }).click();
    const dialog = page.getByRole('dialog');
    await dialog.getByLabel('Comment').fill(`Part ${round} is on order`);
    await dialog.getByRole('button', { name: 'Wait for parts' }).click();
    await expect(statusOf(page)).toHaveText('Waiting for parts');
    await page.getByRole('button', { name: 'Resume' }).click();
    await expect(statusOf(page)).toHaveText('In progress');
  }
  expect(await height(history)).toBeGreaterThan((await height(lines)) + (await height(notes)));
  expect(await gap(lines, notes)).toBe(space);
  expect(await gap(facts, history)).toBe(space);

  // Many notes: the history stays right below the customer.
  await page.getByRole('link', { name: 'Back to the list' }).click();
  await page.getByRole('button', { name: 'Clear filters' }).click();
  await open('New');
  for (let number = 1; number <= 14; number++) {
    await page.getByLabel('New note').fill(`Note ${number} of the long order`);
    await page.getByRole('button', { name: 'Add note' }).click();
    await expect(notes.getByRole('listitem')).toHaveCount(number);
  }
  expect(await height(notes)).toBeGreaterThan((await height(facts)) + (await height(history)));
  expect(await gap(facts, history)).toBe(space);
  expect(await gap(lines, notes)).toBe(space);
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
    await expect(page.getByRole('heading', { name, level: 1 })).toBeVisible();

    const above = (await page.getByText(banner).boundingBox())!;
    const app = (await page.locator('app-root header').boundingBox())!;
    expect(above.y + above.height, name).toBeLessThanOrEqual(app.y);
    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow, `${name} is wider than the screen`).toBe(0);
  }
});

test('the bar of a phone stays at the top and hides no focus', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 700 });
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  const menu = page.getByRole('button', { name: 'Menu' });
  await menu.click();
  await page.getByRole('link', { name: 'Work orders', exact: true }).click();
  const orders = page.locator('app-work-order-cards a');
  await expect(orders).toHaveCount(25);

  // The text of the banner takes no focus, so only the tap itself can close the menu.
  await menu.click();
  await expect(menu).toHaveAttribute('aria-expanded', 'true');
  await page.getByText(banner).click({ position: { x: 4, y: 4 } });
  await expect(menu).toHaveAttribute('aria-expanded', 'false');

  const bar = page.locator('app-shell > header');
  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));
  expect((await bar.boundingBox())!.y, 'the bar after scrolling to the end').toBe(0);
  await expect(page.getByText(banner)).not.toBeInViewport();

  // The order above the one with the focus lies behind the bar. Shift and Tab go to it.
  await orders.nth(12).evaluate((link: HTMLElement) => link.focus({ preventScroll: true }));
  await orders.nth(11).evaluate((link) => window.scrollBy(0, link.getBoundingClientRect().y - 20));
  await page.keyboard.press('Shift+Tab');
  await expect(orders.nth(11)).toBeFocused();

  const above = (await bar.boundingBox())!;
  const focused = (await orders.nth(11).boundingBox())!;
  expect(above.y, 'the bar after the focus moved').toBe(0);
  expect(focused.y, 'the link with the focus').toBeGreaterThanOrEqual(above.height);
});

test('the banner stays above the sidebar at the end of a long page', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  await page.getByRole('link', { name: 'Work orders' }).click();
  await expect(page.getByText('1 – 25 of 300')).toBeVisible();

  await page.evaluate(() => window.scrollTo(0, document.documentElement.scrollHeight));

  const above = (await page.getByText(banner).boundingBox())!;
  const sidebar = (await page.locator('app-shell > header').boundingBox())!;
  expect(above.y, 'the banner').toBe(0);
  expect(sidebar.y, 'the sidebar').toBe(above.height);
  expect(sidebar.height, 'the sidebar').toBe(720 - above.height);
});

test('the banner hides no focus next to the sidebar', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  await page.getByRole('link', { name: 'Work orders' }).click();
  const orders = page.locator('tbody a');
  await expect(orders).toHaveCount(25);

  // The order above the one with the focus lies behind the banner. Shift and Tab go to it.
  await orders.nth(5).evaluate((link: HTMLElement) => link.focus({ preventScroll: true }));
  await orders.nth(4).evaluate((link) => window.scrollBy(0, link.getBoundingClientRect().y - 8));
  await page.keyboard.press('Shift+Tab');
  await expect(orders.nth(4)).toBeFocused();

  const above = (await page.getByText(banner).boundingBox())!;
  const focused = (await orders.nth(4).boundingBox())!;
  expect(above.y, 'the banner after the focus moved').toBe(0);
  expect(focused.y, 'the link with the focus').toBeGreaterThanOrEqual(above.height);
});

test('a from date and its to date share a row of More filters on a laptop', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  await page.getByRole('link', { name: 'Work orders' }).click();
  await page.getByText('More filters').click();

  for (const dates of ['Created', 'Completed', 'Due']) {
    const from = (await page.getByLabel(`${dates} from`).boundingBox())!;
    const to = (await page.getByLabel(`${dates} to`).boundingBox())!;
    expect(to.y, `${dates} to`).toBe(from.y);
    expect(to.x, `${dates} to`).toBeGreaterThan(from.x);
  }
});

test('a number of the dashboard opens a list with that many orders', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();

  // The whole card opens the list, so the click goes to its empty corner.
  const card = page.locator('.card').filter({ hasText: 'Open:' });
  const open = await numberIn(card);
  const { width } = (await card.boundingBox())!;
  await card.click({ position: { x: width - 8, y: 8 } });
  await expectList(page, open);

  // The first technician has the most orders.
  await page.goBack();
  const technician = page.locator('app-technician-bars li').first();
  const held = await numberIn(technician);
  await technician.locator('.track').click();
  await expectList(page, held);

  // A column opens its week over its whole height, also above a low bar.
  await page.goBack();
  const weeks = page.locator('app-week-columns li');
  await expect(weeks).toHaveCount(8);
  const counts = (await weeks.locator('.count').allTextContents()).map(Number);
  const lowest = Math.min(...counts.filter((count) => count > 0));
  await weeks.nth(counts.indexOf(lowest)).click({ position: { x: 4, y: 4 } });
  await expectList(page, lowest);
});

// The browser puts a space around a part of a name that is not in the line of the text. The tests
// in web/ read only the text, so they can't see that.
test('the links of the charts are called what their text says', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();

  for (const chart of ['app-status-bar', 'app-week-columns', 'app-technician-bars']) {
    const links = page.locator(chart).getByRole('listitem').getByRole('link');
    await expect(links.first()).toBeVisible();
    for (const text of await links.allTextContents()) {
      const name = text.trim();
      await expect(links.and(page.getByRole('link', { name, exact: true })), name).toHaveCount(1);
    }
  }
});

test('the name of a technician is on one line with the number', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();

  const row = page.locator('app-technician-bars').getByRole('listitem').first();
  await expect(row).toBeVisible();
  const name = (await row.locator('.name').boundingBox())!;
  const count = (await row.locator('.count').boundingBox())!;
  expect(name.y).toBeCloseTo(count.y, 0);
  expect(name.height).toBeCloseTo(count.height, 0);
});

test('the numbers and the charts fit the window of a laptop', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 });
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();

  for (const chart of ['app-status-bar', 'app-week-columns', 'app-technician-bars']) {
    await expect(page.locator(chart), chart).toBeInViewport({ ratio: 1 });
  }
});

test('the dashboard of a technician has no chart of the technicians', async ({ page }) => {
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as technician' }).click();

  await expect(page.getByText('Your work orders.')).toBeVisible();
  await expect(page.getByRole('heading', { level: 2 })).toHaveText([
    'Open orders by status',
    'Completed per week',
    'Needs attention',
  ]);
  const charts = (await page.locator('.charts').boundingBox())!;
  const weeks = (await page.locator('app-week-columns').boundingBox())!;
  expect(weeks.width, 'the weeks take the full row').toBe(charts.width);
});

test('the dashboard fits a phone', async ({ page }) => {
  await page.setViewportSize({ width: 375, height: 700 });
  await page.goto('./');
  await page.getByRole('button', { name: 'Enter as manager' }).click();
  const attention = page.locator('app-attention-list');
  await expect(attention.getByRole('link')).toHaveCount(5);

  // A table that is too wide scrolls in its own card, so the page alone doesn't tell.
  for (const part of [page.locator('html'), attention.locator('.table')]) {
    const overflow = await part.evaluate((element) => element.scrollWidth - element.clientWidth);
    expect(overflow, 'wider than the screen').toBe(0);
  }
});

test('the login page fills the screen below the banner', async ({ page }) => {
  await page.setViewportSize({ width: 1280, height: 720 });
  await page.goto('./');
  await expect(page.getByRole('button', { name: 'Enter as manager' })).toBeVisible();

  const above = (await page.getByText(banner).boundingBox())!;
  const frame = (await page.locator('app-entry').boundingBox())!;
  const form = (await page.locator('app-entry main').boundingBox())!;
  expect(frame.y, 'the page').toBe(above.height);
  expect(frame.height, 'the page').toBe(720 - above.height);
  expect(form.y + form.height / 2, 'the middle of the form').toBeCloseTo(360 + above.height / 2, 0);
});
