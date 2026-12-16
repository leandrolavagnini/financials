import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { email, form, FormField, maxLength, required, validate } from '@angular/forms/signals';
import { MatButton, MatIconButton } from '@angular/material/button';
import { MatError, MatFormField, MatHint, MatLabel, MatSuffix } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatProgressSpinner } from '@angular/material/progress-spinner';
import { Router, RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faEye, faEyeSlash } from '@fortawesome/free-solid-svg-icons';
import { APP_NAME } from '../../app-info';
import { Session } from '../../core/auth/session';
import { ThemeSelector } from '../../core/theme/theme-selector';

const PASSWORD_RULES = [/.{6,}/, /[a-z]/, /[A-Z]/, /[0-9]/, /[^a-zA-Z0-9]/];
const PASSWORD_HINT = '6 ou mais, com maiúscula, minúscula, número e símbolo.';

@Component({
  selector: 'app-register',
  imports: [
    FaIconComponent,
    FormField,
    MatButton,
    MatError,
    MatFormField,
    MatHint,
    MatIconButton,
    MatInput,
    MatLabel,
    MatProgressSpinner,
    MatSuffix,
    RouterLink,
    ThemeSelector,
  ],
  templateUrl: './register.html',
  styleUrl: '../login/login.scss',
})
export class Register {
  private readonly session = inject(Session);
  private readonly router = inject(Router);
  private readonly account = signal({ email: '', password: '', confirmation: '' });

  protected readonly appName = APP_NAME;
  protected readonly passwordHint = PASSWORD_HINT;
  protected readonly showIcon = faEye;
  protected readonly hideIcon = faEyeSlash;
  protected readonly passwordVisible = signal(false);
  protected readonly submitting = signal(false);
  protected readonly failure = signal('');
  protected readonly registerForm = form(this.account, (path) => {
    required(path.email, { message: 'Informe o e-mail.' });
    email(path.email, { message: 'Informe um e-mail válido.' });
    maxLength(path.email, 256, { message: 'O e-mail é longo demais.' });
    required(path.password, { message: 'Informe a senha.' });
    maxLength(path.password, 128, { message: 'A senha é longa demais.' });
    validate(path.password, ({ value }) =>
      value() && !PASSWORD_RULES.every((rule) => rule.test(value()))
        ? { kind: 'weak', message: `Use ${PASSWORD_HINT}` }
        : undefined,
    );
    required(path.confirmation, { message: 'Repita a senha.' });
    validate(path.confirmation, ({ value, valueOf }) =>
      value() && value() !== valueOf(path.password)
        ? { kind: 'mismatch', message: 'As senhas não conferem.' }
        : undefined,
    );
  });

  protected togglePassword(): void {
    this.passwordVisible.update((visible) => !visible);
  }

  protected async register(event: Event): Promise<void> {
    event.preventDefault();

    if (this.submitting()) {
      return;
    }

    this.registerForm().markAsTouched();

    if (this.registerForm().invalid()) {
      return;
    }

    this.submitting.set(true);
    this.failure.set('');

    try {
      const { email, password } = this.account();
      await this.session.register(email, password);
      await this.enter(email, password);
    } catch (error) {
      this.failure.set(describe(error));
    } finally {
      this.submitting.set(false);
    }
  }

  private async enter(email: string, password: string): Promise<void> {
    try {
      await this.session.login(email, password);
      await this.router.navigateByUrl('/');
    } catch {
      await this.router.navigateByUrl('/login');
    }
  }
}

function describe(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;

  if (status === 409) {
    return 'Já existe uma conta com esse e-mail.';
  }

  if (status === 0 || status >= 500) {
    return 'Não foi possível conectar ao servidor. Tente novamente.';
  }

  return 'Não foi possível criar a conta. Confira os dados e tente novamente.';
}
