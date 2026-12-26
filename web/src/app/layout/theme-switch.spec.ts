import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ThemeSwitch } from './theme-switch';

describe('ThemeSwitch', () => {
  const html = document.documentElement;
  let fixture: ComponentFixture<ThemeSwitch>;

  async function open(): Promise<void> {
    fixture = TestBed.createComponent(ThemeSwitch);
    await fixture.whenStable();
  }

  const group = () => fixture.nativeElement.querySelector('fieldset') as HTMLFieldSetElement;
  const choices = () =>
    Array.from(group().querySelectorAll<HTMLInputElement>('input[type="radio"]'));
  const choice = (name: string) => {
    const found = choices().find((input) => input.labels?.[0]?.textContent?.trim() === name);
    if (!found) {
      throw new Error(`No choice "${name}"`);
    }
    return found;
  };
  const chosen = () =>
    choices()
      .find((input) => input.checked)
      ?.labels?.[0]?.textContent?.trim();

  afterEach(() => {
    localStorage.clear();
    html.removeAttribute('data-theme');
  });

  it('offers System, Light and Dark as one group with the name Theme', async () => {
    await open();

    expect(group().querySelector('legend')?.textContent?.trim()).toBe('Theme');
    expect(choices().map((input) => input.labels?.[0]?.textContent?.trim())).toEqual([
      'System',
      'Light',
      'Dark',
    ]);
    expect(new Set(choices().map((input) => input.name)).size).toBe(1);
  });

  it('starts on System', async () => {
    await open();

    expect(chosen()).toBe('System');
  });

  it('starts on the saved choice', async () => {
    localStorage.setItem('theme', 'dark');

    await open();

    expect(chosen()).toBe('Dark');
  });

  it('changes the theme when another choice is taken', async () => {
    await open();

    choice('Dark').click();
    await fixture.whenStable();

    expect(chosen()).toBe('Dark');
    expect(html.dataset['theme']).toBe('dark');
    expect(localStorage.getItem('theme')).toBe('dark');

    choice('System').click();
    await fixture.whenStable();

    expect(chosen()).toBe('System');
    expect(html.hasAttribute('data-theme')).toBe(false);
  });
});
