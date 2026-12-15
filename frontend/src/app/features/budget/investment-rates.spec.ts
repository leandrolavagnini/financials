import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { InvestmentRatesTab } from './investment-rates';
import { page } from './testing';

describe('InvestmentRates', () => {
  let fixture: ComponentFixture<InvestmentRatesTab>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const ui = page(
    () => element,
    () => http,
  );

  async function render(body: object): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(InvestmentRatesTab);
    element = fixture.nativeElement;
    TestBed.tick();
    await ui.flush('/api/investment-rates', body);
  }

  afterEach(() => http.verify());

  it('says when no percentage applies', async () => {
    await render({ current: null, versions: [] });

    expect(ui.text('.current')).toContain('Ainda não definido');
  });

  it('saves the percentage for the chosen month and shows the history', async () => {
    await render({ current: null, versions: [] });
    await ui.type('input[type="number"]', '25');
    await ui.type('input[type="month"]', '2027-05');

    await ui.submit('form');

    const request = http.expectOne({ method: 'PUT', url: '/api/investment-rates/2027-05-01' });
    expect(request.request.body).toEqual({ percentage: 25 });
    request.flush(null);
    await ui.settle();
    await ui.flush('/api/investment-rates', {
      current: 25,
      versions: [{ month: '2027-05-01', percentage: 25 }],
    });
    expect(ui.text('.current')).toContain('25%');
    expect(ui.texts('.list li')[0]).toContain('mai');
  });

  it('refuses a percentage above 100', async () => {
    await render({ current: null, versions: [] });
    await ui.type('input[type="number"]', '101');

    await ui.submit('form');

    expect(ui.text('mat-error')).toBe('Use um valor de 0 a 100.');
  });
});
