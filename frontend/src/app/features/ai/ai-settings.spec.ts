import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { page } from '../budget/testing';
import { AiSettings, AiSettingsView } from './ai-settings';

describe('AiSettings', () => {
  let fixture: ComponentFixture<AiSettings>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const ui = page(
    () => element,
    () => http,
  );
  const defaults: AiSettingsView['defaults'] = [
    { provider: 'Anthropic', model: 'claude-default' },
    { provider: 'OpenAi', model: 'gpt-default' },
    { provider: 'Gemini', model: 'gemini-default' },
  ];
  const empty: AiSettingsView = {
    configured: false,
    keyUnreadable: false,
    provider: null,
    model: null,
    keySuffix: null,
    defaults,
  };
  const saved: AiSettingsView = {
    configured: true,
    keyUnreadable: false,
    provider: 'OpenAi',
    model: 'gpt-saved',
    keySuffix: '1234',
    defaults,
  };

  async function render(view: AiSettingsView = empty): Promise<void> {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AiSettings);
    element = fixture.nativeElement;
    TestBed.tick();
    await ui.flush('/api/ai-settings', view);
  }

  afterEach(() => http.verify());

  const input = (selector: string) => element.querySelector<HTMLInputElement>(selector)!;
  const model = () => element.querySelector<HTMLInputElement>('input:not([type=password])')!;
  const key = () => element.querySelector<HTMLInputElement>('input[type=password]')!;
  const provider = () => element.querySelector<HTMLSelectElement>('select')!;

  async function choose(value: string): Promise<void> {
    provider().value = value;
    provider().dispatchEvent(new Event('change'));
    await ui.settle();
  }

  it('says the AI is not configured and suggests the model of the first provider', async () => {
    await render();

    expect(ui.text('.state')).toBe('A IA ainda não está configurada.');
    expect(provider().value).toBe('Anthropic');
    expect(model().value).toBe('claude-default');
    expect(element.querySelector('.remove')).toBeNull();
  });

  it('suggests the default model when the provider changes and keeps a custom one', async () => {
    await render();

    await choose('Gemini');
    expect(model().value).toBe('gemini-default');

    await ui.type('input:not([type=password])', 'my-model');
    await choose('OpenAi');
    expect(model().value).toBe('my-model');
  });

  it('shows the saved settings with only the end of the key and never the key itself', async () => {
    await render(saved);

    expect(ui.text('.state')).toContain('OpenAI');
    expect(ui.text('.state')).toContain('gpt-saved');
    expect(ui.text('.state')).toContain('1234');
    expect(provider().value).toBe('OpenAi');
    expect(model().value).toBe('gpt-saved');
    expect(key().value).toBe('');
    expect(element.textContent).toContain('Deixe em branco para manter a chave salva.');
    expect(element.querySelector('.remove')).not.toBeNull();
  });

  it('requires the key only while there is none saved', async () => {
    await render();

    await ui.submit('form');
    expect(element.textContent).toContain('Informe a chave de API.');

    await ui.type('input[type=password]', 'short');
    await ui.submit('form');
    expect(element.textContent).toContain('A chave é curta demais.');
    http.expectNone('/api/ai-settings');
  });

  it('saves the typed key, then clears the field and shows only its end', async () => {
    await render();

    await ui.type('input[type=password]', 'sk-secret-key-9876');
    await ui.submit('form');
    const request = http.expectOne({ method: 'PUT', url: '/api/ai-settings' });
    expect(request.request.body).toEqual({
      provider: 'Anthropic',
      model: 'claude-default',
      apiKey: 'sk-secret-key-9876',
    });
    request.flush({});
    await ui.settle();
    await ui.flush('/api/ai-settings', {
      ...saved,
      provider: 'Anthropic',
      model: 'claude-default',
      keySuffix: '9876',
    });

    expect(ui.text('.success')).toBe('Configuração salva.');
    expect(key().value).toBe('');
    expect(element.textContent).not.toContain('sk-secret-key-9876');
    expect(ui.text('.state')).toContain('9876');
  });

  it('saves without the key when one is already saved', async () => {
    await render(saved);

    await ui.type('input:not([type=password])', 'gpt-other');
    await ui.submit('form');

    const request = http.expectOne({ method: 'PUT', url: '/api/ai-settings' });
    expect(request.request.body).toEqual({ provider: 'OpenAi', model: 'gpt-other', apiKey: null });
    request.flush('', { status: 500, statusText: 'Error' });
    await ui.settle();
    expect(ui.text('.failure')).toBe('Não foi possível salvar. Tente novamente.');
  });

  it('rejects a model name that could change the request path', async () => {
    await render(saved);

    await ui.type('input:not([type=password])', 'a/b');
    await ui.submit('form');

    expect(element.textContent).toContain('Use apenas letras, números');
    http.expectNone('/api/ai-settings');
  });

  it('tests the values on the screen without saving them', async () => {
    await render();
    await ui.type('input[type=password]', 'typed-key-0000');

    await ui.click('.test');
    const request = http.expectOne({ method: 'POST', url: '/api/ai-settings/test' });
    expect(request.request.body.apiKey).toBe('typed-key-0000');
    request.flush({ success: true, failure: null });
    await ui.settle();

    expect(ui.text('.test-result')).toBe('A chave funcionou.');
    http.expectNone({ method: 'PUT', url: '/api/ai-settings' });
  });

  it.each([
    ['InvalidKey', 'O provedor recusou a chave.'],
    ['UnknownModel', 'O provedor não reconhece esse modelo.'],
    ['RateLimited', 'O provedor limitou as chamadas. Tente de novo em instantes.'],
    ['Unavailable', 'Não foi possível falar com o provedor. Tente de novo.'],
    ['Unexpected', 'O provedor respondeu algo inesperado.'],
  ])('explains the %s test failure without repeating the key', async (failure, text) => {
    await render();
    await ui.type('input[type=password]', 'typed-key-0000');

    await ui.click('.test');
    http
      .expectOne({ method: 'POST', url: '/api/ai-settings/test' })
      .flush({ success: false, failure });
    await ui.settle();

    expect(ui.text('.test-result')).toBe(text);
    expect(element.textContent).not.toContain('typed-key-0000');
  });

  it('asks for confirmation before removing and can give up', async () => {
    await render(saved);

    await ui.click('.remove');
    expect(ui.text('.confirmation')).toContain('A chave será apagada');
    await ui.click('.cancel-removal');
    http.expectNone({ method: 'DELETE', url: '/api/ai-settings' });
    expect(element.querySelector('.confirmation')).toBeNull();

    await ui.click('.remove');
    await ui.click('.confirm-removal');
    http.expectOne({ method: 'DELETE', url: '/api/ai-settings' }).flush(null, {
      status: 204,
      statusText: 'No Content',
    });
    await ui.settle();
    await ui.flush('/api/ai-settings', empty);

    expect(ui.text('.success')).toBe('Configuração removida.');
    expect(ui.text('.state')).toBe('A IA ainda não está configurada.');
  });

  it('asks for the key again when the saved one cannot be read', async () => {
    await render({ ...saved, configured: false, keyUnreadable: true, keySuffix: null });

    expect(ui.text('.state')).toBe('A chave salva não pode mais ser lida. Informe a chave de novo.');
    await ui.submit('form');
    expect(element.textContent).toContain('Informe a chave de API.');
    expect(element.querySelector('.remove')).not.toBeNull();
  });

  it('offers to try again when the settings cannot be loaded', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AiSettings);
    element = fixture.nativeElement;
    TestBed.tick();
    http.expectOne('/api/ai-settings').flush('', { status: 500, statusText: 'Error' });
    await ui.settle();

    expect(ui.text('.failure')).toBe('Não foi possível carregar a configuração.');
    await ui.click('.retry');
    await ui.flush('/api/ai-settings', empty);
    expect(ui.text('.state')).toBe('A IA ainda não está configurada.');
  });

  it('never fills the key field from the server', async () => {
    await render(saved);

    expect(input('input[type=password]').value).toBe('');
    expect(input('input[type=password]').type).toBe('password');
  });
});
