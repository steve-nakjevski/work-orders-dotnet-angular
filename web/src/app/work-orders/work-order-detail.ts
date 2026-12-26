import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, Injector, signal, Type } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonAppearance, MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { Icon } from '../core/icon';
import { Outcome, problemOf } from '../core/outcome';
import { AssignDialog, AssignDialogData } from './assign-dialog';
import { ChangeProblem } from './change-problem';
import { CommentDialog, CommentDialogData } from './comment-dialog';
import { ConfirmDialog, ConfirmDialogData } from './confirm-dialog';
import { EmailParts } from '../core/email-parts';
import { ListAddress } from '../core/list-address';
import { Loading } from '../core/loading';
import { OrderChanges } from './order-changes';
import { StatusLabel } from './status-label';
import { WorkOrderHistory } from './work-order-history';
import { WorkOrderLines } from './work-order-lines';
import { WorkOrderNotes } from './work-order-notes';
import { WorkOrderSteps } from './work-order-steps';
import { AllowedAction, priorityNames, StatusAction, WorkOrder } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

const statusButtons: Record<StatusAction, string> = {
  start: 'Start',
  waitForParts: 'Wait for parts',
  resume: 'Resume',
  complete: 'Complete',
  reopen: 'Reopen',
  close: 'Close',
  cancel: 'Cancel order',
};

/**
 * The actions that get a button, with its text. An action that is not here shows nothing:
 * addNote and editLines open their sections, edit is a link to the form, changeCustomer is a
 * field of that form, and a name the server adds later is unknown.
 */
const buttonNames = new Map<string, string>([
  ['assign', 'Assign'],
  ['reassign', 'Reassign'],
  ['unassign', 'Unassign'],
  ...Object.entries(statusButtons),
]);

/** The step that moves an order forward is the filled button. Cancel is the quiet one. */
const buttonLooks = new Map<string, MatButtonAppearance>([
  ['assign', 'filled'],
  ['start', 'filled'],
  ['resume', 'filled'],
  ['complete', 'filled'],
  ['close', 'filled'],
  ['cancel', 'text'],
]);

interface ActionButton extends AllowedAction {
  name: string;
  look: MatButtonAppearance;
}

/**
 * One work order with everything a user can do with it. The page never works out what is
 * allowed. The buttons are the allowedActions of the last answer.
 */
@Component({
  selector: 'app-work-order-detail',
  imports: [
    ChangeProblem,
    DatePipe,
    EmailParts,
    Icon,
    Loading,
    MatButtonModule,
    RouterLink,
    StatusLabel,
    WorkOrderHistory,
    WorkOrderLines,
    WorkOrderNotes,
    WorkOrderSteps,
  ],
  providers: [OrderChanges],
  templateUrl: './work-order-detail.html',
  styleUrl: './work-order-detail.css',
})
export class WorkOrderDetail {
  private readonly api = inject(WorkOrdersApi);
  private readonly dialog = inject(MatDialog);
  /** The dialogs open outside this page. With this they still find the order of the page. */
  private readonly injector = inject(Injector);
  protected readonly changes = inject(OrderChanges);
  protected readonly listAddress = inject(ListAddress);

  protected readonly priorityNames = priorityNames;
  /** Why the last action from the row of buttons did not go through. */
  protected readonly problem = signal<Outcome | null>(null);

  protected readonly heading = computed(() => {
    if (this.changes.state() === 'gone') {
      return 'Work order not found';
    }
    const order = this.changes.order();
    return order ? `Work order ${order.number}` : 'Work order';
  });

  protected readonly buttons = computed<ActionButton[]>(() =>
    (this.changes.order()?.allowedActions ?? []).flatMap((allowed) => {
      const name = buttonNames.get(allowed.action);
      const look = buttonLooks.get(allowed.action) ?? 'outlined';
      return name ? [{ ...allowed, name, look }] : [];
    }),
  );

  protected readonly canEdit = computed(
    () =>
      this.changes.order()?.allowedActions.some((allowed) => allowed.action === 'edit') ?? false,
  );

  constructor() {
    // The page stays when the address goes from one order to another, so it follows the id.
    inject(ActivatedRoute)
      .paramMap.pipe(takeUntilDestroyed())
      .subscribe((params) => {
        this.problem.set(null);
        void this.changes.load(params.get('id') ?? '');
      });

    // A dialog is not part of the page. It would stay open on top of the login page.
    inject(DestroyRef).onDestroy(() => this.dialog.closeAll());
  }

  protected run(button: ActionButton): void {
    this.problem.set(null);

    switch (button.action) {
      case 'assign':
      case 'reassign':
        this.open<AssignDialogData>(AssignDialog, {
          action: button.name,
          send: (technicianId) => this.changes.send((order) => this.assign(order, technicianId)),
        });
        break;
      case 'unassign':
        void this.send((order) => this.assign(order, null));
        break;
      default:
        this.runStatus(button.action as StatusAction, button);
    }
  }

  /** Close can't be undone, so it asks first. A required comment is asked for in a dialog. */
  private runStatus(action: StatusAction, button: ActionButton): void {
    const change = (comment: string | null) => (order: WorkOrder) =>
      this.api.changeStatus(order.id, action, comment, order.version);

    if (button.commentRequired) {
      this.open<CommentDialogData>(CommentDialog, {
        action: button.name,
        send: (comment) => this.changes.send(change(comment)),
      });
    } else if (action === 'close') {
      this.open<ConfirmDialogData>(ConfirmDialog, {
        text: "The order will be closed and can't be changed after that.",
        confirm: 'Close order',
        send: () => this.changes.send(change(null)),
      });
    } else {
      void this.send(change(null));
    }
  }

  private assign(order: WorkOrder, technicianId: string | null): Observable<WorkOrder> {
    return this.api.assign(order.id, technicianId, order.version);
  }

  private async send(change: (order: WorkOrder) => Observable<WorkOrder>): Promise<void> {
    this.problem.set(problemOf(await this.changes.send(change)));
  }

  private open<Data>(dialog: Type<unknown>, data: Data): void {
    this.dialog.open(dialog, { data, injector: this.injector, width: '420px' });
  }
}
