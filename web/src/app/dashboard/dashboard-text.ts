// A day like "2026-12-14" is read as midnight UTC, so it is written in UTC too.
const monthAndDay = new Intl.DateTimeFormat('en', {
  month: 'short',
  day: 'numeric',
  timeZone: 'UTC',
});

/** A part as a percentage. It says 0% and 100% only when that is exact. */
export function share(part: number, whole: number): string {
  const percent = Math.round((part / whole) * 100);

  if (percent === 0 && part > 0) {
    return 'under 1%';
  }
  if (percent === 100 && part < whole) {
    return '99%';
  }
  return `${percent}%`;
}

/** The day "2026-12-14" as "Dec 14". */
export const shortDay = (day: string) => monthAndDay.format(new Date(day));
