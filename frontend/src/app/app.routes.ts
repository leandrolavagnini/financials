import { Routes } from '@angular/router';
import { APP_NAME } from './app-info';
import { authGuard, guestGuard } from './core/auth/auth-guards';

export const routes: Routes = [
  {
    path: 'login',
    title: `Entrar - ${APP_NAME}`,
    canActivate: [guestGuard],
    loadComponent: () => import('./features/login/login').then((m) => m.Login),
  },
  {
    path: 'register',
    title: `Criar conta - ${APP_NAME}`,
    canActivate: [guestGuard],
    loadComponent: () => import('./features/register/register').then((m) => m.Register),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then((m) => m.Shell),
    children: [
      {
        path: 'summary',
        title: `Resumo - ${APP_NAME}`,
        loadComponent: () => import('./features/summary/summary').then((m) => m.Summary),
      },
      {
        path: 'expenses',
        title: `Despesas - ${APP_NAME}`,
        loadComponent: () => import('./features/expenses/expenses').then((m) => m.Expenses),
      },
      {
        path: 'expenses/import',
        title: `Importar - ${APP_NAME}`,
        loadComponent: () =>
          import('./features/import/statement-import').then((m) => m.StatementImport),
      },
      {
        path: 'budget',
        title: `Orçamento - ${APP_NAME}`,
        loadComponent: () => import('./features/budget/budget').then((m) => m.Budget),
      },
      {
        path: 'ai',
        title: `IA - ${APP_NAME}`,
        loadComponent: () => import('./features/ai/ai-settings').then((m) => m.AiSettings),
      },
      {
        path: 'group',
        title: `Grupo - ${APP_NAME}`,
        loadComponent: () => import('./features/group/group').then((m) => m.Group),
      },
      {
        path: '',
        title: `Início - ${APP_NAME}`,
        loadComponent: () => import('./features/home/home').then((m) => m.Home),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
