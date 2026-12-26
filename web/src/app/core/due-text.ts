const DAY = 24 * 60 * 60 * 1000;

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

export const plural = (count: number, noun: string) => (count === 1 ? noun : `${noun}s`);
