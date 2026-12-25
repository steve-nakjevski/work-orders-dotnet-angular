import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NORA_ROW, numbers, TIMO_ROW } from '../testing/dashboard';
import { Page } from '../testing/page';
import { TechnicianBars } from './technician-bars';

describe('TechnicianBars', () => {
  let fixture: ComponentFixture<TechnicianBars>;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  async function show(answer = numbers()): Promise<void> {
    fixture = TestBed.createComponent(TechnicianBars);
    fixture.componentRef.setInput('numbers', answer);
    page = new Page(fixture);
    await fixture.whenStable();
  }

  const rows = () => Array.from(page.root.querySelectorAll<HTMLAnchorElement>('li a'));
  const bars = () =>
    rows().map((row) => row.querySelector<HTMLElement>('.bar')?.style.width ?? null);
  const withNew = (count: number) => numbers({ open: [{ status: 'new', count }] });

  it('has a row for each technician in the order of the server', async () => {
    await show();

    expect(page.root.querySelector('h2')?.textContent).toBe('Open orders per technician');
    expect(rows().map((row) => row.textContent?.trim())).toEqual([
      'Timo Berg: 6 open orders',
      'Nora Falk: 1 open order',
    ]);
  });

  it('links each technician to their open orders', async () => {
    await show();

    expect(page.link('Timo Berg: 6 open orders').getAttribute('href')).toBe(
      '/work-orders?status=new&status=assigned&status=inProgress&status=waitingForParts' +
        `&technicianId=${TIMO_ROW.technicianId}`,
    );
  });

  it('draws all bars on one scale, and only the track for a zero', async () => {
    await show(
      numbers({
        openPerTechnician: [
          { ...TIMO_ROW, count: 8 },
          { ...NORA_ROW, count: 2 },
          { technicianId: 'c', name: 'Ida Holm', count: 0 },
        ],
      }),
    );

    expect(bars()).toEqual(['100%', '25%', null]);
    expect(page.root.querySelectorAll('.track')).toHaveLength(3);
  });

  it('links the new orders that nobody has', async () => {
    await show();
    expect(page.link('2 new orders have no technician yet').getAttribute('href')).toBe(
      '/work-orders?status=new',
    );

    await show(withNew(1));
    expect(page.link('1 new order has no technician yet')).toBeTruthy();
  });

  it('says that every open order has a technician when none is new', async () => {
    await show(withNew(0));

    expect(page.text).toContain('Every open order has a technician.');
    expect(rows()).toHaveLength(page.root.querySelectorAll('a').length);
  });

  it('says that there are no technicians', async () => {
    await show(numbers({ openPerTechnician: [] }));

    expect(page.text).toContain('There are no technicians yet.');
    expect(rows()).toEqual([]);
  });
});
