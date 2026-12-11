import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { AuthService } from './core/auth.service';
import { authGuard, citizenGuard, guestGuard, staffGuard } from './core/guards';
import { Shell } from './layout/shell';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [guestGuard],
    title: 'Sign in · CivicAssist',
    loadComponent: () => import('./features/auth/login').then((m) => m.Login),
  },
  {
    path: '',
    component: Shell,
    canActivate: [authGuard],
    children: [
      { path: '', pathMatch: 'full', redirectTo: () => inject(AuthService).homeUrl() },
      {
        path: 'dashboard',
        canActivate: [staffGuard],
        title: 'Dashboard · CivicAssist',
        loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard),
      },
      {
        path: 'requests',
        title: 'Requests · CivicAssist',
        loadComponent: () => import('./features/requests/request-list').then((m) => m.RequestList),
      },
      {
        path: 'requests/new',
        canActivate: [citizenGuard],
        title: 'New request · CivicAssist',
        loadComponent: () => import('./features/requests/request-form').then((m) => m.RequestForm),
      },
      {
        path: 'assistant',
        title: 'Assistant · CivicAssist',
        loadComponent: () => import('./features/assistant/assistant').then((m) => m.Assistant),
      },
      {
        path: 'documents',
        canActivate: [staffGuard],
        title: 'Documents · CivicAssist',
        loadComponent: () => import('./features/documents/documents').then((m) => m.Documents),
      },
      {
        path: 'requests/:id',
        title: 'Request · CivicAssist',
        loadComponent: () => import('./features/requests/request-detail').then((m) => m.RequestDetail),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
