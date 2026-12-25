import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StatusLabel } from '../work-orders/status-label';
import { WorkOrderListItem } from '../work-orders/work-order.model';
import { dueText } from '../core/due-text';

/** The open orders with the earliest due dates. The server picks and sorts them. */
@Component({
  selector: 'app-attention-list',
  imports: [RouterLink, StatusLabel],
  templateUrl: './attention-list.html',
  styleUrl: './attention-list.css',
})
export class AttentionList {
  readonly orders = input.required<WorkOrderListItem[]>();
  /** The day at the company, like "2026-04-01". */
  readonly today = input.required<string>();

  protected readonly rows = computed(() =>
    this.orders().map((order) => ({
      order,
      due: order.dueDate && dueText(order.dueDate, this.today()),
    })),
  );
}
