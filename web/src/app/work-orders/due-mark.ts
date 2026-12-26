import { Component, computed, input } from '@angular/core';
import { dueText } from '../core/due-text';
import { WorkOrderListItem } from './work-order.model';

/**
 * A mark next to a due date that needs a look: "3 days late" in red, "Due today" or
 * "Due tomorrow" in amber. The server says which orders are late or due soon. The page only
 * counts the days.
 */
@Component({
  selector: 'app-due-mark',
  template: `
    @if (text(); as text) {
      <span [class.overdue]="order().isOverdue" [class.due-soon]="!order().isOverdue">{{
        text
      }}</span>
    }
  `,
})
export class DueMark {
  readonly order = input.required<WorkOrderListItem>();
  /** The day at the company, like "2026-04-01". */
  readonly today = input.required<string>();

  protected readonly text = computed(() => {
    const { dueDate, isOverdue, isDueSoon } = this.order();
    return dueDate && (isOverdue || isDueSoon) ? dueText(dueDate, this.today()) : '';
  });
}
