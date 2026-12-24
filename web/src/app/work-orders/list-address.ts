import { effect, inject, Service, signal } from '@angular/core';
import { Params } from '@angular/router';
import { Session } from '../core/session';

/**
 * The filters, sort and page of the list as the user last saw it. The details page uses them for
 * the way back. They are gone after a logout, so the next user starts with the plain list.
 */
@Service()
export class ListAddress {
  private readonly session = inject(Session);
  private readonly last = signal<Params>({});

  readonly params = this.last.asReadonly();

  constructor() {
    effect(() => {
      if (!this.session.user()) {
        this.last.set({});
      }
    });
  }

  remember(params: Params): void {
    this.last.set(params);
  }
}
