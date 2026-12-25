import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { numbers } from '../testing/dashboard';
import { Page } from '../testing/page';
import { WeekColumns } from './week-columns';

describe('WeekColumns', () => {
  let fixture: ComponentFixture<WeekColumns>;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  async function show(answer = numbers()): Promise<void> {
    fixture = TestBed.createComponent(WeekColumns);
    fixture.componentRef.setInput('numbers', answer);
    page = new Page(fixture);
    await fixture.whenStable();
  }

  const columns = () => Array.from(page.root.querySelectorAll<HTMLAnchorElement>('li a'));
  const bars = () =>
    columns().map((column) => column.querySelector<HTMLElement>('.bar')?.style.height ?? null);

  it('has a column for each week, and the last one is this week', async () => {
    await show();

    expect(page.root.querySelector('h2')?.textContent).toBe('Completed per week');
    expect(columns().map((column) => column.textContent?.trim())).toEqual([
      'Week of Feb 23: 4 completed',
      'Week of Mar 2: 6 completed',
      'Week of Mar 9: 0 completed',
      'Week of Mar 16: 5 completed',
      'Week of Mar 23: 8 completed',
      'Week of Mar 30: 7 completed',
      'Week of Apr 6: 9 completed',
      'This week: 2 completed so far',
    ]);
  });

  it('links each week to the orders completed in it, also a week with none', async () => {
    await show();

    expect(page.link('Week of Mar 9: 0 completed').getAttribute('href')).toBe(
      '/work-orders?completedFrom=2026-03-09&completedTo=2026-03-15',
    );
    expect(page.link('This week: 2 completed so far').getAttribute('href')).toBe(
      '/work-orders?completedFrom=2026-04-13&completedTo=2026-04-19',
    );
  });

  it('has the month next to the title', async () => {
    await show();

    expect(page.link('Completed this month: 17').getAttribute('href')).toBe(
      '/work-orders?completedFrom=2026-04-01&completedTo=2026-04-30',
    );
  });

  it('draws the best week over the full height and nothing for a zero', async () => {
    const week = numbers().completedPerWeek[0];
    await show(
      numbers({
        completedPerWeek: [
          { ...week, count: 4 },
          { ...week, count: 0 },
          { ...week, count: 1 },
        ],
      }),
    );

    expect(bars()).toEqual(['100%', null, '25%']);
  });

  it('marks only the bar of this week, which is not over', async () => {
    await show();

    const marked = columns().map((column) => column.querySelector('.bar.current') !== null);
    expect(marked).toEqual([false, false, false, false, false, false, false, true]);
  });

  it('has only zeros when nothing was completed', async () => {
    const completedPerWeek = numbers().completedPerWeek.map((week) => ({ ...week, count: 0 }));
    await show(numbers({ completedPerWeek, completedThisMonth: 0 }));

    expect(columns()).toHaveLength(8);
    expect(bars()).toEqual(Array(8).fill(null));
    expect(page.link('Completed this month: 0')).toBeTruthy();
  });
});
