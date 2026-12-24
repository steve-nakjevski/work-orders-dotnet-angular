import { Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ChangeProblem } from './change-problem';
import { Outcome, problemOf } from './order-changes';
import { LineValues } from './work-order.model';

export interface LineDialogData {
  title: string;
  /** Add or Save. */
  submit: string;
  /** The line as it is, when one is changed. */
  line: LineValues | null;
  send: (line: LineValues) => Promise<Outcome>;
}

type Field = 'description' | 'quantity' | 'unitPrice';

const required: Record<Field, string> = {
  description: 'Enter a description.',
  quantity: 'Enter a quantity.',
  unitPrice: 'Enter a unit price.',
};

/**
 * Adds or changes a line. The page only checks that the fields are filled. The limits are the
 * server's, and its messages show under the fields.
 */
@Component({
  selector: 'app-line-dialog',
  imports: [
    ChangeProblem,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.title }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content>
        <mat-form-field>
          <mat-label>Description</mat-label>
          <input matInput formControlName="description" maxlength="200" />
          @if (errorOf('description'); as error) {
            <mat-error>{{ error }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>Quantity</mat-label>
          <input matInput type="number" formControlName="quantity" min="0" step="0.01" />
          @if (errorOf('quantity'); as error) {
            <mat-error>{{ error }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field>
          <mat-label>Unit price</mat-label>
          <input matInput type="number" formControlName="unitPrice" min="0" step="0.01" />
          <span matTextSuffix>EUR</span>
          @if (errorOf('unitPrice'); as error) {
            <mat-error>{{ error }}</mat-error>
          }
        </mat-form-field>
        <app-change-problem [outcome]="problem()" (reloaded)="ref.close()" />
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button matButton type="button" mat-dialog-close>Back</button>
        <button matButton="filled" type="submit" [disabled]="sending()">{{ data.submit }}</button>
      </mat-dialog-actions>
    </form>
  `,
  styles: `
    mat-dialog-content {
      display: flex;
      flex-direction: column;
      gap: 4px;
    }
  `,
})
export class LineDialog {
  protected readonly data = inject<LineDialogData>(MAT_DIALOG_DATA);
  protected readonly ref = inject(MatDialogRef<LineDialog>);

  protected readonly form = new FormGroup({
    description: new FormControl(this.data.line?.description ?? '', {
      nonNullable: true,
      validators: Validators.required,
    }),
    quantity: new FormControl(this.data.line?.quantity ?? null, Validators.required),
    unitPrice: new FormControl(this.data.line?.unitPrice ?? null, Validators.required),
  });
  protected readonly sending = signal(false);
  protected readonly problem = signal<Outcome | null>(null);

  protected errorOf(field: Field): string | null {
    const control = this.form.controls[field];
    return control.hasError('required') ? required[field] : (control.getError('server') ?? null);
  }

  protected async submit(): Promise<void> {
    const { description, quantity, unitPrice } = this.form.getRawValue();
    if (this.form.invalid || quantity === null || unitPrice === null) {
      return;
    }

    this.sending.set(true);
    const outcome = await this.data.send({ description: description.trim(), quantity, unitPrice });
    this.sending.set(false);

    if (outcome.kind === 'ok' || outcome.kind === 'gone') {
      this.ref.close();
    } else {
      this.problem.set(problemOf(outcome, this.form));
    }
  }
}
