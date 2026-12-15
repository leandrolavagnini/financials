import { TestBed } from '@angular/core/testing';
import { Theme } from './theme';

describe('Theme', () => {
  const root = document.documentElement;

  beforeEach(() => {
    localStorage.clear();
    delete root.dataset['theme'];
  });

  it('follows the system when nothing was chosen', () => {
    expect(TestBed.inject(Theme).preference()).toBe('system');
    expect(root.dataset['theme']).toBeUndefined();
  });

  it('applies and remembers a choice', () => {
    TestBed.inject(Theme).select('dark');

    expect(root.dataset['theme']).toBe('dark');
    expect(localStorage.getItem('theme')).toBe('dark');
  });

  it('starts from the remembered choice', () => {
    localStorage.setItem('theme', 'light');

    expect(TestBed.inject(Theme).preference()).toBe('light');
    expect(root.dataset['theme']).toBe('light');
  });

  it('forgets the choice when going back to the system', () => {
    const theme = TestBed.inject(Theme);
    theme.select('dark');

    theme.select('system');

    expect(root.dataset['theme']).toBeUndefined();
    expect(localStorage.getItem('theme')).toBeNull();
  });
});
