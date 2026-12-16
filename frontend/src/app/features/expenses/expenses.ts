import { HttpClient, httpResource } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { form, FormField, max, maxLength, min, required } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { RouterLink } from '@angular/router';
import { firstValueFrom, Observable } from 'rxjs';
import { describeFailure } from '../budget/failure';
import { currentMonth, formatMoney, formatMonth, toIsoDate } from '../budget/format';
import { Category } from '../budget/models';

export interface Expense {
  id: string;
  description: string;
  value: number;
  date: string;
  categoryId: string;
  source: 'Manual' | 'Import';
}

export interface MonthlyExpenses {
  total: number;
  expenses: Expense[];
}

const URL = '/api/variable-expenses';
const MAXIMUM = 999_999_999_999.99;
const MESSAGES = {
  404: 'Essa despesa não existe mais.',
  422: 'Essa categoria não está disponível.',
};

@Component({
  selector: 'app-expenses',
  imports: [FormField, MatButton, MatError, MatFormField, MatInput, MatLabel, RouterLink],
  templateUrl: './expenses.html',
  styleUrls: ['../budget/budget.scss', './expenses.scss'],
})
export class Expenses {
  private readonly http = inject(HttpClient);
  private readonly draft = signal(emptyDraft());

  protected readonly money = formatMoney;
  protected readonly month = signal(currentMonth());
  protected readonly monthLabel = computed(() => formatMonth(toIsoDate(this.month())));
  protected readonly expenses = httpResource<MonthlyExpenses>(() => ({
    url: URL,
    params: { month: toIsoDate(this.month()) },
  }));
  protected readonly categories = httpResource<Category[]>(() => '/api/categories');
  protected readonly editing = signal<Expense | null>(null);
  protected readonly removing = signal('');
  protected readonly submitting = signal(false);
  protected readonly success = signal('');
  protected readonly failure = signal('');
  protected readonly options = computed(() => {
    const list = this.categories.hasValue() ? this.categories.value() : [];
    const current = this.editing()?.categoryId;
    return list.filter((category) => category.isActive || category.id === current);
  });

  protected readonly expenseForm = form(this.draft, (path) => {
    required(path.description, { message: 'Informe a descrição.' });
    maxLength(path.description, 200, { message: 'A descrição é longa demais.' });
    required(path.value, { message: 'Informe o valor.' });
    min(path.value, 0.01, { message: 'O valor deve ser maior que zero.' });
    max(path.value, MAXIMUM, { message: 'O valor é alto demais.' });
    required(path.date, { message: 'Informe a data.' });
    required(path.categoryId, { message: 'Escolha a categoria.' });
  });

  protected rowOptions(expense: Expense) {
    const list = this.categories.hasValue() ? this.categories.value() : [];
    return list.filter((category) => category.isActive || category.id === expense.categoryId);
  }

  protected async recategorize(expense: Expense, event: Event): Promise<void> {
    const field = event.target as HTMLSelectElement;
    const categoryId = field.value;

    if (categoryId === '' || categoryId === expense.categoryId) {
      return;
    }

    const body = {
      description: expense.description,
      value: expense.value,
      date: expense.date,
      categoryId,
    };

    if (await this.send(this.http.put(`${URL}/${expense.id}`, body))) {
      this.success.set('Categoria alterada.');
    } else {
      field.value = expense.categoryId;
    }
  }

  protected categoryName(id: string): string {
    const list = this.categories.hasValue() ? this.categories.value() : [];
    return list.find((category) => category.id === id)?.name ?? '';
  }

  protected day(date: string): string {
    return `${date.slice(8, 10)}/${date.slice(5, 7)}`;
  }

  protected shift(months: number): void {
    const [year, month] = this.month().split('-').map(Number);
    this.month.set(currentMonth(new Date(year, month - 1 + months, 1)));
    this.cancel();
    this.success.set('');
  }

  protected edit(expense: Expense): void {
    this.failure.set('');
    this.success.set('');
    this.removing.set('');
    this.editing.set(expense);
    this.expenseForm().reset({
      description: expense.description,
      value: expense.value,
      date: expense.date,
      categoryId: expense.categoryId,
    });
  }

  protected cancel(): void {
    this.removing.set('');
    this.failure.set('');

    if (this.editing()) {
      this.editing.set(null);
      this.expenseForm().reset(emptyDraft());
    }
  }

  protected askRemoval(expense: Expense): void {
    this.cancel();
    this.success.set('');
    this.removing.set(expense.id);
  }

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    this.expenseForm().markAsTouched();

    if (this.expenseForm().invalid()) {
      return;
    }

    const body = this.draft();
    const editing = this.editing();
    const request = editing
      ? this.http.put(`${URL}/${editing.id}`, body)
      : this.http.post(URL, body);

    if (await this.send(request)) {
      this.editing.set(null);
      this.expenseForm().reset(emptyDraft());
      this.success.set(`Despesa salva em ${formatMonth(body.date)}.`);
    }
  }

  protected async remove(expense: Expense): Promise<void> {
    if (await this.send(this.http.delete(`${URL}/${expense.id}`))) {
      this.removing.set('');
      this.success.set('Despesa excluída.');
    }
  }

  private async send(request: Observable<unknown>): Promise<boolean> {
    if (this.submitting()) {
      return false;
    }

    this.submitting.set(true);
    this.failure.set('');
    this.success.set('');

    try {
      await firstValueFrom(request);
      this.expenses.reload();
      return true;
    } catch (error) {
      this.failure.set(describeFailure(error, MESSAGES));
      return false;
    } finally {
      this.submitting.set(false);
    }
  }
}

function emptyDraft() {
  const today = new Date();

  return {
    description: '',
    value: null as number | null,
    date: `${currentMonth(today)}-${String(today.getDate()).padStart(2, '0')}`,
    categoryId: '',
  };
}
