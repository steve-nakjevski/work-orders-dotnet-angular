import { Component, inject } from '@angular/core';
import { Theme, ThemeChoice } from '../core/theme';

const choices: { value: ThemeChoice; name: string }[] = [
  { value: 'system', name: 'System' },
  { value: 'light', name: 'Light' },
  { value: 'dark', name: 'Dark' },
];

/**
 * Three choices in one row. They are radio buttons, so the arrow keys move between them and a
 * screen reader says which one is chosen.
 */
@Component({
  selector: 'app-theme-switch',
  templateUrl: './theme-switch.html',
  styleUrl: './theme-switch.css',
})
export class ThemeSwitch {
  protected readonly theme = inject(Theme);
  protected readonly choices = choices;
}
