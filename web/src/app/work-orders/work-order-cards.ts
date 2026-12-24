import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { StatusLabel } from './status-label';
import { priorityNames, WorkOrderListItem } from './work-order.model';

/** The orders of the list as cards, for a screen that is too narrow for the table. */
@Component({
  selector: 'app-work-order-cards',
  imports: [DatePipe, StatusLabel],
  templateUrl: './work-order-cards.html',
  styleUrl: './work-order-cards.css',
})
export class WorkOrderCards {
  readonly orders = input.required<WorkOrderListItem[]>();

  protected readonly priorityNames = priorityNames;
}
