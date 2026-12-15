import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { authGuard, guestGuard } from './auth-guards';
import { Session } from './session';

@Component({ template: '' })
class Page {}

describe('session guards', () => {
  const authenticated = signal(false);

  beforeEach(() => {
    authenticated.set(false);
    TestBed.configureTestingModule({
      providers: [
        { provide: Session, useValue: { isAuthenticated: authenticated } },
        provideRouter([
          { path: 'login', component: Page, canActivate: [guestGuard] },
          { path: 'private', component: Page, canActivate: [authGuard] },
          { path: '', component: Page },
        ]),
      ],
    });
  });

  async function open(url: string): Promise<string> {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    return TestBed.inject(Router).url;
  }

  it('sends a visitor to the login, remembering the page', async () => {
    await expect(open('/private')).resolves.toBe('/login?returnUrl=%2Fprivate');
  });

  it('lets a signed in person open a protected page', async () => {
    authenticated.set(true);

    await expect(open('/private')).resolves.toBe('/private');
  });

  it('sends a signed in person from the login to the home page', async () => {
    authenticated.set(true);

    await expect(open('/login')).resolves.toBe('/');
  });
});
