import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, Routes, withComponentInputBinding, withHashLocation } from '@angular/router';
import { Config } from './core/config';
import { TokenBridge } from './core/token-bridge';

interface Leavable {
  canLeave(): boolean | Promise<boolean>;
}

const askBeforeLeaving = (screen: Leavable) => screen.canLeave();

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'materials' },
  { path: 'materials', title: 'Materiały', loadComponent: () => import('./materials/material-list').then(m => m.MaterialList) },
  {
    path: 'materials/:contentId/:versionId',
    title: 'Edycja materiału',
    loadComponent: () => import('./materials/material-editor').then(m => m.MaterialEditor),
    canDeactivate: [askBeforeLeaving],
  },
  { path: 'courses', title: 'Kursy', loadComponent: () => import('./courses/course-list').then(m => m.CourseList) },
  {
    path: 'courses/:courseId/:versionId',
    title: 'Edycja kursu',
    loadComponent: () => import('./courses/course-editor').then(m => m.CourseEditor),
    canDeactivate: [askBeforeLeaving],
  },
  { path: 'media', title: 'Media', loadComponent: () => import('./media/media-screen').then(m => m.MediaScreen) },
  { path: '**', redirectTo: 'materials' },
];

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // The address of the panel is inside the frame, so the server never sees it: a hash needs no rewriting rules.
    provideRouter(routes, withHashLocation(), withComponentInputBinding()),
    provideAppInitializer(async () => {
      const config = inject(Config);
      const bridge = inject(TokenBridge);
      await config.load();
      bridge.start();
    }),
  ],
};
