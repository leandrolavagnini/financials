import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { page } from '../budget/testing';
import { StatementImport } from './statement-import';

describe('StatementImport', () => {
  let fixture: ComponentFixture<StatementImport>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const ui = page(
    () => element,
    () => http,
  );
  const configured = {
    configured: true,
    keyUnreadable: false,
    provider: 'Gemini',
    model: 'm',
    keySuffix: '1234',
    defaults: [],
  };
  const categories = [
    { id: 'food', name: 'Alimentação', isActive: true },
    { id: 'other', name: 'Outros', isActive: true },
    { id: 'old', name: 'Antiga', isActive: false },
  ];
  const entry = (patch: object = {}) => ({
    date: '2027-04-05',
    description: 'PADARIA CENTRO',
    value: 45.9,
    categoryId: 'food',
    status: 'New',
    reason: null,
    ...patch,
  });
  const preview = (entries: object[], omitted = 0) => ({ format: 'Ofx', entries, omitted });

  async function render(ai: object = configured): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(StatementImport);
    element = fixture.nativeElement;
    TestBed.tick();
    await ui.flush('/api/ai-settings', ai);
    await ui.flush('/api/categories', categories);
  }

  afterEach(() => http.verify());

  const input = (selector: string) => element.querySelector<HTMLInputElement>(selector)!;
  const rows = () => Array.from(element.querySelectorAll('.preview > li'));

  async function pick(name: string, size = 100): Promise<File> {
    const file = new File(['x'], name);
    Object.defineProperty(file, 'size', { value: size });
    Object.defineProperty(input('input[type=file]'), 'files', {
      value: { 0: file, length: 1, item: () => file },
      configurable: true,
    });
    input('input[type=file]').dispatchEvent(new Event('change'));
    await ui.settle();
    return file;
  }

  async function analyze(body: object): Promise<void> {
    await pick('extrato.ofx');
    await ui.submit('form');
    http.expectOne({ method: 'POST', url: '/api/statement-imports/analyze' }).flush(body);
    await ui.settle();
  }

  async function type(selector: string, value: string, index = 0): Promise<void> {
    const field = element.querySelectorAll<HTMLInputElement | HTMLSelectElement>(selector)[index];
    field.value = value;
    field.dispatchEvent(new Event('input'));
    field.dispatchEvent(new Event('change'));
    await ui.settle();
  }

  describe('upload', () => {
    it('explains what is sent to the provider and enables the upload', async () => {
      await render();

      expect(ui.text('.notice')).toContain('PDF são enviados inteiros a Google Gemini');
      expect(ui.text('.notice')).toContain('só as descrições');
      expect(ui.text('.notice')).toContain('O arquivo não é guardado');
      expect(input('input[type=file]').disabled).toBe(false);
      expect(input('input[type=file]').accept).toBe('.pdf,.csv,.ofx');
      expect(element.querySelector('.ai-missing')).toBeNull();
    });

    it('sends the user to the AI settings when the group has none', async () => {
      await render({ ...configured, configured: false, provider: null });

      expect(ui.text('.ai-missing')).toContain('A IA ainda não está configurada.');
      expect(element.querySelector('.ai-missing a')!.getAttribute('href')).toBe('/ai');
      expect(input('input[type=file]').disabled).toBe(true);
      expect(element.querySelector<HTMLButtonElement>('.analyze')!.disabled).toBe(true);
    });

    it('asks for a file before analyzing', async () => {
      await render();

      await ui.submit('form');

      expect(ui.text('.file-error')).toBe('Escolha um arquivo PDF, CSV ou OFX.');
      http.expectNone('/api/statement-imports/analyze');
    });

    it.each([
      ['notas.txt', 100, 'Formato não aceito. Envie um arquivo PDF, CSV ou OFX.'],
      ['grande.pdf', 10 * 1024 * 1024 + 1, 'O arquivo é grande demais. O limite é de 10 MB e 1.000 lançamentos.'],
    ])('refuses %s before sending it', async (name, size, message) => {
      await render();

      await pick(name, size);
      await ui.submit('form');

      expect(ui.text('.file-error')).toBe(message);
      http.expectNone('/api/statement-imports/analyze');
    });

    it('sends the file as multipart form data and shows that it is working', async () => {
      await render();
      const file = await pick('Extrato.OFX');

      await ui.submit('form');

      expect(ui.text('.analyze')).toBe('Analisando…');
      expect(ui.text('.waiting')).toContain('PDFs grandes podem levar alguns minutos');
      expect(element.querySelector<HTMLButtonElement>('.analyze')!.disabled).toBe(true);
      await ui.submit('form');
      const request = http.expectOne({ method: 'POST', url: '/api/statement-imports/analyze' });
      expect(request.request.body instanceof FormData).toBe(true);
      expect(((request.request.body as FormData).get('file') as File).name).toBe(file.name);
      request.flush(preview([entry()]));
      await ui.settle();
      expect(rows().length).toBe(1);
    });

    it.each([
      ['unsupported-file', 415, 'Formato não aceito. Envie um arquivo PDF, CSV ou OFX.'],
      ['file-too-large', 413, 'O arquivo é grande demais. O limite é de 10 MB e 1.000 lançamentos.'],
      ['unreadable-file', 422, 'Não foi possível ler o arquivo. Ele pode estar corrompido, protegido por senha ou sem lançamentos.'],
      ['provider-error', 502, 'O provedor de IA não conseguiu processar o arquivo. Tente de novo.'],
    ])('explains the %s failure and lets the user try again', async (code, status, message) => {
      await render();
      await pick('extrato.ofx');
      await ui.submit('form');

      http
        .expectOne('/api/statement-imports/analyze')
        .flush({ code }, { status, statusText: 'Error' });
      await ui.settle();

      expect(ui.text('.analysis-failure')).toBe(message);
      expect(element.querySelector<HTMLButtonElement>('.analyze')!.disabled).toBe(false);
    });

    it('guides to the AI settings when the server says it is not configured', async () => {
      await render();
      await pick('extrato.ofx');
      await ui.submit('form');

      http
        .expectOne('/api/statement-imports/analyze')
        .flush({ code: 'ai-not-configured' }, { status: 409, statusText: 'Conflict' });
      await ui.settle();

      expect(ui.text('.ai-missing')).toContain('A IA ainda não está configurada.');
      expect(ui.text('.analysis-failure')).toContain('Informe a chave do provedor');
      expect(input('input[type=file]').disabled).toBe(true);
    });

    it('treats a bare 413 from the proxy as a file that is too large', async () => {
      await render();
      await pick('extrato.ofx');
      await ui.submit('form');

      http
        .expectOne('/api/statement-imports/analyze')
        .flush('<html>', { status: 413, statusText: 'Too Large' });
      await ui.settle();

      expect(ui.text('.analysis-failure')).toContain('grande demais');
    });
  });

  describe('preview', () => {
    const mixed = [
      entry(),
      entry({ description: 'JA IMPORTADA', status: 'Duplicate' }),
      entry({ description: 'SALARIO', status: 'NotExpense', reason: 'Entrada de dinheiro', categoryId: null }),
    ];

    it('lists every entry, marking only the new ones and saying why the others are off', async () => {
      await render();

      await analyze(preview(mixed));

      expect(rows().length).toBe(3);
      const checked = Array.from(element.querySelectorAll<HTMLInputElement>('.select'), (box) => box.checked);
      expect(checked).toEqual([true, false, false]);
      expect(ui.texts('.badge')).toEqual(['Duplicada', 'Não é gasto: Entrada de dinheiro']);
      expect(ui.text('.confirm')).toBe('Salvar 1 despesa');
      expect(input('.description').value).toBe('PADARIA CENTRO');
      expect(input('.amount').value).toBe('45.9');
      expect(ui.texts('.category')[0]).toContain('Alimentação');
      expect(ui.texts('.category')[0]).not.toContain('Antiga');
    });

    it('says how many lines were left out', async () => {
      await render();

      await analyze(preview([entry()], 3));

      expect(ui.text('.omitted')).toContain('3 linhas foram omitidas');
    });

    it('warns when the file spans several months, and only then', async () => {
      await render();
      await analyze(preview([entry(), entry({ date: '2027-05-02' })]));
      expect(ui.text('.months')).toContain('2 meses');
      expect(ui.text('.months')).toContain('abr. de 2027');
      expect(ui.text('.months')).toContain('mai. de 2027');
      await ui.click('.discard');

      await analyze(preview([entry(), entry({ date: '2027-04-20' })]));

      expect(element.querySelector('.months')).toBeNull();
    });

    it('saves only the marked entries with the edited fields', async () => {
      await render();
      await analyze(preview(mixed));
      await type('.description', '  Pão e leite ');
      await type('.amount', '50.5');
      await type('.date', '2027-04-06');
      await type('.category', 'other');
      await ui.click('.confirm');

      const request = http.expectOne({ method: 'POST', url: '/api/statement-imports' });
      expect(request.request.body).toEqual({
        entries: [
          { date: '2027-04-06', description: 'Pão e leite', value: 50.5, categoryId: 'other' },
        ],
      });
      request.flush({ created: 1 });
      await ui.settle();
      expect(ui.text('.success')).toBe('1 despesa criada.');
      expect(element.querySelector('.to-expenses')!.getAttribute('href')).toBe('/expenses');
    });

    it('lets the user include a duplicate or an income on purpose', async () => {
      await render();
      await analyze(preview(mixed));

      const boxes = element.querySelectorAll<HTMLInputElement>('.select');
      boxes[1].click();
      await ui.settle();

      expect(ui.text('.confirm')).toBe('Salvar 2 despesas');
    });

    it('marks and unmarks all entries', async () => {
      await render();
      await analyze(preview(mixed));

      await ui.click('.mark-all');
      expect(ui.text('.confirm')).toBe('Salvar 3 despesas');
      await ui.click('.unmark-all');

      expect(element.querySelector<HTMLButtonElement>('.confirm')!.disabled).toBe(true);
      expect(ui.text('.confirm')).toBe('Salvar 0 despesas');
    });

    it('blocks the confirmation and points to the invalid entry', async () => {
      await render();
      await analyze(preview([entry(), entry({ description: 'SEM CATEGORIA', categoryId: null })]));
      await ui.click('.mark-all');
      await type('.description', '   ', 0);
      await type('.amount', '0', 1);

      await ui.click('.confirm');

      expect(ui.texts('.row-error')).toEqual(['Informe a descrição.', 'O valor deve ser maior que zero.']);
      http.expectNone({ method: 'POST', url: '/api/statement-imports' });
      await type('.description', 'Padaria', 0);
      await type('.amount', '9', 1);
      await ui.click('.confirm');
      expect(ui.texts('.row-error')).toEqual(['Escolha a categoria.']);
    });

    it('creates nothing when the user gives up', async () => {
      await render();
      await analyze(preview(mixed));

      await ui.click('.discard');

      http.expectNone({ method: 'POST', url: '/api/statement-imports' });
      expect(element.querySelector('input[type=file]')).not.toBeNull();
      expect(rows().length).toBe(0);
    });

    it('sends the confirmation once even when clicked twice', async () => {
      await render();
      await analyze(preview([entry()]));

      element.querySelector<HTMLButtonElement>('.confirm')!.click();
      element.querySelector<HTMLButtonElement>('.confirm')!.click();
      await ui.settle();

      expect(ui.text('.confirm')).toBe('Salvando…');
      expect(element.querySelector<HTMLButtonElement>('.confirm')!.disabled).toBe(true);
      http.expectOne({ method: 'POST', url: '/api/statement-imports' }).flush({ created: 1 });
      await ui.settle();
    });

    it('keeps the preview and names the entry when its category is no longer available', async () => {
      await render();
      await analyze(preview([entry(), entry({ description: 'LOJA' })]));
      await ui.click('.mark-all');

      await ui.click('.confirm');
      http
        .expectOne('/api/statement-imports')
        .flush({ entryIndex: 1 }, { status: 422, statusText: 'Unprocessable' });
      await ui.settle();

      expect(ui.text('.confirm-failure')).toContain('"LOJA"');
      expect(rows().length).toBe(2);
    });

    it('keeps the preview when saving fails for another reason', async () => {
      await render();
      await analyze(preview([entry()]));

      await ui.click('.confirm');
      http.expectOne('/api/statement-imports').flush('', { status: 500, statusText: 'Error' });
      await ui.settle();

      expect(ui.text('.confirm-failure')).toContain('Nada foi criado');
      expect(rows().length).toBe(1);
      expect(element.querySelector<HTMLButtonElement>('.confirm')!.disabled).toBe(false);
    });

    it('offers to import another file after saving', async () => {
      await render();
      await analyze(preview([entry()]));
      await ui.click('.confirm');
      http.expectOne('/api/statement-imports').flush({ created: 1 });
      await ui.settle();

      await ui.click('.again');

      expect(element.querySelector('input[type=file]')).not.toBeNull();
      expect(element.querySelector('.success')).toBeNull();
    });
  });
});
