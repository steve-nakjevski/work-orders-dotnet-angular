import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Session } from '../core/session';
import { ShortDate } from '../core/short-date';
import { DueMark } from './due-mark';
import { StatusLabel } from './status-label';
import { TechnicianName } from './technician-name';
import { priorityNames, WorkOrderListItem } from './work-order.model';

/** The orders of the list as cards, for a screen that is too narrow for the table. */
@Component({
  selector: 'app-work-order-cards',
  imports: [DueMark, RouterLink, ShortDate, StatusLabel, TechnicianName],
  templateUrl: './work-order-cards.html',
  styleUrl: './work-order-cards.css',
})
export class WorkOrderCards {
  private readonly session = inject(Session);

  readonly orders = input.required<WorkOrderListItem[]>();
  /** The day at the company, like "2026-04-01". */
  readonly today = input.required<string>();

  /** A technician's list has only their own orders, so the technician row says nothing. */
  protected readonly isManager = computed(() => this.session.user()?.role === 'manager');
  protected readonly priorityNames = priorityNames;
}
