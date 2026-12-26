import { Component, computed, input } from '@angular/core';

/**
 * A thin bar under a number of the report: how much of the highest value of its column this
 * one is. It only helps the eye to compare. The number next to it stays the text, so a screen
 * reader skips the bar.
 */
@Component({
  selector: 'app-share-bar',
  template: `
    @if (share() > 0) {
      <span [style.width.%]="share()"></span>
    }
  `,
  styleUrl: './share-bar.css',
  host: { 'aria-hidden': 'true' },
})
export class ShareBar {
  readonly value = input.required<number>();
  readonly highest = input.required<number>();

  protected readonly share = computed(() =>
    this.highest() > 0 ? (this.value() / this.highest()) * 100 : 0,
  );
}
