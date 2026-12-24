import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, Injector, input, Type } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { ConfirmDialog, ConfirmDialogData } from './confirm-dialog';
import { LineDialog, LineDialogData } from './line-dialog';
import { OrderChanges } from './order-changes';
import { LineKind, lineKindNames, WorkOrder, WorkOrderLine } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

const addTitles: Record<LineKind, string> = { labour: 'Add labour', part: 'Add part' };

/** The labour and the parts of an order with their totals. The server adds them up. */
@Component({
  selector: 'app-work-order-lines',
  imports: [CurrencyPipe, DecimalPipe, MatButtonModule],
  templateUrl: './work-order-lines.html',
  styleUrl: './work-order-lines.css',
})
export class WorkOrderLines {
  private readonly api = inject(WorkOrdersApi);
  private readonly dialog = inject(MatDialog);
  /** The dialogs open outside this page. With this they still find the order of the page. */
  private readonly injector = inject(Injector);
  protected readonly changes = inject(OrderChanges);

  readonly order = input.required<WorkOrder>();

  protected readonly canEdit = computed(() =>
    this.order().allowedActions.some((allowed) => allowed.action === 'editLines'),
  );
  protected readonly kindNames = lineKindNames;

  protected add(kind: LineKind): void {
    this.open<LineDialogData>(LineDialog, {
      title: addTitles[kind],
      submit: 'Add',
      line: null,
      send: (line) =>
        this.changes.send((order) => this.api.addLine(order.id, kind, line, order.version)),
    });
  }

  protected edit(line: WorkOrderLine): void {
    this.open<LineDialogData>(LineDialog, {
      title: 'Edit line',
      submit: 'Save',
      line,
      send: (values) =>
        this.changes.send((order) => this.api.updateLine(order.id, line.id, values, order.version)),
    });
  }

  protected remove(line: WorkOrderLine): void {
    this.open<ConfirmDialogData>(ConfirmDialog, {
      text: `The line "${line.description}" will be removed from the order.`,
      confirm: 'Remove line',
      send: () =>
        this.changes.send((order) => this.api.removeLine(order.id, line.id, order.version)),
    });
  }

  private open<Data>(dialog: Type<unknown>, data: Data): void {
    this.dialog.open(dialog, { data, injector: this.injector, width: '420px' });
  }
}
