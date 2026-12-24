import { effect, inject, Service, signal } from '@angular/core';
import { Params } from '@angular/router';
import { Session } from './session';

type List = 'workOrders' | 'customers';

/**
 * The filters, sort and page of each list as the user last saw it. The pages behind a list use
 * them for the way back. They are gone after a logout, so the next user starts with plain lists.
 */
@Service()
export class ListAddress {
  private readonly session = inject(Session);
  private readonly last = signal<Partial<Record<List, Params>>>({});

  constructor() {
    effect(() => {
      if (!this.session.user()) {
        this.last.set({});
      }
    });
  }

  of(list: List): Params {
    return this.last()[list] ?? {};
  }

  remember(list: List, params: Params): void {
    this.last.update((all) => ({ ...all, [list]: params }));
  }
}
