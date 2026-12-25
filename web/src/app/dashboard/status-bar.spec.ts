import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { numbers } from '../testing/dashboard';
import { Page } from '../testing/page';
import { DashboardNumbers } from './dashboard.model';
import { StatusBar } from './status-bar';

describe('StatusBar', () => {
  let fixture: ComponentFixture<StatusBar>;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  async function show(open: DashboardNumbers['open'] = numbers().open): Promise<void> {
    fixture = TestBed.createComponent(StatusBar);
    fixture.componentRef.setInput('open', open);
    page = new Page(fixture);
    await fixture.whenStable();
  }

  const segments = () => Array.from(page.root.querySelectorAll<HTMLElement>('.segment'));
  const legend = () => Array.from(page.root.querySelectorAll<HTMLAnchorElement>('li a'));

  it('lists every open status with its number, also a zero', async () => {
    await show();

    expect(page.root.querySelector('h2')?.textContent).toBe('Open orders by status');
    expect(legend().map((link) => link.textContent?.trim())).toEqual([
      'New: 2 open orders',
      'Assigned: 3 open orders',
      'In progress: 4 open orders',
      'Waiting for parts: 0 open orders',
    ]);
  });

  it('says one order and not one orders', async () => {
    await show([{ status: 'new', count: 1 }]);

    expect(page.link('New: 1 open order')).toBeTruthy();
  });

  it('links each status to the list with that status', async () => {
    await show();

    expect(legend().map((link) => link.getAttribute('href'))).toEqual([
      '/work-orders?status=new',
      '/work-orders?status=assigned',
      '/work-orders?status=inProgress',
      '/work-orders?status=waitingForParts',
    ]);
  });

  it('draws a segment as wide as its share and none for a zero', async () => {
    await show();

    expect(segments().map((segment) => segment.style.flexGrow)).toEqual(['2', '3', '4']);
  });

  it('has the segments as copies of the links for the mouse only', async () => {
    await show();

    expect(segments().map((segment) => segment.getAttribute('href'))).toEqual([
      '/work-orders?status=new',
      '/work-orders?status=assigned',
      '/work-orders?status=inProgress',
    ]);
    for (const segment of segments()) {
      expect(segment.getAttribute('tabindex')).toBe('-1');
      expect(segment.getAttribute('aria-hidden')).toBe('true');
    }
  });

  it('keeps the legend when no order is open', async () => {
    await show(numbers().open.map(({ status }) => ({ status, count: 0 })));

    expect(segments()).toEqual([]);
    expect(legend()).toHaveLength(4);
  });
});
