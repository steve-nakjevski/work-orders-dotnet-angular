import { Component, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { ChangeProblem } from './change-problem';
import { Outcome, problemOf } from '../core/outcome';
import { WorkOrdersApi } from './work-orders.api';

export interface AssignDialogData {
  /** Assign or Reassign. It is the title and the button. */
  action: string;
  send: (technicianId: string) => Promise<Outcome>;
}

/** Lets a manager pick one of the active technicians for the order. */
@Component({
  selector: 'app-assign-dialog',
  imports: [
    ChangeProblem,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatSelectModule,
    ReactiveFormsModule,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.action }}</h2>
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <mat-dialog-content>
        @if (technicians.status() === 'error') {
          <p role="alert">The technicians could not be loaded.</p>
          <button matButton="outlined" type="button" (click)="technicians.reload()">Retry</button>
        } @else if (technicians.hasValue()) {
          <mat-form-field>
            <mat-label>Technician</mat-label>
            <mat-select formControlName="technicianId">
              @for (technician of technicians.value(); track technician.id) {
                <mat-option [value]="technician.id">{{ technician.displayName }}</mat-option>
              }
            </mat-select>
            @if (error(); as error) {
              <mat-error>{{ error }}</mat-error>
            }
          </mat-form-field>
        } @else {
          <p role="status">Loading...</p>
        }
        <app-change-problem [outcome]="problem()" (reloaded)="ref.close()" />
      </mat-dialog-content>
      <mat-dialog-actions align="end">
        <button matButton type="button" mat-dialog-close>Back</button>
        <button matButton="filled" type="submit" [disabled]="sending() || !technicians.hasValue()">
          {{ data.action }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: 'mat-form-field { width: 100%; }',
})
export class AssignDialog {
  private readonly api = inject(WorkOrdersApi);
  protected readonly data = inject<AssignDialogData>(MAT_DIALOG_DATA);
  protected readonly ref = inject(MatDialogRef<AssignDialog>);

  protected readonly technicians = rxResource({ stream: () => this.api.technicians() });
  protected readonly form = new FormGroup({
    technicianId: new FormControl<string | null>(null, Validators.required),
  });
  protected readonly sending = signal(false);
  protected readonly problem = signal<Outcome | null>(null);

  protected error(): string | null {
    const control = this.form.controls.technicianId;
    return control.hasError('required')
      ? 'Pick a technician.'
      : (control.getError('server') ?? null);
  }

  protected async submit(): Promise<void> {
    const technicianId = this.form.controls.technicianId.value;
    if (this.form.invalid || !technicianId) {
      return;
    }

    this.sending.set(true);
    const outcome = await this.data.send(technicianId);
    this.sending.set(false);

    if (outcome.kind === 'ok' || outcome.kind === 'gone') {
      this.ref.close();
    } else {
      this.problem.set(problemOf(outcome, this.form));
    }
  }
}
