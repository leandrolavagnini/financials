import { HttpClient, httpResource } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { form, FormField, max, min, pattern, required } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { describeFailure } from './failure';
import { currentMonth, formatMonth, MONTH_PATTERN, toIsoDate } from './format';
import { InvestmentRates } from './models';

@Component({
  selector: 'app-investment-rates',
  imports: [FormField, MatButton, MatError, MatFormField, MatInput, MatLabel],
  templateUrl: './investment-rates.html',
  styleUrl: './budget.scss',
})
export class InvestmentRatesTab {
  private readonly http = inject(HttpClient);
  private readonly draft = signal({ percentage: null as number | null, month: currentMonth() });

  protected readonly monthLabel = formatMonth;
  protected readonly rates = httpResource<InvestmentRates>(() => ({
    url: '/api/investment-rates',
    params: { month: toIsoDate(currentMonth()) },
  }));
  protected readonly submitting = signal(false);
  protected readonly failure = signal('');
  protected readonly rateForm = form(this.draft, (path) => {
    required(path.percentage, { message: 'Informe o percentual.' });
    min(path.percentage, 0, { message: 'Use um valor de 0 a 100.' });
    max(path.percentage, 100, { message: 'Use um valor de 0 a 100.' });
    required(path.month, { message: 'Informe o mês.' });
    pattern(path.month, MONTH_PATTERN, { message: 'Use o formato AAAA-MM.' });
  });

  protected async save(event: Event): Promise<void> {
    event.preventDefault();
    this.rateForm().markAsTouched();

    if (this.submitting() || this.rateForm().invalid()) {
      return;
    }

    const { percentage, month } = this.draft();
    this.submitting.set(true);
    this.failure.set('');

    try {
      await firstValueFrom(
        this.http.put(`/api/investment-rates/${toIsoDate(month)}`, { percentage }),
      );
      this.rateForm().reset({ percentage: null, month: currentMonth() });
      this.rates.reload();
    } catch (error) {
      this.failure.set(describeFailure(error));
    } finally {
      this.submitting.set(false);
    }
  }
}
