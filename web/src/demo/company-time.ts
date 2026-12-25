/**
 * Days and times at the company, like CompanyTime.cs in the API. A day is text like "2026-03-29",
 * so days compare and sort as text. A moment is a Date.
 */
const ZONE = 'Europe/Berlin';

const clock = new Intl.DateTimeFormat('en-CA', {
  timeZone: ZONE,
  hourCycle: 'h23',
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
  hour: '2-digit',
  minute: '2-digit',
  second: '2-digit',
});

const DAY = 24 * 60 * 60 * 1000;

/** What the clock at the company shows at this moment, written as if it were a UTC time. */
function clockAt(moment: Date): number {
  const part = Object.fromEntries(
    clock.formatToParts(moment).map((p) => [p.type, Number(p.value)]),
  );
  return Date.UTC(
    part['year'],
    part['month'] - 1,
    part['day'],
    part['hour'],
    part['minute'],
    part['second'],
  );
}

/** The day at the company at this moment. */
export function dayOf(moment: Date): string {
  return new Date(clockAt(moment)).toISOString().slice(0, 10);
}

/** Midnight at the company. A day with a clock change has 23 or 25 hours, so this asks the zone. */
export function startOf(day: string): Date {
  return atClock(Date.parse(day));
}

export function addDays(day: string, days: number): string {
  return new Date(Date.parse(day) + days * DAY).toISOString().slice(0, 10);
}

export function daysBetween(from: string, to: string): number {
  return Math.round((Date.parse(to) - Date.parse(from)) / DAY);
}

/** The same time on the clock some days later. */
export function moveByDays(moment: Date, days: number): Date {
  return atClock(clockAt(moment) + days * DAY);
}

/** The Monday of the week of this day. getUTCDay starts with 0 for Sunday. */
export function startOfWeek(day: string): string {
  return addDays(day, -((new Date(day).getUTCDay() + 6) % 7));
}

export function firstDayOfMonth(year: number, month: number): string {
  return new Date(Date.UTC(year, month - 1, 1)).toISOString().slice(0, 10);
}

/**
 * The moment when the clock at the company shows this time. The first guess uses the offset an hour or
 * two away from the moment, so the second one corrects it when the clock changes in between.
 */
function atClock(shown: number): Date {
  const guess = new Date(shown - offsetAt(new Date(shown)));
  return new Date(shown - offsetAt(guess));
}

function offsetAt(moment: Date): number {
  return clockAt(moment) - Math.floor(moment.getTime() / 1000) * 1000;
}
