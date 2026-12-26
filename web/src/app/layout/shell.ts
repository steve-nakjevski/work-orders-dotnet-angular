import {
  afterNextRender,
  Component,
  computed,
  ElementRef,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { Icon } from '../core/icon';
import { Session } from '../core/session';
import { Role } from '../core/user.model';
import { Logo } from './logo';
import { ThemeSwitch } from './theme-switch';

const roleNames: Record<Role, string> = { manager: 'Manager', technician: 'Technician' };
const pathOf = (url: string) => url.split(/[?#]/)[0];

/**
 * The frame around every page behind the login: a sidebar with the logo, the menu, the user, the
 * theme and Log out. On a phone the sidebar is a bar, and its Menu button opens the rest.
 */
@Component({
  selector: 'app-shell',
  imports: [Icon, Logo, RouterLink, RouterLinkActive, RouterOutlet, ThemeSwitch],
  templateUrl: './shell.html',
  styleUrl: './shell.css',
  host: {
    '(keydown.escape)': 'closeMenu()',
    '(document:pointerdown)': 'closeOnTapOutside($event)',
  },
})
export class Shell {
  private readonly router = inject(Router);
  private readonly injector = inject(Injector);
  private readonly header = viewChild.required<ElementRef<HTMLElement>>('header');
  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');
  private readonly menuButton = viewChild.required<ElementRef<HTMLElement>>('menuButton');
  protected readonly session = inject(Session);

  protected readonly roleNames = roleNames;
  protected readonly isManager = computed(() => this.session.user()?.role === 'manager');
  /** Only a phone looks at this. A wide window always shows the menu. */
  protected readonly menuOpen = signal(false);
  protected readonly loggingOut = signal(false);
  protected readonly logoutFailed = signal(false);

  constructor() {
    // A screen reader says nothing when Angular swaps the page, so the focus goes to the new
    // heading, or to the first field when the page is a form. A change of filters keeps the path, and the focus stays in the filter.
    // The page the app opens on is left alone, because the browser announces that one itself.
    // After a login the router has been somewhere before, so the first page counts as new.
    let path = this.router.navigated ? null : pathOf(this.router.url);
    this.router.events
      .pipe(
        filter((event) => event instanceof NavigationEnd),
        takeUntilDestroyed(),
      )
      .subscribe((event) => {
        this.menuOpen.set(false);
        const next = pathOf(event.urlAfterRedirects);
        if (next !== path) {
          path = next;
          afterNextRender(() => this.focusPage(), { injector: this.injector });
        }
      });
  }

  protected skipToContent(): void {
    this.main().nativeElement.focus();
  }

  /**
   * The focus was inside the menu, and that part is hidden now. A link calls this too, because
   * the router does nothing when the link leads to the page that is open.
   */
  protected closeMenu(): void {
    if (this.menuOpen()) {
      this.menuOpen.set(false);
      this.menuButton().nativeElement.focus();
    }
  }

  /**
   * Tab goes on from Log out to the page, and the open menu would cover what has the focus.
   * The focus stays where the user put it.
   */
  protected closeWhenFocusLeaves(event: FocusEvent): void {
    const header = event.currentTarget as Node;
    if (event.relatedTarget instanceof Node && !header.contains(event.relatedTarget)) {
      this.menuOpen.set(false);
    }
  }

  /**
   * A tap on a phone often moves the focus nowhere, so the menu can't wait for the focus to
   * leave. The focus is not moved to the Menu button: the user is busy with the page.
   */
  protected closeOnTapOutside(event: Event): void {
    const header = this.header().nativeElement;
    if (this.menuOpen() && event.target instanceof Node && !header.contains(event.target)) {
      this.menuOpen.set(false);
    }
  }

  protected async logout(): Promise<void> {
    this.loggingOut.set(true);
    this.logoutFailed.set(false);

    try {
      await this.session.logout();
    } catch {
      this.logoutFailed.set(true);
    } finally {
      this.loggingOut.set(false);
    }
  }

  private focusPage(): void {
    const main = this.main().nativeElement;
    const heading = main.querySelector('h1');
    heading?.setAttribute('tabindex', '-1');
    (main.querySelector<HTMLElement>('[data-first-field]') ?? heading ?? main).focus();
  }
}
