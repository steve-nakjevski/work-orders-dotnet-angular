import { EmailParts } from './email-parts';

describe('EmailParts', () => {
  const parts = (email: string) => new EmailParts().transform(email);

  it('ends a part after the @ and starts one at every dot', () => {
    expect(parts('office@bakery-sommer.example.com')).toEqual([
      'office@',
      'bakery-sommer',
      '.example',
      '.com',
    ]);
    expect(parts('mara.lind@example.com')).toEqual(['mara', '.lind@', 'example', '.com']);
  });

  it('keeps a text without @ and dots in one part', () => {
    expect(parts('office')).toEqual(['office']);
  });
});
