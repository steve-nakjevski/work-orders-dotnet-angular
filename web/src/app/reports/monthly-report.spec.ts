import { BreakpointObserver } from '@angular/cdk/layout';
import { provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { of } from 'rxjs';
import { provideApi } from '../core/api';
import {
  answerToken,
  BlankPage,
  fail,
  nextRequestTo,
  settle,
  startLoggedIn,
} from '../testing/http';
import { Page } from '../testing/page';
import { provideNarrowScreen } from '../testing/work-order-list';
import { MonthlyReport as Report, MonthlyReportRow } from './report.model';
import { MonthlyReport } from './monthly-report';

const REPORT_URL = '/api/reports/monthly';

const nora: MonthlyReportRow = {
  technicianId: '3c9d5e7f-1a2b-4c3d-8e9f-a0b1c2d3e4f5',
  technicianName: 'Nora Falk',
  completed: 12,
  averageHours: 30.8,
  late: 2,
  labourTotal: 1310.5,
  partsTotal: 380,
};

const timo: MonthlyReportRow = {
  technicianId: '0b6f4c1e-2a3d-4e5f-8a9b-0c1d2e3f4a5b',
  technicianName: 'Timo Berg',
  completed: 0,
  averageHours: null,
  late: 0,
  labourTotal: 0,
  partsTotal: 0,
};

/** Half of Nora's orders and labour, and a quarter of her parts. */
const ilse: MonthlyReportRow = {
  technicianId: '7e1a9b3c-5d6f-4a8b-9c0d-1e2f3a4b5c6d',
  technicianName: 'Ilse Brandt',
  completed: 6,
  averageHours: 12.5,
  late: 0,
  labourTotal: 655.25,
  partsTotal: 95,
};

const march: Report = { year: 2026, month: 3, rows: [nora, timo] };

describe('MonthlyReport', () => {
  let router: Router;
  let harness: RouterTestingHarness;
  let page: Page;

  function setUp(narrow = false): void {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          { path: 'reports/monthly', component: MonthlyReport },
        ]),
        narrow
          ? provideNarrowScreen()
          : {
              provide: BreakpointObserver,
              useValue: { observe: () => of({ matches: false, breakpoints: {} }) },
            },
      ],
    });
    router = TestBed.inject(Router);
  }

  async function open(address = '/reports/monthly?year=2026&month=3'): Promise<TestRequest> {
    await startLoggedIn();
    harness = await RouterTestingHarness.create(address);
    page = new Page(harness.fixture);
    return nextRequestTo(REPORT_URL);
  }

  async function show(report = march, address?: string): Promise<void> {
    (await open(address)).flush(report);
    await harness.fixture.whenStable();
  }

  const sent = (request: TestRequest) => request.request.params.toString();

  const cells = (row: Element) =>
    Array.from(row.querySelectorAll('th, td')).map((cell) => cell.textContent?.trim());

  const tableRows = () => Array.from(page.root.querySelectorAll('tbody tr')).map(cells);

  /** The width of the bar in a cell: null without a bar, undefined without room for one. */
  const bar = (cell: Element) => {
    const track = cell.querySelector('app-share-bar');
    return track ? (track.querySelector<HTMLElement>('span')?.style.width ?? null) : undefined;
  };

  describe('on a wide screen', () => {
    beforeEach(() => setUp());

    it('asks for the month of the address and names it', async () => {
      const request = await open('/reports/monthly?year=2026&month=3');

      expect(sent(request)).toBe('year=2026&month=3');
      expect(page.root.querySelector('h1')?.textContent).toBe('Monthly report');
      expect(page.root.querySelector('h2')?.textContent?.trim()).toBe('March 2026');
      expect(page.text).toContain('Loading...');
      expect(page.root.querySelector('app-loading .table')).not.toBeNull();

      request.flush(march);
      await harness.fixture.whenStable();

      expect(page.text).not.toContain('Loading...');
    });

    it('asks without a month when the address has none, and shows the month of the answer', async () => {
      const request = await open('/reports/monthly');

      expect(sent(request)).toBe('');
      expect(page.root.querySelector('h2')).toBeNull();

      request.flush({ ...march, year: 2026, month: 4 });
      await harness.fixture.whenStable();

      expect(page.root.querySelector('h2')?.textContent?.trim()).toBe('April 2026');
      expect(router.url).toBe('/reports/monthly');
    });

    for (const address of [
      '/reports/monthly?year=2026',
      '/reports/monthly?month=3',
      '/reports/monthly?year=2026&month=13',
      '/reports/monthly?year=2026&month=0',
      '/reports/monthly?year=1999&month=3',
      '/reports/monthly?year=2101&month=3',
      '/reports/monthly?year=2026&month=3.5',
      '/reports/monthly?year=abc&month=3',
    ]) {
      it(`asks without a month for ${address}`, async () => {
        expect(sent(await open(address))).toBe('');
      });
    }

    it('shows one row per technician with amounts in EUR', async () => {
      await show();

      const headings = Array.from(page.root.querySelectorAll('thead th')).map((th) =>
        th.textContent?.trim(),
      );
      expect(headings).toEqual([
        'Technician',
        'Completed',
        'Average hours',
        'Late',
        'Labour',
        'Parts',
      ]);
      expect(tableRows()).toEqual([
        ['Nora Falk', '12', '30.8', '2', '€1,310.50', '€380.00'],
        ['Timo Berg', '0', '-', '0', '€0.00', '€0.00'],
      ]);
      expect(page.root.querySelector('.cards')).toBeNull();
    });

    it('draws a bar under Completed, Labour and Parts, measured by the highest of the column', async () => {
      await show({ ...march, rows: [nora, ilse, timo] });

      const bars = Array.from(page.root.querySelectorAll('tbody tr')).map((row) =>
        Array.from(row.querySelectorAll('th, td')).map(bar),
      );
      expect(bars).toEqual([
        [undefined, '100%', undefined, undefined, '100%', '100%'],
        [undefined, '50%', undefined, undefined, '50%', '25%'],
        [undefined, null, undefined, undefined, null, null],
      ]);
    });

    it('keeps the bars away from a screen reader, which has the numbers', async () => {
      await show();

      const bars = Array.from(page.root.querySelectorAll('app-share-bar'));
      expect(bars).toHaveLength(6);
      expect(bars.every((each) => each.getAttribute('aria-hidden') === 'true')).toBe(true);
    });

    it('keeps one decimal in a whole average', async () => {
      await show({ ...march, rows: [{ ...nora, averageHours: 15 }] });

      expect(tableRows()[0][2]).toBe('15.0');
    });

    it('says what the columns mean', async () => {
      await show();

      expect(page.text).toContain('Late means completed after the due date.');
      expect(page.text).toContain('from created to completed');
    });

    it('keeps the table with the zeros in a month without completed orders', async () => {
      await show({ ...march, rows: [timo] });

      expect(page.text).toContain('No orders were completed in this month.');
      expect(tableRows()).toEqual([['Timo Berg', '0', '-', '0', '€0.00', '€0.00']]);
    });

    it('has no such message when an order was completed', async () => {
      await show();

      expect(page.text).not.toContain('No orders were completed in this month.');
    });

    it('says so when there is nobody to show', async () => {
      await show({ ...march, rows: [] });

      expect(page.text).toContain('No orders were completed in this month.');
      expect(page.root.querySelector('table')).toBeNull();
    });

    describe('the month buttons', () => {
      it('stand left and right of the month', async () => {
        await show();

        const parts = Array.from(page.root.querySelector('.month')?.children ?? []).map((part) =>
          part.textContent?.trim(),
        );
        expect(parts).toEqual(['Previous month', 'March 2026', 'Next month']);
      });

      it('go to the month before', async () => {
        await show();

        page.button('Previous month').click();
        const request = await nextRequestTo(REPORT_URL);

        expect(router.url).toBe('/reports/monthly?year=2026&month=2');
        expect(sent(request)).toBe('year=2026&month=2');
        expect(page.root.querySelector('h2')?.textContent?.trim()).toBe('February 2026');
      });

      it('go to the month after', async () => {
        await show();

        page.button('Next month').click();
        const request = await nextRequestTo(REPORT_URL);

        expect(router.url).toBe('/reports/monthly?year=2026&month=4');
        expect(sent(request)).toBe('year=2026&month=4');
      });

      it('go back over the start of a year', async () => {
        await show({ ...march, month: 1 }, '/reports/monthly?year=2026&month=1');

        page.button('Previous month').click();
        await nextRequestTo(REPORT_URL);

        expect(router.url).toBe('/reports/monthly?year=2025&month=12');
      });

      it('go on over the end of a year', async () => {
        await show({ ...march, month: 12 }, '/reports/monthly?year=2026&month=12');

        page.button('Next month').click();
        await nextRequestTo(REPORT_URL);

        expect(router.url).toBe('/reports/monthly?year=2027&month=1');
      });

      it('start from the month of the answer when the address has none', async () => {
        await show({ ...march, month: 4 }, '/reports/monthly');

        page.button('Previous month').click();
        await nextRequestTo(REPORT_URL);

        expect(router.url).toBe('/reports/monthly?year=2026&month=3');
      });

      it('wait for the answer when the address has no month', async () => {
        await open('/reports/monthly');

        expect(page.button('Previous month').disabled).toBe(true);
        expect(page.button('Next month').disabled).toBe(true);
      });

      it('stop at the first month the server takes', async () => {
        await show({ year: 2000, month: 1, rows: [] }, '/reports/monthly?year=2000&month=1');

        expect(page.button('Previous month').disabled).toBe(true);
        expect(page.button('Next month').disabled).toBe(false);
      });

      it('stop at the last month the server takes', async () => {
        await show({ year: 2100, month: 12, rows: [] }, '/reports/monthly?year=2100&month=12');

        expect(page.button('Previous month').disabled).toBe(false);
        expect(page.button('Next month').disabled).toBe(true);
      });

      it('show the month again that Back leads to', async () => {
        await show();
        page.button('Next month').click();
        (await nextRequestTo(REPORT_URL)).flush({ ...march, month: 4 });
        await harness.fixture.whenStable();

        await harness.navigateByUrl('/reports/monthly?year=2026&month=3');
        const request = await nextRequestTo(REPORT_URL);

        expect(sent(request)).toBe('year=2026&month=3');
      });
    });

    describe('when the request fails', () => {
      beforeEach(async () => {
        fail(await open(), 500);
        await harness.fixture.whenStable();
      });

      it('says so, offers Retry and keeps the month buttons', () => {
        expect(page.alerts()).toEqual(['The report could not be loaded.']);
        expect(page.root.querySelector('table')).toBeNull();
        expect(page.button('Previous month').disabled).toBe(false);
      });

      it('loads again after Retry', async () => {
        page.button('Retry').click();
        (await nextRequestTo(REPORT_URL)).flush(march);
        await harness.fixture.whenStable();

        expect(page.alerts()).toEqual([]);
        expect(tableRows()).toHaveLength(2);
      });
    });

    it('opens the login page when the login has ended', async () => {
      fail(await open(), 401, { code: 'auth.not_logged_in' });
      await settle();

      expect(router.url).toBe('/login?returnUrl=%2Freports%2Fmonthly%3Fyear%3D2026%26month%3D3');
      answerToken();
    });
  });

  describe('on a narrow screen', () => {
    beforeEach(() => setUp(true));

    it('shows a card per technician in place of the table', async () => {
      await show();

      expect(page.root.querySelector('table')).toBeNull();
      const cards = Array.from(page.root.querySelectorAll('.cards li')).map((card) => ({
        name: card.querySelector('h3')?.textContent?.trim(),
        values: Array.from(card.querySelectorAll('dl div')).map((pair) => [
          pair.querySelector('dt')?.textContent?.trim(),
          pair.querySelector('dd')?.textContent?.trim(),
        ]),
      }));
      expect(cards).toEqual([
        {
          name: 'Nora Falk',
          values: [
            ['Completed', '12'],
            ['Average hours', '30.8'],
            ['Late', '2'],
            ['Labour', '€1,310.50'],
            ['Parts', '€380.00'],
          ],
        },
        {
          name: 'Timo Berg',
          values: [
            ['Completed', '0'],
            ['Average hours', '-'],
            ['Late', '0'],
            ['Labour', '€0.00'],
            ['Parts', '€0.00'],
          ],
        },
      ]);
    });

    it('keeps the cards with the zeros in a month without completed orders', async () => {
      await show({ ...march, rows: [timo] });

      expect(page.text).toContain('No orders were completed in this month.');
      expect(page.root.querySelectorAll('.cards li')).toHaveLength(1);
    });

    it('draws the same bars in the cards', async () => {
      await show({ ...march, rows: [nora, ilse, timo] });

      const bars = Array.from(page.root.querySelectorAll('.cards li')).map((card) =>
        Array.from(card.querySelectorAll('dd')).map(bar),
      );
      expect(bars).toEqual([
        ['100%', undefined, undefined, '100%', '100%'],
        ['50%', undefined, undefined, '50%', '25%'],
        [null, undefined, undefined, null, null],
      ]);
    });
  });
});
