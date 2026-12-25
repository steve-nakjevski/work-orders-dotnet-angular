import { Component, computed, input } from '@angular/core';

/** The first letters of the first and the last word of a name: "Nora Falk" gives "NF". */
export function initialsOf(name: string): string {
  const words = name.trim().split(/\s+/).filter(Boolean);
  const letters = words.length > 1 ? [words[0], words[words.length - 1]] : words;
  return letters.map((word) => Array.from(word)[0].toUpperCase()).join('');
}

/**
 * A technician's name with a small circle of initials in front of it. The circle helps the eye
 * find the same person in a list. A screen reader gets the name only.
 */
@Component({
  selector: 'app-technician-name',
  template: `<span class="initials" aria-hidden="true">{{ initials() }}</span
    ><span>{{ name() }}</span>`,
  styleUrl: './technician-name.css',
})
export class TechnicianName {
  readonly name = input.required<string>();

  protected readonly initials = computed(() => initialsOf(this.name()));
}
