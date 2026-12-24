import { FormGroup } from '@angular/forms';

/**
 * Puts the messages of the server on the fields they belong to, and says if one found its field.
 * A message goes away with the next key in its field, because the validators run again.
 */
export function showFieldErrors(form: FormGroup, errors: Record<string, string[]>): boolean {
  let shown = false;

  for (const [field, messages] of Object.entries(errors)) {
    const control = form.get(field);
    if (control) {
      control.setErrors({ server: messages.join(' ') });
      control.markAsTouched();
      shown = true;
    }
  }

  return shown;
}
