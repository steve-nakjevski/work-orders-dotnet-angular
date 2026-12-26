import { Component, input } from '@angular/core';

export type LoadingShape = 'table' | 'cards' | 'rows' | 'order' | 'dashboard' | 'form';

/**
 * A page that is loading. A screen reader hears "Loading..." at once. The eye gets grey blocks
 * in the shape of the page, but only after 200 ms, so a fast answer shows no blocks at all.
 * The wait is an animation delay in the style sheet, so there is no timer to clean up.
 */
@Component({
  selector: 'app-loading',
  templateUrl: './loading.html',
  styleUrl: './loading.css',
})
export class Loading {
  readonly shape = input.required<LoadingShape>();

  protected readonly four = [1, 2, 3, 4];
  protected readonly six = [1, 2, 3, 4, 5, 6];
}
