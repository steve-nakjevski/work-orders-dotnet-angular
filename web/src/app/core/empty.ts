import { Component, input } from '@angular/core';
import { Icon, IconName } from './icon';

/**
 * A page or a list with nothing in it: a picture, one sentence that says why, and room for the
 * one button that helps from here.
 */
@Component({
  selector: 'app-empty',
  imports: [Icon],
  template: `
    <span class="picture"><app-icon [name]="icon()" /></span>
    <p role="status">{{ text() }}</p>
    <ng-content />
  `,
  styleUrl: './empty.css',
  host: { class: 'surface' },
})
export class Empty {
  readonly icon = input.required<IconName>();
  readonly text = input.required<string>();
}
