import { Component, computed, inject } from '@angular/core';
import { MatIconButton } from '@angular/material/button';
import { MatMenu, MatMenuItem, MatMenuTrigger } from '@angular/material/menu';
import { MatTooltip } from '@angular/material/tooltip';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faCheck, faCircleHalfStroke, faMoon, faSun } from '@fortawesome/free-solid-svg-icons';
import { Theme, ThemePreference } from './theme';

@Component({
  selector: 'app-theme-selector',
  imports: [FaIconComponent, MatIconButton, MatMenu, MatMenuItem, MatMenuTrigger, MatTooltip],
  templateUrl: './theme-selector.html',
  styleUrl: './theme-selector.scss',
})
export class ThemeSelector {
  protected readonly theme = inject(Theme);
  protected readonly checkIcon = faCheck;
  protected readonly options = [
    { value: 'light', label: 'Claro', icon: faSun },
    { value: 'dark', label: 'Escuro', icon: faMoon },
    { value: 'system', label: 'Do sistema', icon: faCircleHalfStroke },
  ] as const;
  protected readonly selected = computed(
    () => this.options.find((option) => option.value === this.theme.preference())!,
  );

  protected select(preference: ThemePreference): void {
    this.theme.select(preference);
  }
}
