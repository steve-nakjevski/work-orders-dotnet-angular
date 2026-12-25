import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { openOf, withStatus } from './dashboard-links';
import { plural } from './dashboard-text';
import { DashboardNumbers } from './dashboard.model';

/** The open orders of each technician, and the ones that nobody has yet. For managers only. */
@Component({
  selector: 'app-technician-bars',
  imports: [RouterLink],
  templateUrl: './technician-bars.html',
  styleUrl: './technician-bars.css',
})
export class TechnicianBars {
  readonly numbers = input.required<DashboardNumbers>();

  protected readonly technicians = computed(() => {
    const numbers = this.numbers();
    const technicians = numbers.openPerTechnician ?? [];
    const highest = Math.max(...technicians.map(({ count }) => count));

    return technicians.map(({ technicianId, name, count }) => ({
      id: technicianId,
      name,
      count,
      list: openOf(numbers, technicianId),
      width: (count / highest) * 100,
    }));
  });
  // A new order never has a technician, and every other open order has one.
  protected readonly notAssigned = computed(
    () => this.numbers().open.find(({ status }) => status === 'new')?.count ?? 0,
  );

  protected readonly notAssignedList = withStatus('new');
  protected readonly plural = plural;
}
