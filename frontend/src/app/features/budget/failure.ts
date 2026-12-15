import { HttpErrorResponse } from '@angular/common/http';

export function describeFailure(error: unknown, messages: Record<number, string> = {}): string {
  const status = error instanceof HttpErrorResponse ? error.status : 0;

  if (messages[status]) {
    return messages[status];
  }

  if (status === 400) {
    return 'Confira os dados informados.';
  }

  return 'Não foi possível salvar. Tente novamente.';
}
