import { TestBed } from '@angular/core/testing';
import { Theme } from './theme';

describe('Theme', () => {
  const html = document.documentElement;
  const start = () => TestBed.inject(Theme);

  /** A browser with blocked storage throws on every use of it. */
  function blockStorage(): void {
    const refuse = () => {
      throw new DOMException('The operation is insecure.', 'SecurityError');
    };
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(refuse);
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(refuse);
    vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(refuse);
  }

  afterEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
    html.removeAttribute('data-theme');
  });

  it('follows the system when nothing is saved', () => {
    const theme = start();

    expect(theme.choice()).toBe('system');
    expect(html.hasAttribute('data-theme')).toBe(false);
  });

  for (const saved of ['light', 'dark'] as const) {
    it(`starts with the saved choice ${saved}`, () => {
      localStorage.setItem('theme', saved);

      const theme = start();

      expect(theme.choice()).toBe(saved);
      expect(html.dataset['theme']).toBe(saved);
    });
  }

  it('follows the system when the saved value is not a theme', () => {
    localStorage.setItem('theme', 'purple');

    const theme = start();

    expect(theme.choice()).toBe('system');
    expect(html.hasAttribute('data-theme')).toBe(false);
  });

  it('shows a new choice at once and keeps it for the next visit', () => {
    const theme = start();

    theme.choose('dark');

    expect(theme.choice()).toBe('dark');
    expect(html.dataset['theme']).toBe('dark');
    expect(localStorage.getItem('theme')).toBe('dark');
  });

  it('gives the theme back to the system and keeps nothing', () => {
    localStorage.setItem('theme', 'dark');
    const theme = start();

    theme.choose('system');

    expect(theme.choice()).toBe('system');
    expect(html.hasAttribute('data-theme')).toBe(false);
    expect(localStorage.getItem('theme')).toBeNull();
  });

  describe('when the browser blocks the storage', () => {
    // The value is there, and the app can't reach it.
    beforeEach(() => {
      localStorage.setItem('theme', 'dark');
      blockStorage();
    });

    it('follows the system', () => {
      const theme = start();

      expect(theme.choice()).toBe('system');
      expect(html.hasAttribute('data-theme')).toBe(false);
    });

    it('shows a choice for this visit', () => {
      const theme = start();

      theme.choose('light');
      expect(theme.choice()).toBe('light');
      expect(html.dataset['theme']).toBe('light');

      theme.choose('system');
      expect(theme.choice()).toBe('system');
      expect(html.hasAttribute('data-theme')).toBe(false);

      vi.restoreAllMocks();
      expect(localStorage.getItem('theme')).toBe('dark');
    });
  });
});
