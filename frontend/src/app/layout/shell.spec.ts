import { BreakpointObserver } from '@angular/cdk/layout';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Session } from '../core/auth/session';
import { Shell } from './shell';

describe('Shell', () => {
  let fixture: ComponentFixture<Shell>;
  let element: HTMLElement;
  const logout = vi.fn<() => Promise<void>>();

  beforeEach(() => {
    localStorage.clear();
    logout.mockReset().mockResolvedValue();
  });

  async function render(narrow = false): Promise<void> {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        { provide: Session, useValue: { logout } },
        {
          provide: BreakpointObserver,
          useValue: { isMatched: () => narrow, observe: () => of({ matches: narrow }) },
        },
      ],
    });
    fixture = TestBed.createComponent(Shell);
    element = fixture.nativeElement;
    await fixture.whenStable();
  }

  const find = <T extends HTMLElement>(selector: string) => element.querySelector<T>(selector)!;

  async function click(selector: string): Promise<void> {
    find(selector).click();
    await fixture.whenStable();
  }

  it('shows the application name, menu, theme choice and sign out', async () => {
    await render();

    expect(find('.app-name').textContent).toContain('Financials');
    expect(find('nav').textContent).toContain('Início');
    expect(find('app-theme-selector')).not.toBeNull();
    expect(find('.sign-out').getAttribute('aria-label')).toBe('Sair');
  });

  it('collapses the menu to icons that keep their names', async () => {
    await render();

    await click('.menu-toggle');

    expect(find('.menu').classList).toContain('menu-collapsed');
    expect(find('.menu-item .visually-hidden').textContent).toContain('Início');
    expect(find('.menu-item').getAttribute('aria-label')).toBe('Início');
    expect(find('.menu-toggle').getAttribute('aria-expanded')).toBe('false');
  });

  it('remembers that the menu was collapsed', async () => {
    await render();
    await click('.menu-toggle');

    await render();

    expect(find('.menu').classList).toContain('menu-collapsed');
  });

  it('uses a drawer on narrow screens and closes it after choosing an item', async () => {
    localStorage.setItem('menu-collapsed', 'true');
    await render(true);
    const toggle = () => find('.menu-toggle').getAttribute('aria-expanded');
    expect(toggle()).toBe('false');
    expect(find('.menu').classList).not.toContain('menu-collapsed');

    await click('.menu-toggle');
    expect(toggle()).toBe('true');
    await click('.menu-item');

    expect(toggle()).toBe('false');
  });

  it('signs out', async () => {
    await render();

    await click('.sign-out');

    expect(logout).toHaveBeenCalled();
  });

  it('tells the person when signing out fails', async () => {
    logout.mockRejectedValue(new Error('offline'));
    await render();

    await click('.sign-out');
    await fixture.whenStable();

    expect(find('[role="alert"]').textContent).toContain('Não foi possível sair');
  });
});
