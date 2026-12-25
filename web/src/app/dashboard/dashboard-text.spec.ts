import { dueText, plural, share, shortDay } from './dashboard-text';

describe('share', () => {
  it('rounds to a whole percentage', () => {
    expect(share(9, 11)).toBe('82%');
    expect(share(1, 8)).toBe('13%');
  });

  it('says 0% and 100% only when that is exact', () => {
    expect(share(0, 11)).toBe('0%');
    expect(share(11, 11)).toBe('100%');
    expect(share(1, 300)).toBe('under 1%');
    expect(share(299, 300)).toBe('99%');
  });
});

describe('dueText', () => {
  const today = '2026-04-15';

  it('counts the days that an order is late', () => {
    expect(dueText('2026-04-14', today)).toBe('1 day late');
    expect(dueText('2026-04-12', today)).toBe('3 days late');
  });

  it('counts the days until an order is due', () => {
    expect(dueText('2026-04-15', today)).toBe('Due today');
    expect(dueText('2026-04-16', today)).toBe('Due tomorrow');
    expect(dueText('2026-04-19', today)).toBe('Due in 4 days');
  });

  it('counts days and not hours when the clock changes', () => {
    expect(dueText('2026-03-30', '2026-03-28')).toBe('Due in 2 days');
    expect(dueText('2026-10-24', '2026-10-26')).toBe('2 days late');
  });

  it('counts across New Year', () => {
    expect(dueText('2027-01-01', '2026-12-31')).toBe('Due tomorrow');
  });
});

describe('shortDay', () => {
  it('writes a day as its month and number', () => {
    expect(shortDay('2026-12-14')).toBe('Dec 14');
    expect(shortDay('2027-01-04')).toBe('Jan 4');
  });
});

describe('plural', () => {
  it('leaves one alone', () => {
    expect(plural(1, 'open order')).toBe('open order');
    expect(plural(0, 'open order')).toBe('open orders');
    expect(plural(11, 'open order')).toBe('open orders');
  });
});
