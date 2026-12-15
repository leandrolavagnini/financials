import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Group } from './group';

describe('Group', () => {
  let fixture: ComponentFixture<Group>;
  let element: HTMLElement;
  let http: HttpTestingController;
  const me = { email: 'ana@example.test', isCurrentUser: true };
  const other = { email: 'bia@example.test', isCurrentUser: false };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(Group);
    element = fixture.nativeElement;
    TestBed.tick();
  });

  afterEach(() => http.verify());

  const text = (selector: string) => element.querySelector(selector)?.textContent?.trim() ?? '';
  const members = () =>
    Array.from(element.querySelectorAll('.member-email'), (item) => item.textContent!.trim());

  async function settle(): Promise<void> {
    await new Promise((resolve) => setTimeout(resolve));
    TestBed.tick();
  }

  async function loadMembers(list = [me]): Promise<void> {
    http.expectOne({ method: 'GET', url: '/api/group/members' }).flush(list);
    await settle();
  }

  async function submit(address: string): Promise<void> {
    const input = element.querySelector('input')!;
    input.value = address;
    input.dispatchEvent(new Event('input'));
    element.querySelector('form')!.dispatchEvent(new Event('submit', { cancelable: true }));
    await settle();
  }

  async function click(selector: string): Promise<void> {
    element.querySelector<HTMLButtonElement>(selector)!.click();
    await settle();
  }

  it('lists the members and marks the current person', async () => {
    await loadMembers([me, other]);

    expect(members()).toEqual([me.email, other.email]);
    expect(text('.you')).toBe('você');
  });

  it('offers to try again when the list cannot be loaded', async () => {
    http.expectOne('/api/group/members').flush('', { status: 500, statusText: 'Error' });
    await settle();

    expect(text('.failure')).toContain('Não foi possível carregar');
    await click('.retry');

    await loadMembers();
    expect(members()).toEqual([me.email]);
  });

  it('explains an invalid e-mail without asking to confirm', async () => {
    await loadMembers();

    await submit('not-an-email');

    expect(text('mat-error')).toBe('Informe um e-mail válido.');
    expect(element.querySelector('.confirmation')).toBeNull();
  });

  it('sends nothing when the confirmation is cancelled', async () => {
    await loadMembers();
    await submit(other.email);
    expect(text('.confirmation')).toContain('Não há como desfazer');

    await click('.cancel');

    expect(element.querySelector('.confirmation')).toBeNull();
    http.expectNone({ method: 'POST', url: '/api/group/members' });
  });

  it('adds the person after confirmation and reloads the list', async () => {
    await loadMembers();
    await submit(other.email);
    await click('.confirm');

    const request = http.expectOne({ method: 'POST', url: '/api/group/members' });
    expect(request.request.body).toEqual({ email: other.email });
    request.flush(other, { status: 201, statusText: 'Created' });
    await settle();
    await loadMembers([me, other]);

    expect(text('.success')).toContain(other.email);
    expect(members()).toEqual([me.email, other.email]);
  });

  it.each([
    [404, 'Não há conta com esse e-mail.'],
    [409, 'Essa pessoa já está no seu grupo.'],
    [500, 'Não foi possível adicionar. Tente novamente.'],
  ])('explains a refusal with status %i', async (status, message) => {
    await loadMembers();
    await submit(other.email);
    await click('.confirm');

    http
      .expectOne({ method: 'POST', url: '/api/group/members' })
      .flush('', { status, statusText: 'Error' });
    await settle();

    expect(text('form ~ .failure')).toBe(message);
  });
});
