export interface Category {
  id: string;
  name: string;
  isActive: boolean;
}

export interface AmountVersion {
  month: string;
  value: number;
}

export interface RecurringItem {
  id: string;
  name: string;
  categoryId: string | null;
  closedFrom: string | null;
  currentValue: number | null;
  versions: AmountVersion[];
}

export interface InvestmentRates {
  current: number | null;
  versions: { month: string; percentage: number }[];
}

export type RecurringKind = 'incomes' | 'fixed-expenses';
