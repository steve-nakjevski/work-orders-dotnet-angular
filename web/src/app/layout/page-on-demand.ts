import { Component, DOCUMENT, inject, InjectionToken, Type } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';

/** Loads the current address again. A token, because a browser doesn't let a test replace it. */
export const RELOAD = new InjectionToken<() => void>('reload', {
  factory: () => {
    const { location } = inject(DOCUMENT);
    return () => location.reload();
  },
});

@Component({
  selector: 'app-page-not-loaded',
  imports: [MatButtonModule],
  template: `
    <h1>Page not loaded</h1>
    <p role="alert">This page could not be loaded. Reload to try again.</p>
    <button matButton="filled" type="button" (click)="reload()">Reload</button>
  `,
})
export class PageNotLoaded {
  protected readonly reload = inject(RELOAD);
}

/**
 * Shows a message when the file of a page can't be loaded: a new version of the app has replaced
 * it, or the connection is down. Without this the click does nothing. The router still goes to the
 * address, so a reload opens the page the user wanted. Only the user reloads, so it can't loop.
 */
export const pageOnDemand = (load: () => Promise<Type<unknown>>) => (): Promise<Type<unknown>> =>
  load().catch((error: unknown) => {
    console.error(error);
    return PageNotLoaded;
  });
