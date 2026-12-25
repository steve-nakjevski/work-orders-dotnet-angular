import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Empty } from './empty';

@Component({
  imports: [Empty],
  template: `
    <app-empty icon="search_off" text="No work orders match these filters.">
      <button type="button">Clear filters</button>
    </app-empty>
  `,
})
class Host {}

describe('Empty', () => {
  it('shows a picture, one sentence and the button it is given', async () => {
    const fixture = TestBed.createComponent(Host);
    await fixture.whenStable();
    const root = fixture.nativeElement as HTMLElement;

    expect(root.querySelector('[role="status"]')?.textContent).toBe(
      'No work orders match these filters.',
    );
    expect(root.querySelector('app-icon')?.getAttribute('data-icon')).toBe('search_off');
    expect(root.querySelector('app-icon')?.getAttribute('aria-hidden')).toBe('true');
    expect(root.querySelector('button')?.textContent).toBe('Clear filters');
  });
});
