import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { currentMonth } from './format';
import { RecurringKind } from './models';
import { RecurringItems } from './recurring-items';
import { page } from './testing';

describe('RecurringItems', () => {
  let fixture: ComponentFixture<RecurringItems>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const ui = page(
    () => element,
    () => http,
  );
  const thisMonth = `${currentMonth()}-01`;
  const salary = {
    id: '1',
    name: 'Salário',
    categoryId: null,
    closedFrom: null,
    currentValue: 5500,
    versions: [
      { month: '2027-01-01', value: 5000 },
      { month: '2027-05-01', value: 5500 },
    ],
  };
  const categories = [
    { id: 'home', name: 'Moradia', isActive: true },
    { id: 'old', name: 'Antiga', isActive: false },
  ];

  async function render(kind: RecurringKind, items: object[] = [salary]): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(RecurringItems);
    fixture.componentRef.setInput('kind', kind);
    element = fixture.nativeElement;
    TestBed.tick();
    await ui.flush(`/api/${kind}`, items);

    if (kind === 'fixed-expenses') {
      await ui.flush('/api/categories', categories);
    }
  }

  afterEach(() => http.verify());

  it('shows the current value and the history in month order', async () => {
    await render('incomes');

    expect(ui.text('.value')).toContain('5.500,00');
    await ui.click('.history-toggle');

    const history = ui.texts('.history li');
    expect(history[0]).toContain('jan');
    expect(history[0]).toContain('5.000,00');
    expect(history[1]).toContain('mai');
  });

  it('registers an income from the current month by default', async () => {
    await render('incomes', []);
    await ui.type('.create input[type="text"], .create input:not([type])', 'Freela');
    await ui.type('.create input[type="number"]', '800');

    await ui.submit('.create');

    const request = http.expectOne({ method: 'POST', url: '/api/incomes' });
    expect(request.request.body).toEqual({ name: 'Freela', value: 800, month: thisMonth });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/incomes', []);
  });

  it('refuses an empty name and a value that is not positive', async () => {
    await render('incomes', []);
    await ui.type('.create input[type="number"]', '0');

    await ui.submit('.create');

    expect(ui.texts('mat-error')).toEqual(['Informe o nome.', 'O valor deve ser maior que zero.']);
  });

  it('offers only active categories and requires one', async () => {
    await render('fixed-expenses', []);

    expect(ui.texts('.create option')).toEqual(['', 'Moradia']);
    await ui.submit('.create');

    expect(ui.texts('mat-error')).toContain('Escolha a categoria.');
  });

  it('saves a new value for the chosen month', async () => {
    await render('incomes');
    await ui.click('.update');
    await ui.type('.editor input[type="number"]', '6000');
    await ui.type('.editor input[type="month"]', '2027-09');

    await ui.submit('.editor');

    const request = http.expectOne({ method: 'PUT', url: '/api/incomes/1/amounts/2027-09-01' });
    expect(request.request.body).toEqual({ value: 6000 });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/incomes', [salary]);
    expect(element.querySelector('.editor')).toBeNull();
  });

  it('closes an item from the chosen month', async () => {
    await render('incomes');
    await ui.click('.close');

    await ui.submit('.editor');

    const request = http.expectOne({ method: 'POST', url: '/api/incomes/1/close' });
    expect(request.request.body).toEqual({ month: thisMonth });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/incomes', [{ ...salary, closedFrom: thisMonth, currentValue: null }]);
    expect(ui.text('.closed')).toContain('Encerrado a partir de');
    expect(element.querySelector('.update')).toBeNull();
  });
});
