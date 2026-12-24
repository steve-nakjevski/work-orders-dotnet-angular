import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideApi } from './api';
import { Session } from './session';
import { answerToken, BlankPage, LOGOUT_URL, settle, startLoggedIn } from '../testing/http';
import { ListAddress } from './list-address';

describe('ListAddress', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'login', component: BlankPage }]),
      ],
    });
  });

  it('is the plain list until that list was open', async () => {
    await startLoggedIn();

    expect(TestBed.inject(ListAddress).of('workOrders')).toEqual({});
  });

  it('forgets the filters when the user logs out', async () => {
    await startLoggedIn();
    const address = TestBed.inject(ListAddress);
    address.remember('workOrders', { search: 'pump' });
    address.remember('customers', { page: '2' });
    TestBed.tick();
    expect(address.of('workOrders')).toEqual({ search: 'pump' });

    const loggedOut = TestBed.inject(Session).logout();
    TestBed.inject(HttpTestingController)
      .expectOne(LOGOUT_URL)
      .flush(null, { status: 204, statusText: 'No Content' });
    await settle();
    answerToken();
    await loggedOut;
    TestBed.tick();

    expect(address.of('workOrders')).toEqual({});
    expect(address.of('customers')).toEqual({});
  });
});
