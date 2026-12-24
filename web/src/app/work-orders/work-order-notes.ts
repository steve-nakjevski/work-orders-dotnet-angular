import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, signal } from '@angular/core';
import {
  FormControl,
  FormGroup,
  FormGroupDirective,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { Outcome, problemOf } from '../core/outcome';
import { ChangeProblem } from './change-problem';
import { OrderChanges } from './order-changes';
import { WorkOrder } from './work-order.model';
import { WorkOrdersApi } from './work-orders.api';

/** The notes of an order, and the field for a new one when the server allows it. */
@Component({
  selector: 'app-work-order-notes',
  imports: [
    ChangeProblem,
    DatePipe,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  templateUrl: './work-order-notes.html',
  styleUrl: './work-order-notes.css',
})
export class WorkOrderNotes {
  private readonly api = inject(WorkOrdersApi);
  protected readonly changes = inject(OrderChanges);

  readonly order = input.required<WorkOrder>();

  protected readonly canAdd = computed(() =>
    this.order().allowedActions.some((allowed) => allowed.action === 'addNote'),
  );
  protected readonly form = new FormGroup({
    text: new FormControl('', { nonNullable: true, validators: Validators.required }),
  });
  protected readonly problem = signal<Outcome | null>(null);

  protected error(): string | null {
    const control = this.form.controls.text;
    return control.hasError('required') ? 'Enter a note.' : (control.getError('server') ?? null);
  }

  /** The text stays in the field until the server has the note. */
  protected async add(form: FormGroupDirective): Promise<void> {
    if (this.form.invalid) {
      return;
    }

    const text = this.form.controls.text.value.trim();
    const outcome = await this.changes.send((order) => this.api.addNote(order.id, text));

    if (outcome.kind === 'ok') {
      form.resetForm();
    }
    this.problem.set(problemOf(outcome, this.form));
  }
}
