import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import { StatusLabel } from './status-label';
import { HistoryEntry } from './work-order.model';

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

/** What happened to an order, oldest first, as the server wrote it down. */
@Component({
  selector: 'app-work-order-history',
  imports: [DatePipe, StatusLabel],
  templateUrl: './work-order-history.html',
  styleUrl: './work-order-history.css',
})
export class WorkOrderHistory {
  readonly entries = input.required<HistoryEntry[]>();

  /** "Reassigned from Timo Berg to Nora Falk". An action without a name here shows as it came. */
  protected describe(entry: HistoryEntry): string {
    const from = entry.fromTechnicianName ? ` from ${entry.fromTechnicianName}` : '';
    const to = entry.toTechnicianName ? ` to ${entry.toTechnicianName}` : '';
    return `${names[entry.action] ?? entry.action}${from}${to}`;
  }
}
