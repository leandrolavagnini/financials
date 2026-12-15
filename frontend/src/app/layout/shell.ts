import { BreakpointObserver } from '@angular/cdk/layout';
import { afterRenderEffect, Component, computed, inject, signal, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { MatIconButton } from '@angular/material/button';
import { MatListItem, MatNavList } from '@angular/material/list';
import { MatSidenav, MatSidenavContainer, MatSidenavContent } from '@angular/material/sidenav';
import { MatToolbar } from '@angular/material/toolbar';
import { MatTooltip } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faBars, faRightFromBracket } from '@fortawesome/free-solid-svg-icons';
import { map } from 'rxjs';
import { APP_NAME } from '../app-info';
import { Session } from '../core/auth/session';
import { ThemeSelector } from '../core/theme/theme-selector';
import { NAVIGATION_ITEMS } from './navigation';

export const NARROW_SCREEN = '(max-width: 767.98px)';
const COLLAPSED_KEY = 'menu-collapsed';

@Component({
  selector: 'app-shell',
  imports: [
    FaIconComponent,
    MatIconButton,
    MatListItem,
    MatNavList,
    MatSidenav,
    MatSidenavContainer,
    MatSidenavContent,
    MatToolbar,
    MatTooltip,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    ThemeSelector,
  ],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  private readonly session = inject(Session);
  private readonly breakpoints = inject(BreakpointObserver);
  private readonly container = viewChild.required(MatSidenavContainer);
  private readonly collapsedPreference = signal(localStorage.getItem(COLLAPSED_KEY) === 'true');

  protected readonly appName = APP_NAME;
  protected readonly items = NAVIGATION_ITEMS;
  protected readonly menuIcon = faBars;
  protected readonly signOutIcon = faRightFromBracket;
  protected readonly narrow = toSignal(
    this.breakpoints.observe(NARROW_SCREEN).pipe(map((state) => state.matches)),
    { initialValue: this.breakpoints.isMatched(NARROW_SCREEN) },
  );
  protected readonly drawerOpen = signal(false);
  protected readonly collapsed = computed(() => !this.narrow() && this.collapsedPreference());
  protected readonly menuExpanded = computed(() =>
    this.narrow() ? this.drawerOpen() : !this.collapsed(),
  );
  protected readonly signOutFailed = signal(false);

  constructor() {
    afterRenderEffect(() => {
      this.collapsed();
      this.narrow();
      this.container().updateContentMargins();
    });
  }

  protected toggleMenu(): void {
    if (this.narrow()) {
      this.drawerOpen.update((open) => !open);
      return;
    }

    this.collapsedPreference.update((collapsed) => !collapsed);
    localStorage.setItem(COLLAPSED_KEY, String(this.collapsedPreference()));
  }

  protected closeDrawer(): void {
    this.drawerOpen.set(false);
  }

  protected async signOut(): Promise<void> {
    this.signOutFailed.set(false);
    try {
      await this.session.logout();
    } catch {
      this.signOutFailed.set(true);
    }
  }
}
