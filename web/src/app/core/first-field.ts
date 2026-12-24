import {
  afterNextRender,
  booleanAttribute,
  Directive,
  ElementRef,
  inject,
  input,
} from '@angular/core';

/**
 * Marks the first field of a form. It gets the focus when the form shows, so the user can type
 * at once. The layout looks for the mark too, and leaves the focus there after a change of page.
 */
@Directive({
  selector: '[appFirstField]',
  host: { '[attr.data-first-field]': 'on() ? "" : null' },
})
export class FirstField {
  /** A form can have another first field from case to case. */
  readonly on = input(true, { alias: 'appFirstField', transform: booleanAttribute });

  constructor() {
    const field = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    afterNextRender(() => {
      if (this.on()) {
        field.focus();
      }
    });
  }
}
