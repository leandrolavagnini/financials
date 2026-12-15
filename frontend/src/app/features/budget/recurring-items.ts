import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import {
  form,
  FormField,
  max,
  maxLength,
  min,
  pattern,
  required,
} from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { firstValueFrom, Observable } from 'rxjs';
import { describeFailure } from './failure';
import { currentMonth, formatMoney, formatMonth, MONTH_PATTERN, toIsoDate } from './format';
import { Category, RecurringItem, RecurringKind } from './models';

const MAXIMUM = 999_999_999_999.99;
const MESSAGES = {
  409: 'Este item já foi encerrado.',
  422: 'Essa categoria não está disponível.',
};

interface Editing {
  id: string;
  action: 'value' | 'close';
}

@Component({
  selector: 'app-recurring-items',
  imports: [FormField, MatButton, MatError, MatFormField, MatInput, MatLabel],
  templateUrl: './recurring-items.html',
  styleUrl: './budget.scss',
})
export class RecurringItems {
  readonly kind = input.required<RecurringKind>();

  private readonly http = inject(HttpClient);
  private readonly draft = signal({
    name: '',
    categoryId: '',
    value: null as number | null,
    month: currentMonth(),
  });
  private readonly change = signal({ value: null as number | null, month: currentMonth() });

  protected readonly money = formatMoney;
  protected readonly monthLabel = formatMonth;
  protected readonly hasCategory = computed(() => this.kind() === 'fixed-expenses');
  protected readonly items = httpResource<RecurringItem[]>(() => ({
    url: `/api/${this.kind()}`,
    params: { month: toIsoDate(currentMonth()) },
  }));
  protected readonly categories = httpResource<Category[]>(() =>
    this.hasCategory() ? '/api/categories' : undefined,
  );
  protected readonly activeCategories = computed(() =>
    this.categories.hasValue() ? this.categories.value().filter((item) => item.isActive) : [],
  );
  protected readonly editing = signal<Editing | null>(null);
  protected readonly historyOf = signal('');
  protected readonly submitting = signal(false);
  protected readonly failure = signal('');

  protected readonly createForm = form(this.draft, (path) => {
    required(path.name, { message: 'Informe o nome.' });
    maxLength(path.name, 100, { message: 'O nome é longo demais.' });
    required(path.categoryId, {
      message: 'Escolha a categoria.',
      when: () => this.hasCategory(),
    });
    required(path.value, { message: 'Informe o valor.' });
    min(path.value, 0.01, { message: 'O valor deve ser maior que zero.' });
    max(path.value, MAXIMUM, { message: 'O valor é alto demais.' });
    required(path.month, { message: 'Informe o mês.' });
    pattern(path.month, MONTH_PATTERN, { message: 'Use o formato AAAA-MM.' });
  });

  protected readonly changeForm = form(this.change, (path) => {
    required(path.value, {
      message: 'Informe o valor.',
      when: () => this.editing()?.action === 'value',
    });
    min(path.value, 0.01, { message: 'O valor deve ser maior que zero.' });
    max(path.value, MAXIMUM, { message: 'O valor é alto demais.' });
    required(path.month, { message: 'Informe o mês.' });
    pattern(path.month, MONTH_PATTERN, { message: 'Use o formato AAAA-MM.' });
  });

  protected categoryName(id: string | null): string {
    const list = this.categories.hasValue() ? this.categories.value() : [];
    return list.find((category) => category.id === id)?.name ?? '';
  }

  protected open(item: RecurringItem, action: Editing['action']): void {
    this.failure.set('');
    this.changeForm().reset({ value: null, month: currentMonth() });
    this.editing.set({ id: item.id, action });
  }

  protected cancel(): void {
    this.editing.set(null);
  }

  protected toggleHistory(item: RecurringItem): void {
    this.historyOf.update((id) => (id === item.id ? '' : item.id));
  }

  protected async create(event: Event): Promise<void> {
    event.preventDefault();
    this.createForm().markAsTouched();

    if (this.createForm().invalid()) {
      return;
    }

    const { name, categoryId, value, month } = this.draft();
    const body = {
      name,
      value,
      month: toIsoDate(month),
      ...(this.hasCategory() ? { categoryId } : {}),
    };

    if (await this.send(this.http.post(`/api/${this.kind()}`, body))) {
      this.createForm().reset({ name: '', categoryId: '', value: null, month: currentMonth() });
    }
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    const editing = this.editing();
    this.changeForm().markAsTouched();

    if (!editing || this.changeForm().invalid()) {
      return;
    }

    const { value, month } = this.change();
    const url = `/api/${this.kind()}/${editing.id}`;
    const request =
      editing.action === 'value'
        ? this.http.put(`${url}/amounts/${toIsoDate(month)}`, { value })
        : this.http.post(`${url}/close`, { month: toIsoDate(month) });

    if (await this.send(request)) {
      this.editing.set(null);
    }
  }

  protected async changeCategory(item: RecurringItem, event: Event): Promise<void> {
    const select = event.target as HTMLSelectElement;
    const url = `/api/${this.kind()}/${item.id}/category`;

    if (!(await this.send(this.http.put(url, { categoryId: select.value })))) {
      select.value = item.categoryId ?? '';
    }
  }

  private async send(request: Observable<unknown>): Promise<boolean> {
    if (this.submitting()) {
      return false;
    }

    this.submitting.set(true);
    this.failure.set('');

    try {
      await firstValueFrom(request);
      this.items.reload();
      return true;
    } catch (error) {
      this.failure.set(describeFailure(error, MESSAGES));
      return false;
    } finally {
      this.submitting.set(false);
    }
  }
}
