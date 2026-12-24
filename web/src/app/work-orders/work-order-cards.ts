import { DatePipe } from '@angular/common';
import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Session } from '../core/session';
import { StatusLabel } from './status-label';
import { priorityNames, WorkOrderListItem } from './work-order.model';

/** The orders of the list as cards, for a screen that is too narrow for the table. */
@Component({
  selector: 'app-work-order-cards',
  imports: [DatePipe, RouterLink, StatusLabel],
  templateUrl: './work-order-cards.html',
  styleUrl: './work-order-cards.css',
})
export class WorkOrderCards {
  private readonly session = inject(Session);

  readonly orders = input.required<WorkOrderListItem[]>();

  /** A technician's list has only their own orders, so the technician row says nothing. */
  protected readonly isManager = computed(() => this.session.user()?.role === 'manager');
  protected readonly priorityNames = priorityNames;
}
