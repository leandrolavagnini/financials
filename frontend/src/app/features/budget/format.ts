const currency = new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' });
const monthName = new Intl.DateTimeFormat('pt-BR', {
  month: 'short',
  year: 'numeric',
  timeZone: 'UTC',
});

export const MONTH_PATTERN = /^\d{4}-(0[1-9]|1[0-2])$/;

export function formatMoney(value: number): string {
  return currency.format(value);
}

export function formatMonth(isoDate: string): string {
  return monthName.format(new Date(`${isoDate.slice(0, 7)}-01T00:00:00Z`));
}

export function currentMonth(today = new Date()): string {
  return `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}`;
}

export function toIsoDate(month: string): string {
  return `${month}-01`;
}
