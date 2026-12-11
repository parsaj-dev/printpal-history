import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    title: 'Overview · PrintPal History',
    loadComponent: () => import('./pages/overview').then((m) => m.Overview),
  },
  {
    path: 'labels',
    title: 'Labels · PrintPal History',
    loadComponent: () => import('./pages/labels').then((m) => m.Labels),
  },
  {
    path: 'labels/:id',
    title: 'Label · PrintPal History',
    loadComponent: () => import('./pages/label-detail').then((m) => m.LabelDetail),
  },
  {
    path: 'jobs',
    title: 'Jobs · PrintPal History',
    loadComponent: () => import('./pages/jobs').then((m) => m.Jobs),
  },
  {
    path: 'jobs/:id',
    title: 'Job · PrintPal History',
    loadComponent: () => import('./pages/job-detail').then((m) => m.JobDetailPage),
  },
  {
    path: 'printers',
    title: 'Printers · PrintPal History',
    loadComponent: () => import('./pages/printers').then((m) => m.Printers),
  },
  {
    path: '**',
    title: 'Not found · PrintPal History',
    loadComponent: () => import('./pages/not-found').then((m) => m.NotFound),
  },
];
