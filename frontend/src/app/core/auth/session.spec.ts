import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { authInterceptor } from './auth-interceptor';
import { Session } from './session';

const TOKEN = { accessToken: 'first', accessTokenExpiresAt: '2030-01-01T00:00:00Z' };
const NEXT_TOKEN = { accessToken: 'second', accessTokenExpiresAt: '2030-01-01T00:00:00Z' };
const UNAUTHORIZED = { status: 401, statusText: 'Unauthorized' };

describe('Session', () => {
  let session: Session;
  let backend: HttpTestingController;
  let navigate: ReturnType<typeof vi.spyOn>;

  beforeEach(() => {
    localStorage.clear();
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    session = TestBed.inject(Session);
    backend = TestBed.inject(HttpTestingController);
    navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
  });

  afterEach(() => {
    backend.verify();
    vi.unstubAllGlobals();
  });

  async function signIn(): Promise<void> {
    const done = session.login('user@example.test', 'Valid-Passw0rd!');
    backend.expectOne('/api/auth/login').flush(TOKEN);
    await done;
  }

  function settle(): Promise<void> {
    return new Promise((resolve) => setTimeout(resolve));
  }

  it('keeps the access token out of browser storage', async () => {
    await signIn();

    expect(session.accessToken()).toBe('first');
    expect(localStorage.length).toBe(0);
    expect(sessionStorage.length).toBe(0);
  });

  it('restores the session when the refresh cookie is accepted', async () => {
    const done = session.restore();
    backend.expectOne('/api/auth/refresh').flush(TOKEN);
    await done;

    expect(session.isAuthenticated()).toBe(true);
  });

  it('starts signed out without navigating when the refresh is refused', async () => {
    const done = session.restore();
    backend.expectOne('/api/auth/refresh').flush(null, UNAUTHORIZED);
    await done;

    expect(session.isAuthenticated()).toBe(false);
    expect(navigate).not.toHaveBeenCalled();
  });

  it('starts signed out when the API is unavailable', async () => {
    const done = session.restore();
    backend.expectOne('/api/auth/refresh').error(new ProgressEvent('error'));
    await done;

    expect(session.isAuthenticated()).toBe(false);
  });

  it('refreshes only once when several callers ask at the same time', async () => {
    const calls = [session.refresh(), session.refresh()];
    backend.expectOne('/api/auth/refresh').flush(TOKEN);

    await expect(Promise.all(calls)).resolves.toEqual([true, true]);
  });

  it('waits for the lock held by another tab before refreshing', async () => {
    let release!: () => void;
    const otherTab = new Promise<void>((resolve) => (release = resolve));
    const request = vi.fn((_name: string, task: () => Promise<unknown>) => otherTab.then(task));
    vi.stubGlobal('navigator', { locks: { request } });

    const done = session.refresh();
    backend.expectNone('/api/auth/refresh');
    release();
    await settle();
    backend.expectOne('/api/auth/refresh').flush(TOKEN);

    await expect(done).resolves.toBe(true);
    expect(request).toHaveBeenCalledWith('session', expect.any(Function));
  });

  it('sends the person to the login when the server ends the session', async () => {
    await signIn();

    const done = session.refresh();
    backend.expectOne('/api/auth/refresh').flush(null, UNAUTHORIZED);

    await expect(done).resolves.toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login'], expect.anything());
  });

  it('signs out in the API and warns the other tabs', async () => {
    await signIn();
    const otherTab = new BroadcastChannel('session');
    const warned = new Promise((resolve) => (otherTab.onmessage = (e) => resolve(e.data)));

    const done = session.logout();
    const request = backend.expectOne('/api/auth/logout');
    expect(request.request.headers.get('Authorization')).toBe('Bearer first');
    request.flush(null);
    await done;

    await expect(warned).resolves.toBe('signed-out');
    expect(session.isAuthenticated()).toBe(false);
    expect(navigate).toHaveBeenCalledWith(['/login']);
    otherTab.close();
  });

  it('renews an expired access token so the logout still reaches the API', async () => {
    await signIn();

    const done = session.logout();
    backend.expectOne('/api/auth/logout').flush(null, UNAUTHORIZED);
    await settle();
    backend.expectOne('/api/auth/refresh').flush(NEXT_TOKEN);
    await settle();
    const retry = backend.expectOne('/api/auth/logout');
    expect(retry.request.headers.get('Authorization')).toBe('Bearer second');
    retry.flush(null);
    await done;

    expect(session.isAuthenticated()).toBe(false);
  });

  it('stays signed in when the logout cannot reach the API', async () => {
    await signIn();

    const done = session.logout();
    backend.expectOne('/api/auth/logout').error(new ProgressEvent('error'));

    await expect(done).rejects.toBeDefined();
    expect(session.isAuthenticated()).toBe(true);
  });

  it('signs out when another tab signs out', async () => {
    await signIn();
    const otherTab = new BroadcastChannel('session');

    otherTab.postMessage('signed-out');

    await vi.waitFor(() => expect(session.isAuthenticated()).toBe(false));
    expect(navigate).toHaveBeenCalledWith(['/login']);
    otherTab.close();
  });

  describe('interceptor', () => {
    let http: HttpClient;

    beforeEach(async () => {
      http = TestBed.inject(HttpClient);
      await signIn();
    });

    it('sends the access token to the API only', async () => {
      const api = firstValueFrom(http.get('/api/items'));
      const external = firstValueFrom(http.get('https://example.test/items'));

      const apiRequest = backend.expectOne('/api/items');
      const externalRequest = backend.expectOne('https://example.test/items');
      expect(apiRequest.request.headers.get('Authorization')).toBe('Bearer first');
      expect(externalRequest.request.headers.has('Authorization')).toBe(false);
      apiRequest.flush({});
      externalRequest.flush({});
      await Promise.all([api, external]);
    });

    it('renews the session and repeats the call when the access token expired', async () => {
      const result = firstValueFrom(http.get('/api/items'));

      backend.expectOne('/api/items').flush(null, UNAUTHORIZED);
      backend.expectOne('/api/auth/refresh').flush(NEXT_TOKEN);
      await settle();
      const retry = backend.expectOne('/api/items');
      expect(retry.request.headers.get('Authorization')).toBe('Bearer second');
      retry.flush({ ok: true });

      await expect(result).resolves.toEqual({ ok: true });
    });

    it('repeats the call only once', async () => {
      const result = firstValueFrom(http.get('/api/items'));

      backend.expectOne('/api/items').flush(null, UNAUTHORIZED);
      backend.expectOne('/api/auth/refresh').flush(NEXT_TOKEN);
      await settle();
      backend.expectOne('/api/items').flush(null, UNAUTHORIZED);

      await expect(result).rejects.toMatchObject({ status: 401 });
    });

    it('fails the call and goes to the login when the renewal is refused', async () => {
      const result = firstValueFrom(http.get('/api/items'));

      backend.expectOne('/api/items').flush(null, UNAUTHORIZED);
      backend.expectOne('/api/auth/refresh').flush(null, UNAUTHORIZED);

      await expect(result).rejects.toMatchObject({ status: 401 });
      expect(navigate).toHaveBeenCalledWith(['/login'], expect.anything());
    });
  });
});
