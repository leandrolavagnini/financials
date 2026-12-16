import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { Session } from '../../core/auth/session';
import { Login } from './login';

describe('Login', () => {
  let fixture: ComponentFixture<Login>;
  let element: HTMLElement;
  const login = vi.fn<(email: string, password: string) => Promise<void>>();
  const navigateByUrl = vi.fn().mockResolvedValue(true);
  let returnUrl: string | null;

  beforeEach(async () => {
    localStorage.clear();
    login.mockReset().mockResolvedValue();
    navigateByUrl.mockClear();
    returnUrl = null;
    TestBed.configureTestingModule({
      providers: [
        { provide: Session, useValue: { login } },
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            get snapshot() {
              return { queryParamMap: convertToParamMap(returnUrl ? { returnUrl } : {}) };
            },
          },
        },
      ],
    });
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockImplementation(navigateByUrl);
    fixture = TestBed.createComponent(Login);
    element = fixture.nativeElement;
    await fixture.whenStable();
  });

  async function fill(email: string, password: string): Promise<void> {
    const [emailInput, passwordInput] = Array.from(element.querySelectorAll('input'));
    for (const [input, value] of [
      [emailInput, email],
      [passwordInput, password],
    ] as const) {
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    await fixture.whenStable();
  }

  async function submit(): Promise<void> {
    element.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  }

  const failure = () => element.querySelector('.failure')!.textContent!.trim();
  const errors = () =>
    Array.from(element.querySelectorAll('mat-error'), (error) => error.textContent!.trim());

  it('explains empty fields without calling the API', async () => {
    await submit();

    expect(errors()).toEqual(['Informe o e-mail.', 'Informe a senha.']);
    expect(login).not.toHaveBeenCalled();
  });

  it('explains an invalid e-mail without calling the API', async () => {
    await fill('not-an-email', 'secret');
    await submit();

    expect(errors()).toEqual(['Informe um e-mail válido.']);
    expect(login).not.toHaveBeenCalled();
  });

  it('does not call the API again while sending', async () => {
    login.mockReturnValue(new Promise(() => undefined));
    await fill('user@example.test', 'secret');

    await submit();
    await submit();

    expect(login).toHaveBeenCalledTimes(1);
    const button = element.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    expect(button.disabled).toBe(true);
    expect(button.textContent).toContain('Entrando');
  });

  it('opens the home page after signing in', async () => {
    await fill('user@example.test', 'secret');
    await submit();

    expect(login).toHaveBeenCalledWith('user@example.test', 'secret');
    expect(navigateByUrl).toHaveBeenCalledWith('/');
  });

  it.each([
    ['/reports', '/reports'],
    ['//evil.example', '/'],
    ['https://evil.example', '/'],
  ])('goes from the return address %s to %s', async (requested, expected) => {
    returnUrl = requested;
    await fill('user@example.test', 'secret');
    await submit();

    expect(navigateByUrl).toHaveBeenCalledWith(expected);
  });

  it.each([
    [401, 'E-mail ou senha incorretos.'],
    [0, 'Não foi possível conectar ao servidor. Tente novamente.'],
    [502, 'Não foi possível conectar ao servidor. Tente novamente.'],
  ])('reports the failure with status %i and allows a new try', async (status, message) => {
    login.mockRejectedValueOnce(new HttpErrorResponse({ status }));
    await fill('user@example.test', 'secret');

    await submit();

    expect(failure()).toBe(message);
    await submit();
    expect(login).toHaveBeenCalledTimes(2);
  });

  it('links to the sign up page', () => {
    expect(element.querySelector('a[href="/register"]')).not.toBeNull();
  });

  it('offers the theme choice', () => {
    expect(element.querySelector('app-theme-selector button')).not.toBeNull();
  });
});
