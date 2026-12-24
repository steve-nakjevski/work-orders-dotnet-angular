import { Directive, ElementRef, inject, Injector } from '@angular/core';
import { NG_VALIDATORS, NgControl, ValidationErrors, Validator } from '@angular/forms';

export const HALF_DATE = 'Enter a full date.';

/**
 * A date field of the browser has an empty value until the whole date is typed. Only the browser
 * knows that a part is there. Without this check half a date counts as no date, and a save would
 * remove the date that was there before.
 */
@Directive({
  selector: 'input[appDateField]',
  providers: [{ provide: NG_VALIDATORS, useExisting: DateField, multi: true }],
  host: { '(blur)': 'check()' },
})
export class DateField implements Validator {
  private readonly field = inject<ElementRef<HTMLInputElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);

  validate(): ValidationErrors | null {
    return this.field.validity.badInput ? { halfDate: true } : null;
  }

  /**
   * The value stays empty while a part is typed, so the form hears of no change and does not
   * check by itself. No change is reported here either: the value is the same as before.
   */
  protected check(): void {
    // The control asks for its validators, so this class can't ask for the control at the start.
    this.injector.get(NgControl).control?.updateValueAndValidity({ emitEvent: false });
  }
}
