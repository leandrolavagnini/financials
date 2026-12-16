import { HttpClient, HttpErrorResponse, httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MatButton } from '@angular/material/button';
import { firstValueFrom } from 'rxjs';
import { formatMoney, formatMonth } from '../budget/format';
import { Category } from '../budget/models';
import { AiSettingsView } from '../ai/ai-settings';

export type PreviewStatus = 'New' | 'NotExpense' | 'Duplicate';

interface PreviewResponse {
  format: 'Pdf' | 'Csv' | 'Ofx';
  entries: {
    date: string;
    description: string;
    value: number;
    categoryId: string | null;
    status: PreviewStatus;
    reason: string | null;
  }[];
  omitted: number;
}

export interface Row {
  selected: boolean;
  date: string;
  description: string;
  value: number | null;
  categoryId: string;
  status: PreviewStatus;
  reason: string | null;
}

const MAX_BYTES = 10 * 1024 * 1024;
const EXTENSIONS = ['.pdf', '.csv', '.ofx'];
const ANALYZE_URL = '/api/statement-imports/analyze';
const CONFIRM_URL = '/api/statement-imports';
const FAILURES: Record<string, string> = {
  'unsupported-file': 'Formato não aceito. Envie um arquivo PDF, CSV ou OFX.',
  'file-too-large': 'O arquivo é grande demais. O limite é de 10 MB e 1.000 lançamentos.',
  'unreadable-file':
    'Não foi possível ler o arquivo. Ele pode estar corrompido, protegido por senha ou sem lançamentos.',
  'ai-not-configured': 'A IA não está configurada. Informe a chave do provedor antes de importar.',
  'provider-error': 'O provedor de IA não conseguiu processar o arquivo. Tente de novo.',
};

@Component({
  selector: 'app-statement-import',
  imports: [MatButton, RouterLink],
  templateUrl: './statement-import.html',
  styleUrl: './statement-import.scss',
})
export class StatementImport {
  private readonly http = inject(HttpClient);

  protected readonly money = formatMoney;
  protected readonly accept = EXTENSIONS.join(',');
  protected readonly ai = httpResource<AiSettingsView>(() => '/api/ai-settings');
  protected readonly categories = httpResource<Category[]>(() => '/api/categories');
  protected readonly file = signal<File | null>(null);
  protected readonly fileError = signal('');
  protected readonly analyzing = signal(false);
  protected readonly confirming = signal(false);
  protected readonly failure = signal('');
  protected readonly needsAi = signal(false);
  protected readonly rows = signal<Row[]>([]);
  protected readonly omitted = signal(0);
  protected readonly attempted = signal(false);
  protected readonly created = signal<number | null>(null);
  protected readonly options = computed(() =>
    this.categories.hasValue() ? this.categories.value().filter((item) => item.isActive) : [],
  );
  protected readonly aiMissing = computed(
    () => this.needsAi() || (this.ai.hasValue() && !this.ai.value().configured),
  );
  protected readonly providerName = computed(() => {
    const provider = this.ai.hasValue() ? this.ai.value().provider : null;
    const names: Record<string, string> = {
      Anthropic: 'Anthropic',
      OpenAi: 'OpenAI',
      Gemini: 'Google Gemini',
    };
    return names[provider ?? ''] ?? 'o provedor de IA';
  });
  protected readonly selectedCount = computed(() => this.rows().filter((row) => row.selected).length);
  protected readonly months = computed(() =>
    [...new Set(this.rows().map((row) => row.date.slice(0, 7)).filter((month) => month.length === 7))]
      .sort()
      .map((month) => formatMonth(`${month}-01`)),
  );

  protected pick(event: Event): void {
    const chosen = (event.target as HTMLInputElement).files?.item(0) ?? null;
    this.failure.set('');
    this.needsAi.set(false);
    this.fileError.set(chosen ? validate(chosen) : '');
    this.file.set(chosen && !this.fileError() ? chosen : null);
  }

  protected async analyze(event: Event): Promise<void> {
    event.preventDefault();
    const chosen = this.file();

    if (!chosen || this.analyzing()) {
      this.fileError.set(this.fileError() || 'Escolha um arquivo PDF, CSV ou OFX.');
      return;
    }

    this.failure.set('');
    this.analyzing.set(true);

    try {
      const body = new FormData();
      body.append('file', chosen, chosen.name);
      const preview = await firstValueFrom(this.http.post<PreviewResponse>(ANALYZE_URL, body));
      this.rows.set(
        preview.entries.map((entry) => ({
          selected: entry.status === 'New',
          date: entry.date,
          description: entry.description,
          value: entry.value,
          categoryId: entry.categoryId ?? '',
          status: entry.status,
          reason: entry.reason,
        })),
      );
      this.omitted.set(preview.omitted);
      this.attempted.set(false);
    } catch (error) {
      const code = errorCode(error);
      this.needsAi.set(code === 'ai-not-configured');
      this.failure.set(describe(error, code));
    } finally {
      this.analyzing.set(false);
    }
  }

  protected update(index: number, patch: Partial<Row>): void {
    this.rows.update((rows) => rows.map((row, position) => (position === index ? { ...row, ...patch } : row)));
  }

  protected typed(index: number, field: 'description' | 'date', event: Event): void {
    this.update(index, { [field]: (event.target as HTMLInputElement).value });
  }

  protected typedValue(index: number, event: Event): void {
    const text = (event.target as HTMLInputElement).value;
    this.update(index, { value: text === '' ? null : Number(text) });
  }

  protected toggle(index: number, event: Event): void {
    this.update(index, { selected: (event.target as HTMLInputElement).checked });
  }

  protected chooseCategory(index: number, event: Event): void {
    this.update(index, { categoryId: (event.target as HTMLSelectElement).value });
  }

  protected markAll(selected: boolean): void {
    this.rows.update((rows) => rows.map((row) => ({ ...row, selected })));
  }

  protected rowError(row: Row): string {
    if (!row.selected) {
      return '';
    }

    if (row.description.trim() === '') {
      return 'Informe a descrição.';
    }

    if (row.description.length > 200) {
      return 'A descrição é longa demais.';
    }

    if (row.value === null || !(row.value > 0)) {
      return 'O valor deve ser maior que zero.';
    }

    if (!/^\d{4}-\d{2}-\d{2}$/.test(row.date)) {
      return 'Informe a data.';
    }

    return row.categoryId === '' ? 'Escolha a categoria.' : '';
  }

  protected discard(): void {
    if (this.confirming()) {
      return;
    }

    this.rows.set([]);
    this.omitted.set(0);
    this.attempted.set(false);
    this.failure.set('');
  }

  protected async confirm(): Promise<void> {
    this.attempted.set(true);
    const chosen = this.rows().filter((row) => row.selected);

    if (this.confirming() || chosen.length === 0 || chosen.some((row) => this.rowError(row) !== '')) {
      return;
    }

    this.confirming.set(true);
    this.failure.set('');

    try {
      const entries = chosen.map((row) => ({
        date: row.date,
        description: row.description.trim(),
        value: row.value,
        categoryId: row.categoryId,
      }));
      const result = await firstValueFrom(
        this.http.post<{ created: number }>(CONFIRM_URL, { entries }),
      );
      this.created.set(result.created);
      this.rows.set([]);
    } catch (error) {
      this.failure.set(describeConfirmation(error, chosen));
    } finally {
      this.confirming.set(false);
    }
  }

  protected again(): void {
    this.created.set(null);
    this.file.set(null);
    this.fileError.set('');
    this.omitted.set(0);
  }
}

function validate(file: File): string {
  const name = file.name.toLowerCase();

  if (!EXTENSIONS.some((extension) => name.endsWith(extension))) {
    return FAILURES['unsupported-file'];
  }

  return file.size > MAX_BYTES ? FAILURES['file-too-large'] : '';
}

function errorCode(error: unknown): string {
  return error instanceof HttpErrorResponse && typeof error.error?.code === 'string'
    ? error.error.code
    : '';
}

function describe(error: unknown, code: string): string {
  if (FAILURES[code]) {
    return FAILURES[code];
  }

  return error instanceof HttpErrorResponse && error.status === 413
    ? FAILURES['file-too-large']
    : 'Não foi possível analisar o arquivo. Tente novamente.';
}

function describeConfirmation(error: unknown, chosen: Row[]): string {
  if (error instanceof HttpErrorResponse && error.status === 422) {
    const index = error.error?.entryIndex;
    const row = typeof index === 'number' ? chosen[index] : undefined;
    return row
      ? `A categoria de "${row.description}" não está mais disponível. Escolha outra e confirme de novo.`
      : 'Uma categoria não está mais disponível. Escolha outra e confirme de novo.';
  }

  return 'Não foi possível salvar as despesas. Nada foi criado. Tente novamente.';
}
