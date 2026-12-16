import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { currentMonth } from '../budget/format';
import { page } from '../budget/testing';
import { Expenses } from './expenses';

describe('Expenses', () => {
  let fixture: ComponentFixture<Expenses>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const ui = page(
    () => element,
    () => http,
  );
  const categories = [
    { id: 'food', name: 'Alimentação', isActive: true },
    { id: 'old', name: 'Antiga', isActive: false },
  ];
  const market = {
    id: '1',
    description: 'Mercado',
    value: 250.5,
    date: '2027-05-10',
    categoryId: 'old',
    source: 'Manual',
  };
  const month = { total: 250.5, expenses: [market] };
  const empty = { total: 0, expenses: [] };

  async function render(body: object = month): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Expenses);
    element = fixture.nativeElement;
    TestBed.tick();
    await ui.flush('/api/categories', categories);
    await ui.flush('/api/variable-expenses', body);
  }

  afterEach(() => http.verify());

  it('opens in the current month and lists the expenses with their total', async () => {
    await render();

    expect(ui.text('.total')).toContain('250,50');
    expect(ui.text('.list .name')).toBe('Mercado');
    expect(ui.text('.list .muted')).toBe('10/05 · Antiga');
  });

  it('asks for another month and says when it is empty', async () => {
    await render();

    await ui.click('.previous');

    const request = http.expectOne((item) => item.url === '/api/variable-expenses');
    expect(request.request.params.get('month')).not.toBe(`${currentMonth()}-01`);
    request.flush(empty);
    await ui.settle();
    expect(ui.text('.list')).toBe('Nenhuma despesa neste mês.');
    expect(ui.text('.total')).toContain('0,00');
  });

  it('explains the missing fields', async () => {
    await render(empty);

    await ui.submit('.entry');

    expect(ui.texts('mat-error')).toEqual([
      'Informe a descrição.',
      'Informe o valor.',
      'Escolha a categoria.',
    ]);
  });

  it('registers an expense with today as the suggested date', async () => {
    await render(empty);
    expect(ui.texts('.entry option')).toEqual(['', 'Alimentação']);
    await ui.type('.entry input:not([type="number"]):not([type="date"])', 'Padaria');
    await ui.type('.entry input[type="number"]', '18.9');
    await ui.type('.entry select', 'food');

    await ui.submit('.entry');

    const request = http.expectOne({ method: 'POST', url: '/api/variable-expenses' });
    expect(request.request.body).toMatchObject({
      description: 'Padaria',
      value: 18.9,
      categoryId: 'food',
    });
    expect(request.request.body.date.startsWith(currentMonth())).toBe(true);
    request.flush({});
    await ui.settle();
    await ui.flush('/api/variable-expenses', empty);
    expect(ui.text('.success')).toContain('Despesa salva');
  });

  it('registers a purchase in installments and previews the split', async () => {
    await render(empty);
    await ui.type('.entry input:not([type="number"]):not([type="date"]):not([type="checkbox"])', 'TV');
    await ui.type('.entry input[type="number"]', '100');
    await ui.type('.entry select', 'food');
    await ui.click('.installment input[type="checkbox"]');
    await ui.type('.installments', '3');
    expect(ui.text('.hint')).toContain('33,34');

    await ui.submit('.entry');

    const request = http.expectOne({ method: 'POST', url: '/api/variable-expenses' });
    expect(request.request.body).toMatchObject({ value: 100, installments: 3 });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/variable-expenses', empty);
    expect(ui.text('.success')).toContain('3 parcelas');
  });

  it('deletes every installment of a purchase', async () => {
    await render({
      total: 50,
      expenses: [{ ...market, installmentNumber: 1, installmentCount: 2 }],
    });
    expect(ui.text('.installment-badge')).toBe('Parcela 1/2');
    await ui.click('.remove');

    await ui.click('.confirm-all');

    http
      .expectOne({ method: 'DELETE', url: '/api/variable-expenses/1?allInstallments=true' })
      .flush(null);
    await ui.settle();
    await ui.flush('/api/variable-expenses', empty);
  });

  it('edits an expense keeping its deactivated category', async () => {
    await render();
    await ui.click('.edit');
    expect(ui.texts('.entry option')).toEqual(['', 'Alimentação', 'Antiga']);
    await ui.type('.entry input[type="date"]', '2027-06-02');

    await ui.submit('.entry');

    const request = http.expectOne({ method: 'PUT', url: '/api/variable-expenses/1' });
    expect(request.request.body).toEqual({
      description: 'Mercado',
      value: 250.5,
      date: '2027-06-02',
      categoryId: 'old',
    });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/variable-expenses', empty);
  });

  it('deletes only after confirmation', async () => {
    await render();
    await ui.click('.remove');
    await ui.click('.keep');
    http.expectNone({ method: 'DELETE', url: '/api/variable-expenses/1' });

    await ui.click('.remove');
    await ui.click('.confirm');

    http.expectOne({ method: 'DELETE', url: '/api/variable-expenses/1' }).flush(null);
    await ui.settle();
    await ui.flush('/api/variable-expenses', empty);
    expect(ui.text('.success')).toBe('Despesa excluída.');
  });
  it('links to the statement import', async () => {
    await render();

    expect(element.querySelector('.import')!.getAttribute('href')).toBe('/expenses/import');
  });

  it('marks only the imported expenses', async () => {
    await render({
      total: 30,
      expenses: [market, { ...market, id: '2', description: 'Uber', source: 'Import' }],
    });

    expect(ui.texts('.list .name')).toEqual(['Mercado', 'Uber Importada']);
    expect(ui.texts('.badge')).toEqual(['Importada']);
  });

  it('changes the category from the row, keeping the other fields', async () => {
    await render({ total: 40, expenses: [{ ...market, source: 'Import' }] });

    await ui.type('.quick-category', 'food');
    const request = http.expectOne({ method: 'PUT', url: '/api/variable-expenses/1' });

    expect(request.request.body).toEqual({
      description: 'Mercado',
      value: 250.5,
      date: '2027-05-10',
      categoryId: 'food',
    });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/variable-expenses', month);
    expect(ui.text('.success')).toBe('Categoria alterada.');
  });

  it('lists the deactivated category of the row among the options', async () => {
    await render();

    expect(ui.texts('.quick-category option')).toEqual(['Alimentação', 'Antiga']);
  });

  it('restores the row category when the change cannot be saved', async () => {
    await render();

    await ui.type('.quick-category', 'food');
    http
      .expectOne({ method: 'PUT', url: '/api/variable-expenses/1' })
      .flush({}, { status: 500, statusText: 'Error' });
    await ui.settle();

    expect(ui.text('.failure')).toContain('Não foi possível salvar');
    expect(element.querySelector<HTMLSelectElement>('.quick-category')!.value).toBe('old');
  });

});
