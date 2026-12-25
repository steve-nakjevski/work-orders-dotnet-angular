import { isDay } from '../app/work-orders/list-filters';
import { invalid } from './problem';

export function trimToNull(value: string | null | undefined): string | null {
  return value?.trim() || null;
}

/** One "@" with text on both sides, no two dots in a row, and no part that starts with one. */
const PLAIN_EMAIL = /^(?!.*\.\.)(?!\.)[^\s@<>()[\]\\,;:"]+@(?!\.)[^\s@<>()[\]\\,;:"]+$/;

/**
 * The checks of a request with the messages of the API, see Rules.cs. A field keeps its first error.
 * The limits are the ones in Limits.cs.
 */
export class Checks {
  private readonly errors: Record<string, string[]> = {};

  /** Every request calls this last. */
  done(): void {
    if (Object.keys(this.errors).length > 0) {
      throw invalid(this.errors);
    }
  }

  add(field: string, message: string): this {
    this.errors[field] ??= [message];
    return this;
  }

  given(field: string, value: unknown): this {
    return value === null || value === undefined || value === ''
      ? this.add(field, 'This field is required.')
      : this;
  }

  text(field: string, value: string | null | undefined, min: number, max: number): this {
    const length = trimToNull(value)?.length;
    if (length === undefined) {
      return this.add(field, 'This field is required.');
    }
    return length < min || length > max
      ? this.add(field, `Use ${min} to ${max} characters.`)
      : this;
  }

  optionalText(field: string, value: string | null | undefined, max: number): this {
    return (trimToNull(value)?.length ?? 0) > max
      ? this.add(field, `Use up to ${max} characters.`)
      : this;
  }

  email(field: string, value: string | null | undefined, max: number): this {
    this.optionalText(field, value, max);
    const text = trimToNull(value);
    return text !== null && !PLAIN_EMAIL.test(text)
      ? this.add(field, 'Enter a valid email address.')
      : this;
  }

  /** A whole number from the address, like the page. */
  range(field: string, value: number | null, min: number, max: number): this {
    return value !== null && !(value >= min && value <= max)
      ? this.add(field, `Use a number from ${min} to ${max}.`)
      : this;
  }

  amount(
    field: string,
    value: number | null | undefined,
    max: number,
    { aboveZero }: { aboveZero: boolean },
  ): this {
    if (value === null || value === undefined) {
      return this.add(field, 'This field is required.');
    }
    if (value < 0 || value > max || (aboveZero && value === 0)) {
      return this.add(
        field,
        aboveZero ? `Use a number above 0, up to ${max}.` : `Use a number from 0 to ${max}.`,
      );
    }
    return Math.round(value * 100) / 100 === value
      ? this
      : this.add(field, 'Use at most 2 decimals.');
  }

  day(field: string, value: string | null | undefined): this {
    return value && !isDay(value) ? this.add(field, 'Use a date from 2000 to 2100.') : this;
  }

  choice(field: string, value: string | null | undefined, choices: readonly string[]): this {
    return value && !choices.includes(value)
      ? this.add(field, 'This value is not one of the choices.')
      : this;
  }
}
