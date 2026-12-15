import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Categories } from './categories';
import { page } from './testing';

describe('Categories', () => {
  let fixture: ComponentFixture<Categories>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const ui = page(
    () => element,
    () => http,
  );
  const home = { id: 'home', name: 'Moradia', isActive: true };

  beforeEach(async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Categories);
    element = fixture.nativeElement;
    TestBed.tick();
    await ui.flush('/api/categories', [home]);
  });

  afterEach(() => http.verify());

  it('explains a repeated name', async () => {
    await ui.type('.create input', 'moradia');
    await ui.submit('.create');

    http
      .expectOne({ method: 'POST', url: '/api/categories' })
      .flush('', { status: 409, statusText: 'Conflict' });
    await ui.settle();

    expect(ui.text('.failure')).toBe('Já existe uma categoria com esse nome.');
  });

  it('renames a category', async () => {
    await ui.click('.rename');
    await ui.type('.editor input', 'Casa');
    await ui.submit('.editor');

    const request = http.expectOne({ method: 'PUT', url: '/api/categories/home' });
    expect(request.request.body).toEqual({ name: 'Casa', isActive: true });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/categories', [{ ...home, name: 'Casa' }]);
    expect(ui.text('.name')).toBe('Casa');
  });

  it('deactivates and offers to reactivate', async () => {
    await ui.click('.toggle');

    const request = http.expectOne({ method: 'PUT', url: '/api/categories/home' });
    expect(request.request.body).toEqual({ name: 'Moradia', isActive: false });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/categories', [{ ...home, isActive: false }]);
    expect(ui.text('.toggle')).toBe('Reativar');
    expect(ui.text('.muted')).toBe('Desativada');
  });
});
