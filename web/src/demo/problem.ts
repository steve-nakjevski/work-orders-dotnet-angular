import { Refusal } from './status-rules';

/** A refused request. The API answers with the same status and the same problem details. */
export class Problem {
  constructor(
    readonly status: number,
    readonly body: { code: string; detail?: string; errors?: Record<string, string[]> },
  ) {}
}

export const notLoggedIn = () => new Problem(401, { code: 'auth.not_logged_in' });

export const wrongLogin = () =>
  new Problem(401, {
    code: 'auth.invalid_credentials',
    detail: 'The email or the password is wrong.',
  });

export const forbidden = () => new Problem(403, { code: 'auth.forbidden' });

/** The API has no such address at all. It says that without a text. */
export const noSuchAddress = () => new Problem(404, { code: 'request.not_found' });

export const notFound = () =>
  new Problem(404, { code: 'request.not_found', detail: 'Nothing is at this address.' });

export const invalid = (errors: Record<string, string[]>) =>
  new Problem(400, { code: 'request.invalid', errors });

const orderProblems = {
  role_not_allowed: [403, "Your role can't do this."],
  action_not_allowed: [409, "This action isn't possible for this order right now."],
  comment_required: [409, 'A comment is required.'],
  labour_required: [409, 'The order needs at least one labour line.'],
  technician_not_available: [409, 'The order can be assigned only to an active technician.'],
  customer_archived: [409, "An archived customer can't get new orders."],
  customer_locked: [409, 'The customer can be changed only while the order is New.'],
  stale_version: [409, 'Someone else changed this order. Reload it and try again.'],
  line_not_found: [404, "The line doesn't exist on this order."],
} as const satisfies Record<string, readonly [number, string]> & Record<Refusal, unknown>;

export function orderProblem(name: keyof typeof orderProblems): Problem {
  const [status, detail] = orderProblems[name];
  return new Problem(status, { code: `work_order.${name}`, detail });
}
