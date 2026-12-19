import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { type ActivatedRouteSnapshot, provideRouter, Router, Routes, withComponentInputBinding, withHashLocation } from '@angular/router';
import { Api, ok } from './core/api';
import { Config } from './core/config';
import { newestOf } from './core/labels';
import { TokenBridge } from './core/token-bridge';

interface Leavable {
  canLeave(): boolean | Promise<boolean>;
}

const askBeforeLeaving = (screen: Leavable) => screen.canLeave();

/** The address of a material alone leads to its newest version in the given language, or in any other. */
async function newestVersion(route: ActivatedRouteSnapshot) {
  const router = inject(Router);
  const id = route.params['contentId'];
  const { versions } = await ok(inject(Api).get('/v1/materials/editorial/contents/{id}', { params: { path: { id } } }));
  const version = newestOf(versions, route.queryParams['language'] ?? 'pl') ?? versions[0];
  return version ? router.createUrlTree(['/materials', id, version.id]) : router.createUrlTree(['/materials']);
}

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'materials' },
  { path: 'materials', title: 'Materiały', loadComponent: () => import('./materials/material-list').then(m => m.MaterialList) },
  { path: 'materials/:contentId', canActivate: [newestVersion], children: [] },
  {
    path: 'materials/:contentId/compare',
    title: 'Porównanie wersji',
    loadComponent: () => import('./compare/version-compare').then(m => m.VersionCompare),
  },
  {
    path: 'materials/:contentId/:versionId',
    title: 'Edycja materiału',
    loadComponent: () => import('./materials/material-editor').then(m => m.MaterialEditor),
    canDeactivate: [askBeforeLeaving],
  },
  { path: 'courses', title: 'Kursy', loadComponent: () => import('./courses/course-list').then(m => m.CourseList) },
  {
    path: 'courses/:courseId/compare',
    title: 'Porównanie wersji',
    loadComponent: () => import('./compare/version-compare').then(m => m.VersionCompare),
  },
  {
    path: 'courses/:courseId/:versionId',
    title: 'Edycja kursu',
    loadComponent: () => import('./courses/course-editor').then(m => m.CourseEditor),
    canDeactivate: [askBeforeLeaving],
  },
  {
    path: 'media',
    title: 'Media',
    loadComponent: () => import('./media/media-screen').then(m => m.MediaScreen),
    canDeactivate: [askBeforeLeaving],
  },
  { path: 'dictionaries', pathMatch: 'full', redirectTo: 'dictionaries/tags' },
  {
    path: 'dictionaries/:kind',
    title: 'Słowniki',
    loadComponent: () => import('./dictionaries/dictionary-screen').then(m => m.DictionaryScreen),
    canDeactivate: [askBeforeLeaving],
  },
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
