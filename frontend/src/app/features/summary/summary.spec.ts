import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, input } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { provideRouter } from '@angular/router';
import { currentMonth } from '../budget/format';
import { page } from '../budget/testing';
import { CategoryChart } from './category-chart';
import { Slice, toSlices } from './colors';
import { Summary } from './summary';

@Component({ selector: 'app-category-chart', template: '' })
class ChartStub {
  readonly slices = input.required<Slice[]>();
  readonly surface = input.required<string>();
}

describe('Summary', () => {
  let fixture: ComponentFixture<Summary>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const ui = page(
    () => element,
    () => http,
  );
  const housing = { categoryId: 'h', name: 'Moradia', slot: 0, total: 3500, percentage: 50 };
  const month = {
    income: 10000,
    fixedExpenses: 4000,
    variableExpenses: 3000,
    balance: 3000,
    investmentPercentage: 20,
    investmentTarget: 2000,
    shortfall: null,
    hasEntries: true,
    categories: [housing],
  };
  const empty = {
    income: 0,
    fixedExpenses: 0,
    variableExpenses: 0,
    balance: 0,
    investmentPercentage: null,
    investmentTarget: null,
    shortfall: null,
    hasEntries: false,
    categories: [],
  };

  async function render(body: object = month): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    TestBed.overrideComponent(Summary, {
      remove: { imports: [CategoryChart] },
      add: { imports: [ChartStub] },
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Summary);
    element = fixture.nativeElement;
    TestBed.tick();
    await ui.flush('/api/summary', body);
  }

  const money = (selector: string) => ui.text(selector).replace(/\s/g, ' ');

  afterEach(() => http.verify());

  it('shows the totals and the amount to invest', async () => {
    await render();

    expect(money('.income')).toBe('R$ 10.000,00');
    expect(money('.fixed')).toBe('R$ 4.000,00');
    expect(money('.variable')).toBe('R$ 3.000,00');
    expect(money('.balance')).toBe('R$ 3.000,00');
    expect(money('.target')).toBe('R$ 2.000,00');
    expect(ui.text('.investment .muted')).toBe('20% das receitas');
    expect(element.querySelector('.warning')).toBeNull();
    expect(element.querySelector('.projection')).toBeNull();
  });

  it('lists each category in text and hands the same data to the chart', async () => {
    await render();

    expect(ui.texts('tbody tr > *')).toEqual(['Moradia', 'R$ 3.500,00', '50%']);
    const chart = fixture.debugElement.query(By.directive(ChartStub)).componentInstance as ChartStub;
    expect(chart.slices()).toEqual([{ label: 'Moradia', value: 3500, color: '#257de0' }]);
  });

  it('warns about a negative balance and the missing investment', async () => {
    await render({ ...month, balance: -500, shortfall: 2500 });

    expect(ui.text('.deficit')).toContain('Sobra negativa');
    expect(ui.text('.shortfall').replace(/\s/g, ' ')).toContain('faltam R$ 2.500,00');
    expect(element.querySelector('.balance.negative')).not.toBeNull();
  });

  it('explains an empty month and leads to the investment settings', async () => {
    await render(empty);

    expect(ui.text('.empty')).toBe('Não há lançamentos neste mês.');
    expect(ui.text('.no-expenses')).toBe('Nenhum gasto neste mês.');
    expect(element.querySelector('.no-rate a')!.getAttribute('href')).toBe(
      '/budget?tab=investments',
    );
    expect(element.querySelector('app-category-chart')).toBeNull();
  });

  it('marks a future month as a projection', async () => {
    await render();

    await ui.click('.next');

    const request = http.expectOne((item) => item.url === '/api/summary');
    expect(request.request.params.get('month')).not.toBe(`${currentMonth()}-01`);
    request.flush(month);
    await ui.settle();
    expect(ui.text('.projection')).toContain('Projeção');
  });

  it('folds categories beyond the palette into a single slice', () => {
    const share = (slot: number, total: number) => ({ ...housing, slot, total });

    const slices = toSlices([share(0, 10), share(8, 3), share(9, 2)], 'light');

    expect(slices.map((slice) => [slice.label, slice.value])).toEqual([
      ['Moradia', 10],
      ['Demais categorias', 5],
    ]);
  });
});
