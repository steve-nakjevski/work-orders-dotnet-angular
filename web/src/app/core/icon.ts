import { Component, input } from '@angular/core';

export type IconName =
  | 'add'
  | 'arrow_back'
  | 'assignment'
  | 'bar_chart'
  | 'check'
  | 'chevron_left'
  | 'chevron_right'
  | 'close'
  | 'dashboard'
  | 'download'
  | 'group'
  | 'logout'
  | 'menu';

/**
 * A small picture next to a text, in the color of that text. The text says what the control
 * does, so a screen reader skips the picture.
 */
@Component({
  selector: 'app-icon',
  template: '',
  styleUrl: './icon.css',
  host: { 'aria-hidden': 'true', '[attr.data-icon]': 'name()' },
})
export class Icon {
  readonly name = input.required<IconName>();
}
