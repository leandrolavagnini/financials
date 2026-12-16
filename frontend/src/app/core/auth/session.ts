import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Service, signal } from '@angular/core';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';

export interface AccessTokenResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
}

const LOCK_NAME = 'session';
const CHANNEL_NAME = 'session';
const SIGNED_OUT = 'signed-out';
const REQUEST_TIMEOUT = 15_000;

@Service()
export class Session {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly token = signal<string | null>(null);
  private readonly channel =
    typeof BroadcastChannel === 'undefined' ? null : new BroadcastChannel(CHANNEL_NAME);
  private pendingRefresh: Promise<boolean> | null = null;

  readonly accessToken = this.token.asReadonly();
  readonly isAuthenticated = computed(() => this.token() !== null);

  constructor() {
    this.channel?.addEventListener('message', (event: MessageEvent) => {
      if (event.data === SIGNED_OUT) {
        this.token.set(null);
        void this.router.navigate(['/login']);
      }
    });
    inject(DestroyRef).onDestroy(() => this.channel?.close());
  }

  async login(email: string, password: string): Promise<void> {
    const response = await firstValueFrom(
      this.http.post<AccessTokenResponse>(
        '/api/auth/login',
        { email, password },
        { timeout: REQUEST_TIMEOUT },
      ),
    );
    this.token.set(response.accessToken);
  }

  async register(email: string, password: string): Promise<void> {
    await firstValueFrom(
      this.http.post('/api/auth/register', { email, password }, { timeout: REQUEST_TIMEOUT }),
    );
  }

  async restore(): Promise<void> {
    await this.refresh().catch(() => false);
  }

  refresh(): Promise<boolean> {
    this.pendingRefresh ??= this.exclusively(() => this.requestRefresh()).finally(() => {
      this.pendingRefresh = null;
    });
    return this.pendingRefresh;
  }

  async logout(): Promise<void> {
    await this.exclusively(async () => {
      try {
        await this.requestLogout();
      } catch (error) {
        if (!isUnauthorized(error)) {
          throw error;
        }
        if (await this.requestRefresh()) {
          await this.requestLogout();
        }
      }
    });
    this.token.set(null);
    this.channel?.postMessage(SIGNED_OUT);
    await this.router.navigate(['/login']);
  }

  private async requestRefresh(): Promise<boolean> {
    try {
      const response = await firstValueFrom(
        this.http.post<AccessTokenResponse>('/api/auth/refresh', null, {
          timeout: REQUEST_TIMEOUT,
        }),
      );
      this.token.set(response.accessToken);
      return true;
    } catch (error) {
      if (!isUnauthorized(error)) {
        throw error;
      }
      this.expire();
      return false;
    }
  }

  private async requestLogout(): Promise<void> {
    await firstValueFrom(
      this.http.post('/api/auth/logout', null, { timeout: REQUEST_TIMEOUT }),
    );
  }

  private expire(): void {
    if (this.token() === null) {
      return;
    }
    this.token.set(null);
    void this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
  }

  private exclusively<T>(task: () => Promise<T>): Promise<T> {
    return navigator.locks ? (navigator.locks.request(LOCK_NAME, task) as Promise<T>) : task();
  }
}

function isUnauthorized(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 401;
}
