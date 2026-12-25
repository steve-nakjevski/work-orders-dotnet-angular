import {
  addDays,
  dayOf,
  daysBetween,
  firstDayOfMonth,
  moveByDays,
  startOf,
  startOfWeek,
} from './company-time';

// The same cases as CompanyTimeTests.cs.
describe('company time', () => {
  it.each([
    ['2026-01-15T22:59:00Z', '2026-01-15'],
    ['2026-01-15T23:00:00Z', '2026-01-16'],
    ['2026-07-01T21:59:00Z', '2026-07-01'],
    ['2026-07-01T22:00:00Z', '2026-07-02'],
  ])('at %s the company has %s', (moment, day) => {
    expect(dayOf(new Date(moment))).toBe(day);
  });

  it.each([
    ['2026-01-15', '2026-01-14T23:00:00.000Z'],
    ['2026-07-01', '2026-06-30T22:00:00.000Z'],
    ['2026-03-29', '2026-03-28T23:00:00.000Z'],
    ['2026-03-30', '2026-03-29T22:00:00.000Z'],
    ['2026-10-25', '2026-10-24T22:00:00.000Z'],
    ['2026-10-26', '2026-10-25T23:00:00.000Z'],
  ])('%s starts at %s', (day, start) => {
    expect(startOf(day).toISOString()).toBe(start);
  });

  it.each([
    ['2026-04-05', '2026-03-30'],
    ['2026-04-06', '2026-04-06'],
    ['2026-04-08', '2026-04-06'],
    ['2027-01-01', '2026-12-28'],
  ])('the week of %s starts on Monday %s', (day, monday) => {
    expect(startOfWeek(day)).toBe(monday);
  });

  it('keeps the time on the clock when a move crosses a clock change', () => {
    const inWinter = new Date('2026-03-28T08:30:00Z');

    expect(moveByDays(inWinter, 1).toISOString()).toBe('2026-03-29T07:30:00.000Z');
    expect(moveByDays(inWinter, 365).toISOString()).toBe('2027-03-28T07:30:00.000Z');
    expect(moveByDays(inWinter, -1).toISOString()).toBe('2026-03-27T08:30:00.000Z');
  });

  it('counts days over months, years and clock changes', () => {
    expect(addDays('2026-12-31', 1)).toBe('2027-01-01');
    expect(addDays('2028-03-01', -1)).toBe('2028-02-29');
    expect(daysBetween('2026-06-15', '2026-12-25')).toBe(193);
    expect(daysBetween('2026-12-25', '2026-06-15')).toBe(-193);
    expect(firstDayOfMonth(2026, 13)).toBe('2027-01-01');
  });
});
