import { HttpClient, httpResource } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { form, FormField, maxLength, required } from '@angular/forms/signals';
import { MatButton } from '@angular/material/button';
import { MatError, MatFormField, MatLabel } from '@angular/material/form-field';
import { MatInput } from '@angular/material/input';
import { firstValueFrom, Observable } from 'rxjs';
import { describeFailure } from './failure';
import { Category } from './models';

const MESSAGES = { 409: 'Já existe uma categoria com esse nome.' };

@Component({
  selector: 'app-categories',
  imports: [FormField, MatButton, MatError, MatFormField, MatInput, MatLabel],
  templateUrl: './categories.html',
  styleUrl: './budget.scss',
})
export class Categories {
  private readonly http = inject(HttpClient);
  private readonly draft = signal({ name: '' });
  private readonly rename = signal({ name: '' });

  protected readonly categories = httpResource<Category[]>(() => '/api/categories');
  protected readonly renaming = signal('');
  protected readonly submitting = signal(false);
  protected readonly failure = signal('');
  protected readonly createForm = form(this.draft, (path) => {
    required(path.name, { message: 'Informe o nome.' });
    maxLength(path.name, 60, { message: 'O nome é longo demais.' });
  });
  protected readonly renameForm = form(this.rename, (path) => {
    required(path.name, { message: 'Informe o nome.' });
    maxLength(path.name, 60, { message: 'O nome é longo demais.' });
  });

  protected async create(event: Event): Promise<void> {
    event.preventDefault();
    this.createForm().markAsTouched();

    if (this.createForm().invalid()) {
      return;
    }

    if (await this.send(this.http.post('/api/categories', this.draft()))) {
      this.createForm().reset({ name: '' });
    }
  }

  protected startRename(category: Category): void {
    this.failure.set('');
    this.renameForm().reset({ name: category.name });
    this.renaming.set(category.id);
  }

  protected cancel(): void {
    this.renaming.set('');
  }

  protected async saveName(event: Event, category: Category): Promise<void> {
    event.preventDefault();
    this.renameForm().markAsTouched();

    if (this.renameForm().invalid()) {
      return;
    }

    if (await this.update(category, this.rename().name, category.isActive)) {
      this.renaming.set('');
    }
  }

  protected async toggle(category: Category): Promise<void> {
    await this.update(category, category.name, !category.isActive);
  }

  private update(category: Category, name: string, isActive: boolean): Promise<boolean> {
    return this.send(this.http.put(`/api/categories/${category.id}`, { name, isActive }));
  }

  private async send(request: Observable<unknown>): Promise<boolean> {
    if (this.submitting()) {
      return false;
    }

    this.submitting.set(true);
    this.failure.set('');

    try {
      await firstValueFrom(request);
      this.categories.reload();
      return true;
    } catch (error) {
      this.failure.set(describeFailure(error, MESSAGES));
      return false;
    } finally {
      this.submitting.set(false);
    }
  }
}
