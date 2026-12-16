import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { email, form, FormField, maxLength, required } from '@angular/forms/signals';
import { MatButton, MatIconButton } from '@angular/material/button';
import { MatError, MatFormField, MatLabel, MatSuffix } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { MatProgressSpinner } from '@angular/material/progress-spinner';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faEye, faEyeSlash } from '@fortawesome/free-solid-svg-icons';
import { APP_NAME } from '../../app-info';
import { Session } from '../../core/auth/session';
import { ThemeSelector } from '../../core/theme/theme-selector';

@Component({
  selector: 'app-login',
  imports: [
    FaIconComponent,
    FormField,
    MatButton,
    MatError,
    MatFormField,
    MatIconButton,
    MatInput,
    MatLabel,
    MatProgressSpinner,
    MatSuffix,
    RouterLink,
    ThemeSelector,
  ],
  templateUrl: './login.html',
  styleUrl: './login.scss',
})
export class Login {
  private readonly session = inject(Session);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly credentials = signal({ email: '', password: '' });

  protected readonly appName = APP_NAME;
  protected readonly showIcon = faEye;
  protected readonly hideIcon = faEyeSlash;
  protected readonly passwordVisible = signal(false);
  protected readonly submitting = signal(false);
  protected readonly failure = signal('');
  protected readonly loginForm = form(this.credentials, (path) => {
    required(path.email, { message: 'Informe o e-mail.' });
    email(path.email, { message: 'Informe um e-mail válido.' });
    maxLength(path.email, 256, { message: 'O e-mail é longo demais.' });
    required(path.password, { message: 'Informe a senha.' });
    maxLength(path.password, 128, { message: 'A senha é longa demais.' });
  });

  protected togglePassword(): void {
    this.passwordVisible.update((visible) => !visible);
  }

  protected async signIn(event: Event): Promise<void> {
    event.preventDefault();

    if (this.submitting()) {
      return;
    }

    this.loginForm().markAsTouched();

    if (this.loginForm().invalid()) {
      return;
    }

    this.submitting.set(true);
    this.failure.set('');

    try {
      const { email, password } = this.credentials();
      await this.session.login(email, password);
      await this.router.navigateByUrl(this.destination());
    } catch (error) {
      this.failure.set(describe(error));
    } finally {
      this.submitting.set(false);
    }
  }

  private destination(): string {
    const returnUrl = this.route.snapshot.queryParamMap.get('returnUrl');
    return returnUrl?.startsWith('/') && !returnUrl.startsWith('//') ? returnUrl : '/';
  }
}

function describe(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;

  if (status === 401) {
    return 'E-mail ou senha incorretos.';
  }

  if (status === 0 || status >= 500) {
    return 'Não foi possível conectar ao servidor. Tente novamente.';
  }

  return 'Não foi possível entrar. Confira os dados e tente novamente.';
}
