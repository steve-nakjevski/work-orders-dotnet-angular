import { HttpClient, HttpContext, HttpContextToken } from '@angular/common/http';
import { inject, Service, signal } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { apiErrorOf } from './api-error';
import { CurrentUser } from './user.model';

export type SessionState = 'starting' | 'ready' | 'unreachable';

/**
 * Marks the requests where a 401 has its own meaning: the first look for a user, login and logout.
 * The interceptor leaves those alone. Any other 401 means the login ended while the user worked.
 */
export const HANDLES_OWN_401 = new HttpContextToken<boolean>(() => false);

const handlesOwn401 = () => ({ context: new HttpContext().set(HANDLES_OWN_401, true) });

/** Who is logged in. The server keeps the login in an HttpOnly cookie, so nothing is stored here. */
@Service()
export class Session {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly dialogs = inject(MatDialog);

  private readonly currentUser = signal<CurrentUser | null>(null);
  private readonly currentState = signal<SessionState>('starting');
  private readonly loginEnded = signal(false);
  private tokenReady = Promise.resolve();

  readonly user = this.currentUser.asReadonly();
  readonly state = this.currentState.asReadonly();
  /** True after the server ended the login while the user was working. The login page says so. */
  readonly ended = this.loginEnded.asReadonly();

  /** Runs once before the first page, and again from the Retry button. */
  async start(): Promise<void> {
    this.currentState.set('starting');
    await this.refreshToken();

    try {
      const user = await firstValueFrom(
        this.http.get<CurrentUser>('/api/auth/me', handlesOwn401()),
      );
      this.currentUser.set(user);
      this.currentState.set('ready');
    } catch (error) {
      this.currentUser.set(null);
      this.currentState.set(apiErrorOf(error).status === 401 ? 'ready' : 'unreachable');
    }
  }

  async login(email: string, password: string): Promise<void> {
    await this.tokenReady;
    const user = await firstValueFrom(
      this.http.post<CurrentUser>('/api/auth/login', { email, password }, handlesOwn401()),
    );

    // The token belongs to the user, so the one from before the login is refused from now on.
    await this.refreshToken();
    this.loginEnded.set(false);
    this.currentUser.set(user);
  }

  async logout(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/auth/logout', null, handlesOwn401()));
    } catch (error) {
      // A 401 means the login was gone already, which is what the user wanted.
      if (apiErrorOf(error).status !== 401) {
        throw error;
      }
    }

    this.currentUser.set(null);
    this.loginEnded.set(false);
    void this.refreshToken();
    await this.router.navigateByUrl('/login');
  }

  /**
   * The server answered 401 to a logged-in user. Several requests can get that answer at the same
   * moment. Only the first call does something, because after it there is no user.
   */
  expire(): void {
    if (!this.currentUser()) {
      return;
    }

    this.currentUser.set(null);
    this.loginEnded.set(true);
    // A dialog is not part of a page, so it would stay open on top of the login page.
    this.dialogs.closeAll();
    void this.refreshToken();
    void this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
  }

  /** Never fails. If no token comes, the next change is refused and the interceptor asks again. */
  refreshToken(): Promise<void> {
    this.tokenReady = firstValueFrom(this.http.get('/api/auth/antiforgery')).then(
      () => undefined,
      () => undefined,
    );
    return this.tokenReady;
  }
}
