import { Component, input } from '@angular/core';
import { statusNames, WorkOrderStatus } from './work-order.model';

/**
 * The status as a small coloured label. The colour is extra: the name is always written out.
 * Completed also has a check, because its green is close to the teal of In progress.
 */
@Component({
  selector: 'app-status-label',
  template: '{{ names[status()] }}',
  styleUrl: './status-label.css',
  host: { '[class]': 'status()' },
})
export class StatusLabel {
  readonly status = input.required<WorkOrderStatus>();

  protected readonly names = statusNames;
}
