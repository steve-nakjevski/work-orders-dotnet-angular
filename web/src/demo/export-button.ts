import { Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { Icon } from '../app/core/icon';
import { ListFilters } from '../app/work-orders/list-filters';

/** The server makes the Excel file, so the demo shows the button without its function. */
@Component({
  selector: 'app-export-button',
  imports: [Icon, MatButtonModule],
  template: `
    <button matButton="outlined" type="button" disabled aria-describedby="export-note">
      <app-icon name="download" />Export to Excel
    </button>
    <span id="export-note">Works in the full version</span>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      align-items: center;
    }

    span {
      color: var(--color-text-muted);
      font: var(--type-small);
    }
  `,
})
export class ExportButton {
  /** The list passes the same things as to the real button. */
  readonly filters = input.required<ListFilters>();
  readonly problem = output<string | null>();
}
