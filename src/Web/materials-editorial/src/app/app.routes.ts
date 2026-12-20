import { inject } from '@angular/core';
import { type ActivatedRouteSnapshot, Router, type Routes } from '@angular/router';
import { Api, ok } from './core/api';
import { newestOf } from './shared/labels';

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
  { path: 'materials', title: 'Materiały', loadComponent: () => import('./features/materials/material-list/material-list').then(m => m.MaterialList) },
  { path: 'materials/:contentId', canActivate: [newestVersion], children: [] },
  {
    path: 'materials/:contentId/compare',
    title: 'Porównanie wersji',
    loadComponent: () => import('./features/compare/version-compare/version-compare').then(m => m.VersionCompare),
  },
  {
    path: 'materials/:contentId/:versionId',
    title: 'Edycja materiału',
    loadComponent: () => import('./features/materials/material-editor/material-editor').then(m => m.MaterialEditor),
    canDeactivate: [askBeforeLeaving],
  },
  { path: 'courses', title: 'Kursy', loadComponent: () => import('./features/courses/course-list/course-list').then(m => m.CourseList) },
  {
    path: 'courses/:courseId/compare',
    title: 'Porównanie wersji',
    loadComponent: () => import('./features/compare/version-compare/version-compare').then(m => m.VersionCompare),
  },
  {
    path: 'courses/:courseId/:versionId',
    title: 'Edycja kursu',
    loadComponent: () => import('./features/courses/course-editor/course-editor').then(m => m.CourseEditor),
    canDeactivate: [askBeforeLeaving],
  },
  {
    path: 'media',
    title: 'Media',
    loadComponent: () => import('./features/media/media-screen/media-screen').then(m => m.MediaScreen),
    canDeactivate: [askBeforeLeaving],
  },
  { path: 'dictionaries', pathMatch: 'full', redirectTo: 'dictionaries/tags' },
  {
    path: 'dictionaries/:kind',
    title: 'Słowniki',
    loadComponent: () => import('./features/dictionaries/dictionary-screen/dictionary-screen').then(m => m.DictionaryScreen),
    canDeactivate: [askBeforeLeaving],
  },
  { path: '**', redirectTo: 'materials' },
];
