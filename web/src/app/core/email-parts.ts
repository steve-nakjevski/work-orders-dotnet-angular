import { Pipe, PipeTransform } from '@angular/core';

/**
 * An email in the parts where a line may end: after the @ and before a dot. The page puts a
 * break point between them, so a long address does not break inside a word.
 */
@Pipe({ name: 'emailParts' })
export class EmailParts implements PipeTransform {
  transform(email: string): string[] {
    return email.split(/(?<=@)|(?=\.)/);
  }
}
