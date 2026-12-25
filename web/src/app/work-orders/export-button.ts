import { Component, inject, input, output, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { firstValueFrom } from 'rxjs';
import { apiErrorOfFile } from '../core/api-error';
import { Icon } from '../core/icon';
import { saveFile } from '../core/save-file';
import { ListFilters } from './list-filters';
import { WorkOrdersApi } from './work-orders.api';

/** Exports what the filters on the screen show, on all pages. */
@Component({
  selector: 'app-export-button',
  imports: [Icon, MatButtonModule],
  template: `
    <button matButton="outlined" type="button" [disabled]="exporting()" (click)="export()">
      <app-icon name="download" />
      @if (exporting()) {
        Exporting...
      } @else {
        Export to Excel
      }
    </button>
  `,
})
export class ExportButton {
  readonly filters = input.required<ListFilters>();
  /** The message of a refused export, and null when a new one starts. */
  readonly problem = output<string | null>();

  private readonly api = inject(WorkOrdersApi);
  protected readonly exporting = signal(false);

  /** A click while one export runs does nothing. A refused export saves no file. */
  protected async export(): Promise<void> {
    if (this.exporting()) {
      return;
    }

    this.exporting.set(true);
    this.problem.emit(null);

    try {
      const file = await firstValueFrom(this.api.export(this.filters()));
      saveFile(file.content, file.name);
    } catch (caught) {
      const error = await apiErrorOfFile(caught);
      // After a 401 the login page opens, and it says that the login has ended.
      if (error.status !== 401) {
        const tooLong = error.status === 400 ? error.message : null;
        this.problem.emit(tooLong ?? 'The export did not work. Try again.');
      }
    } finally {
      this.exporting.set(false);
    }
  }
}
