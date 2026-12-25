import { share, shortDay } from './dashboard-text';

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

describe('shortDay', () => {
  it('writes a day as its month and number', () => {
    expect(shortDay('2026-12-14')).toBe('Dec 14');
    expect(shortDay('2027-01-04')).toBe('Jan 4');
  });
});
