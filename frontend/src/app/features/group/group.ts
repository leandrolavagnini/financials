import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { email, form, FormField, maxLength, readonly, required } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';

export interface HouseholdMember {
  email: string;
  isCurrentUser: boolean;
}

const MEMBERS_URL = '/api/group/members';

@Component({
  selector: 'app-group',
  imports: [FormField, MatButton, MatError, MatFormField, MatInput, MatLabel],
  templateUrl: './group.html',
  styleUrl: './group.scss',
})
export class Group {
  private readonly http = inject(HttpClient);
  private readonly invitation = signal({ email: '' });

  protected readonly members = httpResource<HouseholdMember[]>(() => MEMBERS_URL);
  protected readonly pendingEmail = signal('');
  protected readonly submitting = signal(false);
  protected readonly success = signal('');
  protected readonly failure = signal('');
  protected readonly memberForm = form(this.invitation, (path) => {
    required(path.email, { message: 'Informe o e-mail.' });
    email(path.email, { message: 'Informe um e-mail válido.' });
    readonly(path.email, () => this.pendingEmail() !== '');
    maxLength(path.email, 256, { message: 'O e-mail é longo demais.' });
  });

  protected review(event: Event): void {
    event.preventDefault();
    this.success.set('');
    this.failure.set('');
    this.memberForm().markAsTouched();

    if (this.memberForm().invalid()) {
      return;
    }

    this.pendingEmail.set(this.invitation().email);
  }

  protected cancel(): void {
    this.pendingEmail.set('');
  }

  protected async confirm(): Promise<void> {
    if (this.submitting()) {
      return;
    }

    const address = this.pendingEmail();
    this.submitting.set(true);

    try {
      await firstValueFrom(this.http.post(MEMBERS_URL, { email: address }));
      this.success.set(`${address} agora faz parte do grupo.`);
      this.memberForm().reset({ email: '' });
      this.members.reload();
    } catch (error) {
      this.failure.set(describe(error));
    } finally {
      this.pendingEmail.set('');
      this.submitting.set(false);
    }
  }
}

function describe(error: unknown): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;

  if (status === 404) {
    return 'Não há conta com esse e-mail.';
  }

  if (status === 409) {
    return 'Essa pessoa já está no seu grupo.';
  }

  if (status === 400) {
    return 'Informe um e-mail válido.';
  }

  return 'Não foi possível adicionar. Tente novamente.';
}
