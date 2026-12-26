import { DOCUMENT, inject, Injectable, signal } from '@angular/core';

export type ThemeChoice = 'system' | 'light' | 'dark';

/** The key in localStorage. public/theme.js reads it too, before the app starts. */
const KEY = 'theme';

/** The storage holds "light" or "dark". Nothing, or anything else, means the system. */
function saved(): ThemeChoice {
  try {
    const value = localStorage.getItem(KEY);
    return value === 'light' || value === 'dark' ? value : 'system';
  } catch {
    return 'system';
  }
}

function save(choice: ThemeChoice): void {
  try {
    if (choice === 'system') {
      localStorage.removeItem(KEY);
    } else {
      localStorage.setItem(KEY, choice);
    }
  } catch {
    // The browser blocks the storage. The choice holds until the page is closed.
  }
}

/**
 * Light, dark, or what the system has. The choice goes to the html element as data-theme, and
 * the colors in _tokens.scss follow it. For the system there is no attribute: the browser picks
 * the colors itself then, also when the system changes while the app is open.
 */
@Injectable({ providedIn: 'root' })
export class Theme {
  private readonly html = inject(DOCUMENT).documentElement;
  private readonly current = signal(saved());

  readonly choice = this.current.asReadonly();

  constructor() {
    this.show(this.current());
  }

  choose(choice: ThemeChoice): void {
    this.current.set(choice);
    this.show(choice);
    save(choice);
  }

  private show(choice: ThemeChoice): void {
    if (choice === 'system') {
      this.html.removeAttribute('data-theme');
    } else {
      this.html.setAttribute('data-theme', choice);
    }
  }
}
