import { FormGroup } from '@angular/forms';
import { apiErrorOf } from './api-error';
import { showFieldErrors } from './server-errors';

/**
 * How a change ended. Busy means that another change was under way and nothing was sent.
 * After noAnswer and serverError nobody knows if the change was saved.
 */
export type Outcome =
  | { kind: 'ok' }
  | { kind: 'busy' }
  | { kind: 'gone' }
  | { kind: 'stale' }
  | { kind: 'noAnswer' }
  | { kind: 'serverError' }
  | { kind: 'rule'; message: string }
  | { kind: 'invalid'; fieldErrors: Record<string, string[]> }
  | { kind: 'failed' };

/** Reads the outcome from a request that failed. */
export function outcomeOf(failure: unknown): Outcome {
  const error = apiErrorOf(failure);

  if (error.status === 0) {
    return { kind: 'noAnswer' };
  }
  if (error.status === 404) {
    return { kind: 'gone' };
  }
  if (error.code === 'work_order.stale_version') {
    return { kind: 'stale' };
  }
  if (error.status === 409 && error.message) {
    return { kind: 'rule', message: error.message };
  }
  if (error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
    return { kind: 'invalid', fieldErrors: error.fieldErrors };
  }
  if (error.status >= 500) {
    // The API saves first and then reads what it saved for the answer. That read can fail.
    return { kind: 'serverError' };
  }
  return { kind: 'failed' };
}

/**
 * What is left to say after a change. Messages for a field go to the field of this form.
 * The answer is empty when there is nothing to say.
 */
export function problemOf(outcome: Outcome, form?: FormGroup): Outcome | null {
  if (outcome.kind === 'ok' || outcome.kind === 'busy' || outcome.kind === 'gone') {
    return null;
  }
  if (outcome.kind === 'invalid') {
    return form && showFieldErrors(form, outcome.fieldErrors) ? null : { kind: 'failed' };
  }
  return outcome;
}
