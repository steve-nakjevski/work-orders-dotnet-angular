import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { numbers } from '../testing/dashboard';
import { Page } from '../testing/page';
import { order } from '../testing/work-order-list';
import { WorkOrderListItem } from '../work-orders/work-order.model';
import { AttentionList } from './attention-list';

describe('AttentionList', () => {
  let fixture: ComponentFixture<AttentionList>;
  let page: Page;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  async function show(orders: WorkOrderListItem[]): Promise<void> {
    fixture = TestBed.createComponent(AttentionList);
    fixture.componentRef.setInput('orders', orders);
    fixture.componentRef.setInput('today', numbers().today);
    page = new Page(fixture);
    await fixture.whenStable();
  }

  const texts = (selector: string) =>
    Array.from(page.root.querySelectorAll(selector)).map((item) => item.textContent?.trim());

  it('shows what the order is, whose it is and how late it is', async () => {
    await show([order({ dueDate: '2026-04-12', isOverdue: true })]);

    expect(page.root.querySelector('h2')?.textContent).toBe('Needs attention');
    expect(texts('th')).toEqual(['Number', 'Title', 'Customer', 'Status', 'Due']);
    expect(texts('td')).toEqual([
      'WO-000123',
      'Washing machine does not drain',
      'Bakery Sommer',
      'In progress',
      '3 days late',
    ]);
  });

  it('links the number to the order', async () => {
    await show([order({ id: 'b', number: 'WO-000124' })]);

    expect(page.link('WO-000124').getAttribute('href')).toBe('/work-orders/b');
  });

  it('marks the late orders in red and the ones due today or tomorrow in amber', async () => {
    await show([
      order({ id: 'a', dueDate: '2026-04-14', isOverdue: true }),
      order({ id: 'b', dueDate: '2026-04-15', isDueSoon: true }),
      order({ id: 'c', dueDate: '2026-04-16', isDueSoon: true }),
      order({ id: 'd', dueDate: '2026-04-19' }),
    ]);

    expect(texts('td:last-child')).toEqual([
      '1 day late',
      'Due today',
      'Due tomorrow',
      'Due in 4 days',
    ]);
    expect(texts('.overdue')).toEqual(['1 day late']);
    expect(texts('.due-soon')).toEqual(['Due today', 'Due tomorrow']);
  });

  it('says that nothing needs attention', async () => {
    await show([]);

    expect(page.text).toContain('Nothing needs attention.');
    expect(page.root.querySelector('table')).toBeNull();
  });
});
