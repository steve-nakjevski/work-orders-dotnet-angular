const DAY = 24 * 60 * 60 * 1000;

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

/** How far a due date is from today: "3 days late", "Due tomorrow" or "Due in 4 days". */
export function dueText(dueDate: string, today: string): string {
  const days = (Date.parse(dueDate) - Date.parse(today)) / DAY;

  if (days < 0) {
    return `${-days} ${plural(-days, 'day')} late`;
  }
  switch (days) {
    case 0:
      return 'Due today';
    case 1:
      return 'Due tomorrow';
    default:
      return `Due in ${days} days`;
  }
}

/** The day "2026-12-14" as "Dec 14". */
export const shortDay = (day: string) => monthAndDay.format(new Date(day));

export const plural = (count: number, noun: string) => (count === 1 ? noun : `${noun}s`);
