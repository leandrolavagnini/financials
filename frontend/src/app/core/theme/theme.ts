import { DOCUMENT } from '@angular/common';
import { inject, Service, signal } from '@angular/core';

export type ThemePreference = 'light' | 'dark' | 'system';

const STORAGE_KEY = 'theme';

@Service()
export class Theme {
  private readonly root = inject(DOCUMENT).documentElement;
  private readonly current = signal<ThemePreference>(readPreference());

  readonly preference = this.current.asReadonly();

  constructor() {
    this.apply(this.current());
  }

  select(preference: ThemePreference): void {
    this.current.set(preference);
    this.apply(preference);

    if (preference === 'system') {
      localStorage.removeItem(STORAGE_KEY);
    } else {
      localStorage.setItem(STORAGE_KEY, preference);
    }
  }

  private apply(preference: ThemePreference): void {
    if (preference === 'system') {
      delete this.root.dataset['theme'];
    } else {
      this.root.dataset['theme'] = preference;
    }
  }
}

function readPreference(): ThemePreference {
  const stored = localStorage.getItem(STORAGE_KEY);
  return stored === 'light' || stored === 'dark' ? stored : 'system';
}
