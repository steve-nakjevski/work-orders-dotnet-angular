import { HttpClient, HttpContext } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NavigationStart, provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { answerToken, BlankPage, fail, settle, startLoggedIn, TOKEN_URL } from '../testing/http';
import { provideApi } from './api';
import { HANDLES_OWN_401, Session } from './session';

const ORDERS_URL = '/api/work-orders';
const NOTES_URL = '/api/work-orders/1/notes';
const tokenRefused = { code: 'antiforgery.invalid' };

describe('API interceptors', () => {
  let client: HttpClient;
  let http: HttpTestingController;
  let router: Router;
  let session: Session;

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [
        provideApi(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'login', component: BlankPage },
          { path: 'work-orders', component: BlankPage },
        ]),
      ],
    });
    client = TestBed.inject(HttpClient);
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    session = TestBed.inject(Session);
    await router.navigateByUrl('/work-orders');
    await startLoggedIn();
  });

  afterEach(() => {
    http.verify();
    document.cookie = 'XSRF-TOKEN=; max-age=0';
  });

  describe('a 401 while the user works', () => {
    it('ends the session, opens the login page and still fails for the caller', async () => {
      const answer = firstValueFrom(client.get(ORDERS_URL));
      fail(http.expectOne(ORDERS_URL), 401, { code: 'auth.not_logged_in' });

      await expect(answer).rejects.toMatchObject({ status: 401 });
      await settle();
      expect(session.user()).toBeNull();
      expect(session.ended()).toBe(true);
      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders');
      answerToken();
    });

    it('asks for one token and goes to the login page once for several requests', async () => {
      let navigations = 0;
      router.events.subscribe((event) => {
        if (event instanceof NavigationStart) {
          navigations++;
        }
      });

      const answers = [1, 2, 3].map((id) => firstValueFrom(client.get(`${ORDERS_URL}/${id}`)));
      for (const id of [1, 2, 3]) {
        fail(http.expectOne(`${ORDERS_URL}/${id}`), 401);
      }
      await Promise.allSettled(answers);
      await settle();

      expect(http.match(TOKEN_URL)).toHaveLength(1);
      expect(navigations).toBe(1);
    });

    it('leaves a request alone that handles its own 401', async () => {
      const context = new HttpContext().set(HANDLES_OWN_401, true);
      const answer = firstValueFrom(client.get(ORDERS_URL, { context }));
      fail(http.expectOne(ORDERS_URL), 401);

      await expect(answer).rejects.toMatchObject({ status: 401 });
      await settle();
      expect(session.user()).not.toBeNull();
      expect(router.url).toBe('/work-orders');
    });

    it.each([403, 404, 409, 500])('does not end the session on status %i', async (status) => {
      const answer = firstValueFrom(client.get(ORDERS_URL));
      fail(http.expectOne(ORDERS_URL), status);

      await expect(answer).rejects.toMatchObject({ status });
      expect(session.user()).not.toBeNull();
    });
  });

  describe('a refused antiforgery token', () => {
    it('gets a new token and sends the request once more with it', async () => {
      document.cookie = 'XSRF-TOKEN=old';
      const answer = firstValueFrom(client.post(NOTES_URL, { text: 'Called the customer' }));

      const first = http.expectOne(NOTES_URL);
      expect(first.request.headers.get('X-XSRF-TOKEN')).toBe('old');
      fail(first, 400, tokenRefused);
      await settle();

      http.expectNone(NOTES_URL);
      document.cookie = 'XSRF-TOKEN=new';
      answerToken();
      await settle();

      const second = http.expectOne(NOTES_URL);
      expect(second.request.headers.get('X-XSRF-TOKEN')).toBe('new');
      expect(second.request.body).toEqual({ text: 'Called the customer' });
      second.flush({ id: 1 });

      await expect(answer).resolves.toEqual({ id: 1 });
    });

    it('gives up after the second refusal', async () => {
      const answer = firstValueFrom(client.post(NOTES_URL, {}));

      fail(http.expectOne(NOTES_URL), 400, tokenRefused);
      await settle();
      answerToken();
      await settle();
      fail(http.expectOne(NOTES_URL), 400, tokenRefused);

      await expect(answer).rejects.toMatchObject({ status: 400 });
      await settle();
      http.expectNone(NOTES_URL);
      http.expectNone(TOKEN_URL);
    });

    it('ends the session when the second try answers 401', async () => {
      const answer = firstValueFrom(client.post(NOTES_URL, {}));

      fail(http.expectOne(NOTES_URL), 400, tokenRefused);
      await settle();
      answerToken();
      await settle();
      fail(http.expectOne(NOTES_URL), 401);

      await expect(answer).rejects.toMatchObject({ status: 401 });
      await settle();
      expect(router.url).toBe('/login?returnUrl=%2Fwork-orders');
      answerToken();
    });

    it('does not send a request again that failed for another reason', async () => {
      const answer = firstValueFrom(client.post(NOTES_URL, {}));
      fail(http.expectOne(NOTES_URL), 400, { code: 'request.invalid' });

      await expect(answer).rejects.toMatchObject({ status: 400 });
      await settle();
      http.expectNone(TOKEN_URL);
    });
  });
});
