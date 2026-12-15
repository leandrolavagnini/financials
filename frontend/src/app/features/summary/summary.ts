import { httpResource } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { MatButton } from '@angular/material/button';
import { RouterLink } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';
import { Theme } from '../../core/theme/theme';
import { currentMonth, formatMoney, formatMonth, toIsoDate } from '../budget/format';
import { CategoryChart } from './category-chart';
import { colorOf, Mode, SURFACE, toSlices } from './colors';

export interface CategoryShare {
  categoryId: string;
  name: string;
  slot: number;
  total: number;
  percentage: number;
}

export interface MonthlySummary {
  income: number;
  fixedExpenses: number;
  variableExpenses: number;
  balance: number;
  investmentPercentage: number | null;
  investmentTarget: number | null;
  shortfall: number | null;
  hasEntries: boolean;
  categories: CategoryShare[];
}

const percent = new Intl.NumberFormat('pt-BR', { maximumFractionDigits: 2 });

@Component({
  selector: 'app-summary',
  imports: [CategoryChart, FaIconComponent, MatButton, RouterLink],
  templateUrl: './summary.html',
  styleUrls: ['../budget/budget.scss', './summary.scss'],
})
export class Summary {
  private readonly theme = inject(Theme);
  private readonly systemDark = signal(false);

  protected readonly money = formatMoney;
  protected readonly warningIcon = faTriangleExclamation;
  protected readonly month = signal(currentMonth());
  protected readonly monthLabel = computed(() => formatMonth(toIsoDate(this.month())));
  protected readonly isFuture = computed(() => this.month() > currentMonth());
  protected readonly summary = httpResource<MonthlySummary>(() => ({
    url: '/api/summary',
    params: { month: toIsoDate(this.month()) },
  }));
  protected readonly mode = computed<Mode>(() => {
    const preference = this.theme.preference();

    if (preference !== 'system') {
      return preference;
    }

    return this.systemDark() ? 'dark' : 'light';
  });
  protected readonly surface = computed(() => SURFACE[this.mode()]);
  protected readonly rows = computed(() => {
    const shares = this.summary.hasValue() ? this.summary.value().categories : [];
    return shares.map((share) => ({ ...share, color: colorOf(share, this.mode()) }));
  });
  protected readonly slices = computed(() =>
    this.summary.hasValue() ? toSlices(this.summary.value().categories, this.mode()) : [],
  );

  constructor() {
    const query = globalThis.matchMedia?.('(prefers-color-scheme: dark)');

    if (query) {
      const update = () => this.systemDark.set(query.matches);
      update();
      query.addEventListener('change', update);
      inject(DestroyRef).onDestroy(() => query.removeEventListener('change', update));
    }
  }

  protected percentage(value: number): string {
    return `${percent.format(value)}%`;
  }

  protected shift(months: number): void {
    const [year, month] = this.month().split('-').map(Number);
    this.month.set(currentMonth(new Date(year, month - 1 + months, 1)));
  }
}
