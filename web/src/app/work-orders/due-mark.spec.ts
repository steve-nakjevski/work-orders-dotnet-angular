import { TestBed } from '@angular/core/testing';
import { order, TODAY } from '../testing/work-order-list';
import { WorkOrderListItem } from './work-order.model';
import { DueMark } from './due-mark';

describe('DueMark', () => {
  async function show(change: Partial<WorkOrderListItem>): Promise<HTMLElement> {
    const fixture = TestBed.createComponent(DueMark);
    fixture.componentRef.setInput('order', order(change));
    fixture.componentRef.setInput('today', TODAY);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('counts the days of a late order, in red', async () => {
    const mark = await show({ dueDate: '2026-03-17', isOverdue: true });

    expect(mark.textContent.trim()).toBe('3 days late');
    expect(mark.querySelector('.overdue')).not.toBeNull();
    expect(mark.querySelector('.due-soon')).toBeNull();
  });

  it('says today or tomorrow for an order that is due soon, in amber', async () => {
    const today = await show({ dueDate: '2026-03-20', isDueSoon: true });
    const tomorrow = await show({ dueDate: '2026-03-21', isDueSoon: true });

    expect(today.textContent.trim()).toBe('Due today');
    expect(tomorrow.textContent.trim()).toBe('Due tomorrow');
    expect(today.querySelector('.due-soon')).not.toBeNull();
    expect(today.querySelector('.overdue')).toBeNull();
  });

  it('shows nothing when the server marks nothing', async () => {
    // A completed order that was due yesterday is not late, and the page doesn't decide that.
    const done = await show({ dueDate: '2026-03-19', status: 'completed' });
    const later = await show({ dueDate: '2026-03-29' });

    expect(done.textContent.trim()).toBe('');
    expect(later.textContent.trim()).toBe('');
  });
});
