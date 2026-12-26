import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { Icon, IconName } from '../core/icon';
import { StatusLabel } from './status-label';
import { HistoryEntry, statusNames, WorkOrderStatus } from './work-order.model';

const names: Record<string, string> = {
  create: 'Created',
  assign: 'Assigned',
  reassign: 'Reassigned',
  unassign: 'Unassigned',
  start: 'Started',
  waitForParts: 'Set to waiting for parts',
  resume: 'Resumed',
  complete: 'Completed',
  reopen: 'Reopened',
  close: 'Closed',
  cancel: 'Cancelled',
};

const icons: Record<string, IconName> = {
  create: 'add',
  assign: 'person_add',
  reassign: 'swap_horiz',
  unassign: 'person_remove',
  start: 'play_arrow',
  waitForParts: 'hourglass_empty',
  resume: 'resume',
  complete: 'check',
  reopen: 'replay',
  close: 'lock',
  cancel: 'block',
};

/** What happened to an order, oldest first, as the server wrote it down. */
@Component({
  selector: 'app-work-order-history',
  imports: [DatePipe, Icon, StatusLabel],
  templateUrl: './work-order-history.html',
  styleUrl: './work-order-history.css',
})
export class WorkOrderHistory {
  readonly entries = input.required<HistoryEntry[]>();

  /** A small picture per action. An action the page doesn't know keeps an empty circle. */
  protected readonly icons = icons;

  /** "Reassigned from Timo Berg to Nora Falk". An action without a name here shows as it came. */
  protected describe(entry: HistoryEntry): string {
    const from = entry.fromTechnicianName ? ` from ${entry.fromTechnicianName}` : '';
    const to = entry.toTechnicianName ? ` to ${entry.toTechnicianName}` : '';
    return `${names[entry.action] ?? entry.action}${from}${to}`;
  }

  /** The status an entry led to. Null when the text names it already, like "Cancelled". */
  protected newStatus(entry: HistoryEntry): WorkOrderStatus | null {
    const status = entry.toStatus;
    if (!status || status === entry.fromStatus) {
      return null;
    }

    const action = (names[entry.action] ?? '').toLowerCase();
    return action.includes(statusNames[status].toLowerCase()) ? null : status;
  }
}
