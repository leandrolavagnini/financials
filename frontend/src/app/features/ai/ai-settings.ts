import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, effect, inject, signal } from '@angular/core';
import {
  form,
  FormField,
  maxLength,
  minLength,
  pattern,
  required,
} from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatHint, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { describeFailure } from '../budget/failure';

export type AiProvider = 'Anthropic' | 'OpenAi' | 'Gemini';

export interface AiSettingsView {
  configured: boolean;
  keyUnreadable: boolean;
  provider: AiProvider | null;
  model: string | null;
  keySuffix: string | null;
  defaults: { provider: AiProvider; model: string }[];
}

interface TestOutcome {
  success: boolean;
  failure: string | null;
}

const URL = '/api/ai-settings';
const PROVIDERS: { value: AiProvider; label: string }[] = [
  { value: 'Anthropic', label: 'Anthropic (Claude)' },
  { value: 'OpenAi', label: 'OpenAI' },
  { value: 'Gemini', label: 'Google Gemini' },
];
const SAVE_MESSAGES = { 422: 'Informe a chave de API.' };
const TEST_FAILURES: Record<string, string> = {
  InvalidKey: 'O provedor recusou a chave.',
  UnknownModel: 'O provedor não reconhece esse modelo.',
  RateLimited: 'O provedor limitou as chamadas. Tente de novo em instantes.',
  Unavailable: 'Não foi possível falar com o provedor. Tente de novo.',
};

@Component({
  selector: 'app-ai-settings',
  imports: [FormField, MatButton, MatError, MatFormField, MatHint, MatInput, MatLabel],
  templateUrl: './ai-settings.html',
  styleUrl: './ai-settings.scss',
})
export class AiSettings {
  private readonly http = inject(HttpClient);
  private readonly draft = signal({ provider: 'Anthropic' as AiProvider, model: '', apiKey: '' });
  private initialized = false;

  protected readonly providers = PROVIDERS;
  protected readonly settings = httpResource<AiSettingsView>(() => URL);
  protected readonly hasSavedKey = computed(
    () => this.settings.hasValue() && this.settings.value().configured,
  );
  protected readonly providerLabel = computed(() => {
    const provider = this.settings.hasValue() ? this.settings.value().provider : null;
    return PROVIDERS.find((item) => item.value === provider)?.label ?? '';
  });
  protected readonly confirmingRemoval = signal(false);
  protected readonly busy = signal(false);
  protected readonly success = signal('');
  protected readonly failure = signal('');
  protected readonly testResult = signal<{ ok: boolean; text: string } | null>(null);
  protected readonly aiForm = form(this.draft, (path) => {
    required(path.model, { message: 'Informe o modelo.' });
    maxLength(path.model, 100, { message: 'O nome do modelo é longo demais.' });
    pattern(path.model, /^[A-Za-z0-9._-]+$/, {
      message: 'Use apenas letras, números, ponto, hífen e sublinhado.',
    });
    required(path.apiKey, { when: () => !this.hasSavedKey(), message: 'Informe a chave de API.' });
    minLength(path.apiKey, 8, { message: 'A chave é curta demais.' });
    maxLength(path.apiKey, 512, { message: 'A chave é longa demais.' });
  });

  constructor() {
    effect(() => {
      if (!this.settings.hasValue() || this.initialized) {
        return;
      }

      this.initialized = true;
      const view = this.settings.value();
      const provider = view.provider ?? this.draft().provider;
      this.draft.set({
        provider,
        model: view.model ?? this.defaultModel(provider),
        apiKey: '',
      });
    });
  }

  protected changeProvider(event: Event): void {
    const provider = (event.target as HTMLSelectElement).value as AiProvider;
    const current = this.draft();

    if (provider === current.provider) {
      return;
    }

    const replace = current.model === '' || current.model === this.defaultModel(current.provider);
    this.draft.set({
      ...current,
      provider,
      model: replace ? this.defaultModel(provider) : current.model,
    });
    this.testResult.set(null);
  }

  protected async test(): Promise<void> {
    if (!this.valid() || this.busy()) {
      return;
    }

    this.clearMessages();
    this.busy.set(true);

    try {
      const outcome = await firstValueFrom(this.http.post<TestOutcome>(`${URL}/test`, this.body()));
      this.testResult.set(
        outcome.success
          ? { ok: true, text: 'A chave funcionou.' }
          : {
              ok: false,
              text: TEST_FAILURES[outcome.failure ?? ''] ?? 'O provedor respondeu algo inesperado.',
            },
      );
    } catch (error) {
      this.failure.set(describeFailure(error, SAVE_MESSAGES));
    } finally {
      this.busy.set(false);
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();

    if (!this.valid() || this.busy()) {
      return;
    }

    this.clearMessages();
    this.busy.set(true);

    try {
      await firstValueFrom(this.http.put(URL, this.body()));
      this.aiForm().reset({ ...this.draft(), apiKey: '' });
      this.settings.reload();
      this.success.set('Configuração salva.');
    } catch (error) {
      this.failure.set(describeFailure(error, SAVE_MESSAGES));
    } finally {
      this.busy.set(false);
    }
  }

  protected askRemoval(): void {
    this.clearMessages();
    this.confirmingRemoval.set(true);
  }

  protected cancelRemoval(): void {
    this.confirmingRemoval.set(false);
  }

  protected async remove(): Promise<void> {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);

    try {
      await firstValueFrom(this.http.delete(URL));
      this.draft.update((current) => ({ ...current, apiKey: '' }));
      this.settings.reload();
      this.success.set('Configuração removida.');
    } catch (error) {
      this.failure.set(describeFailure(error));
    } finally {
      this.confirmingRemoval.set(false);
      this.busy.set(false);
    }
  }

  private valid(): boolean {
    this.aiForm().markAsTouched();
    return !this.aiForm().invalid();
  }

  private body() {
    const { provider, model, apiKey } = this.draft();
    return { provider, model: model.trim(), apiKey: apiKey.trim() === '' ? null : apiKey.trim() };
  }

  private defaultModel(provider: AiProvider): string {
    const defaults = this.settings.hasValue() ? this.settings.value().defaults : [];
    return defaults.find((item) => item.provider === provider)?.model ?? '';
  }

  private clearMessages(): void {
    this.success.set('');
    this.failure.set('');
    this.testResult.set(null);
  }
}
