import { safeReturnUrl } from './return-url';

describe('safeReturnUrl', () => {
  it('keeps an address inside the app', () => {
    expect(safeReturnUrl('/work-orders?status=new&page=2')).toBe('/work-orders?status=new&page=2');
  });

  it.each([
    ['nothing', null],
    ['an empty text', ''],
    ['another site', 'https://example.com/work-orders'],
    ['another site without a scheme', '//example.com'],
    ['a backslash, which browsers read as a slash', '/\\example.com'],
    ['a script', 'javascript:alert(1)'],
    ['a path without a leading slash', 'work-orders'],
    ['the login page itself', '/login?returnUrl=%2Fwork-orders'],
  ])('answers the start page for %s', (_, value) => {
    expect(safeReturnUrl(value)).toBe('/');
  });
});
