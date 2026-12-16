import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { Session } from '../../core/auth/session';
import { Register } from './register';

describe('Register', () => {
  let fixture: ComponentFixture<Register>;
  let element: HTMLElement;
  const register = vi.fn<(email: string, password: string) => Promise<void>>();
  const login = vi.fn<(email: string, password: string) => Promise<void>>();
  const navigateByUrl = vi.fn().mockResolvedValue(true);

  beforeEach(async () => {
    localStorage.clear();
    register.mockReset().mockResolvedValue();
    login.mockReset().mockResolvedValue();
    navigateByUrl.mockClear();
    TestBed.configureTestingModule({
      providers: [{ provide: Session, useValue: { register, login } }, provideRouter([])],
    });
    vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockImplementation(navigateByUrl);
    fixture = TestBed.createComponent(Register);
    element = fixture.nativeElement;
    await fixture.whenStable();
  });

  async function submit(...values: string[]): Promise<void> {
    element.querySelectorAll('input').forEach((input, index) => {
      input.value = values[index] ?? '';
      input.dispatchEvent(new Event('input'));
    });
    await fixture.whenStable();
    element.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await new Promise((resolve) => setTimeout(resolve));
    await fixture.whenStable();
  }

  const errors = () =>
    Array.from(element.querySelectorAll('mat-error'), (error) => error.textContent!.trim());

  it('explains empty fields without calling the API', async () => {
    await submit();

    expect(errors()).toEqual(['Informe o e-mail.', 'Informe a senha.', 'Repita a senha.']);
    expect(register).not.toHaveBeenCalled();
  });

  it.each(['Ab1!x', 'abc123!', 'ABC123!', 'Abcdef!', 'Abc1234'])(
    'refuses the weak password %s',
    async (password) => {
      await submit('user@example.test', password, password);

      expect(errors()).toEqual(['Use 6 ou mais, com maiúscula, minúscula, número e símbolo.']);
      expect(register).not.toHaveBeenCalled();
    },
  );

  it('refuses passwords that differ', async () => {
    await submit('user@example.test', 'Secret1!', 'Secret2!');

    expect(errors()).toEqual(['As senhas não conferem.']);
    expect(register).not.toHaveBeenCalled();
  });

  it('creates the account, signs in and opens the home page', async () => {
    await submit('user@example.test', 'Secret1!', 'Secret1!');

    expect(register).toHaveBeenCalledWith('user@example.test', 'Secret1!');
    expect(login).toHaveBeenCalledWith('user@example.test', 'Secret1!');
    expect(navigateByUrl).toHaveBeenCalledWith('/');
  });

  it('opens the login page when signing in fails after the account is created', async () => {
    login.mockRejectedValue(new HttpErrorResponse({ status: 500 }));

    await submit('user@example.test', 'Secret1!', 'Secret1!');

    expect(navigateByUrl).toHaveBeenCalledWith('/login');
  });

  it('reports an e-mail already in use', async () => {
    register.mockRejectedValue(new HttpErrorResponse({ status: 409 }));

    await submit('user@example.test', 'Secret1!', 'Secret1!');

    expect(element.querySelector('.failure')!.textContent!.trim()).toBe(
      'Já existe uma conta com esse e-mail.',
    );
    expect(login).not.toHaveBeenCalled();
  });
});
