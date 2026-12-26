import { ShortDate } from './short-date';

describe('ShortDate', () => {
  const pipe = new ShortDate();

  it('leaves out the year of today', () => {
    expect(pipe.transform('2026-03-29', '2026-04-15')).toBe('Mar 29');
    expect(pipe.transform('2026-12-31', '2026-01-01')).toBe('Dec 31');
  });

  it('writes the year when it is another one', () => {
    expect(pipe.transform('2025-12-31', '2026-01-01')).toBe('Dec 31, 2025');
    expect(pipe.transform('2027-01-04', '2026-12-28')).toBe('Jan 4, 2027');
  });

  it('takes a moment as well as a day', () => {
    expect(pipe.transform('2026-03-10T09:00:00Z', '2026-04-15')).toBe('Mar 10');
    expect(pipe.transform('2025-03-10T09:00:00Z', '2026-04-15')).toBe('Mar 10, 2025');
  });

  it('writes nothing without a date', () => {
    expect(pipe.transform(null, '2026-04-15')).toBe('');
  });
});
