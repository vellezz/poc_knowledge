import { Component, computed, inject, input, resource, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { CONTENT_TYPES, nameOf } from '../core/labels';
import { Permissions } from '../core/permissions';
import { Problem } from '../core/ui';
import { Usages, usagesOf } from '../core/usages';
import { type Gap, VersionBar } from '../core/version-bar';
import { type VersionCalls, VersionScreen } from '../core/version-screen';
import { WorkflowLog } from '../core/workflow-log';
import { ContentEditor } from '../editor/content-editor';
import { type MaterialForm, materialForm, materialInput, MaterialSettings } from './material-settings';

const TABS = [
  { id: 'material', label: 'Materiał' },
  { id: 'completion', label: 'Ukończenie' },
  { id: 'next', label: 'Co dalej' },
  { id: 'usage', label: 'Użycie' },
  { id: 'log', label: 'Historia' },
];

@Component({
  selector: 'app-material-editor',
  imports: [VersionBar, ContentEditor, MaterialSettings, Problem, WorkflowLog, Usages, RouterLink],
  template: `
    <app-problem [error]="version.error()" />
    @if (stored(); as current) {
      <app-version-bar
        back="/materials"
        [owner]="owner()"
        [kind]="type()"
        [title]="form()!.title"
        [version]="current"
        [versions]="versions()"
        [stale]="!!current.isStale"
        [editable]="draft()"
        [dirty]="dirty()"
        [busy]="busy()"
        [status]="status()"
        [missing]="missing()"
        (fill)="fill($event)"
        [preview]="preview()"
        (previewChange)="preview.set($event)"
        (discard)="discard()"
        (remove)="remove()"
        (titleChange)="patch({ title: $event })"
        (save)="save()"
        (act)="act($event)"
        (create)="create($event)"
      />
      <app-problem [error]="error()" [locatable]="true" (locate)="editor()?.showLine($event)">
        @if (conflict()) {
          <button type="button" (click)="reload()">Wczytaj aktualną wersję</button>
        }
      </app-problem>
      @if (sourceChange(); as change) {
        <p class="comment stale">
          Wersja {{ change.language }}, z której powstało to tłumaczenie, zmieniła się.
          <a [routerLink]="[home, owner(), 'compare']" [queryParams]="{ left: change.left, right: change.right, from: versionId() }">Zobacz, co się zmieniło</a>
          @if (draft()) {
            <button type="button" [disabled]="busy()" (click)="confirmTranslation()">Tłumaczenie jest aktualne</button>
          } @else {
            Popraw tekst w nowej wersji, a potem potwierdź w niej, że tłumaczenie jest aktualne.
          }
        </p>
      }
      @if (current.state === 'draft' && current.reviewComment) {
        <p class="comment"><strong>Komentarz recenzenta:</strong> {{ current.reviewComment }}</p>
      }
      <app-content-editor [body]="current" [editable]="draft() && !busy()" [language]="current.language" [owner]="{ contentId: contentId() }" [sources]="form()!.sources" [preview]="preview()" [title]="form()!.title" [summary]="form()!.summary" [tabs]="tabs" [(tab)]="tab">
        <app-material-settings [form]="form()!" [tab]="tab()" [language]="current.language" [disabled]="!draft() || busy()" [quizCodes]="quizCodes()" (formChange)="form.set($event)" />
        @if (tab() === 'usage') {
          <app-problem [error]="usage.error()" />
          <app-usages [uses]="uses()" [loading]="usage.isLoading()" empty="Materiał nie jest lekcją żadnego kursu i nie prowadzi do niego żaden odnośnik." />
        }
        @if (tab() === 'log') {
          <app-problem [error]="log.error()" />
          <app-workflow-log [entries]="log.hasValue() ? log.value().items : []" />
        }
      </app-content-editor>
    } @else if (version.isLoading()) {
      <p class="notice">Wczytywanie…</p>
    }
  `,
})
export class MaterialEditor extends VersionScreen<Schemas['VersionDetail'], MaterialForm> {
  readonly contentId = input.required<string>();

  private readonly api = inject(Api);
  private readonly permissions = inject(Permissions);
  protected readonly editor = viewChild(ContentEditor);

  protected readonly home = '/materials';
  protected owner = () => this.contentId();
  protected formOf = materialForm;
  protected canWrite = () => this.permissions.can('write');

  protected readonly tabs = TABS;
  protected readonly tab = signal('material');

  protected readonly version = resource({
    params: () => this.versionId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/versions/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly subject = resource({
    params: () => this.contentId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/contents/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly log = resource({
    params: () => (this.tab() === 'log' ? { id: this.versionId(), state: this.stored()?.state } : undefined),
    loader: ({ params: { id }, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/versions/{id}/workflow-log', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly usage = resource({
    params: () => (this.tab() === 'usage' ? this.contentId() : undefined),
    loader: async ({ params: code, abortSignal }) =>
      (await ok(this.api.get('/v1/materials/editorial/where-used', { params: { query: { kind: 'content', code } }, signal: abortSignal }))).items,
  });
  protected readonly uses = computed(() => (this.usage.hasValue() ? usagesOf(this.usage.value()) : []));

  protected readonly type = computed(() => (this.subject.hasValue() ? nameOf(CONTENT_TYPES, this.subject.value().type) : ''));
  protected readonly quizCodes = computed(() => [
    ...new Set([
      ...(this.editor()?.quizCodes() ?? []),
      ...(this.form()?.followUps ?? []).filter(item => item.kind === 'quiz' && item.code).map(item => item.code),
    ]),
  ]);

  /** The conditions of publication, as the service checks them, and a text to review. */
  protected readonly missing = computed<Gap[]>(() => {
    const form = this.form();
    const editor = this.editor();
    if (!form || !editor) return [];
    const gaps: Gap[] = [];
    if (!editor.refusal() && !editor.written().markdown.trim()) gaps.push({ text: 'Napisz treść', place: 'text' });
    if (!form.experiences.length) gaps.push({ text: 'Wybierz experience', place: 'material' });
    const quiz = form.requiredQuizCodes.some(code => this.quizCodes().includes(code)) || form.followUps.some(item => item.requiredForCompletion);
    if (form.completionPercent === null && !quiz) gaps.push({ text: 'Ustaw warunek ukończenia', place: 'completion' });
    return gaps;
  });

  protected fill(place: string): void {
    if (place === 'text') this.editor()?.focus();
    else this.tab.set(place);
  }

  protected readonly calls: VersionCalls<MaterialForm> = {
    save: (form, markdown, rowVersion) =>
      ok(
        this.api.put('/v1/materials/editorial/versions/{id}', {
          params: { ...this.place(), header: { 'If-Match': `"${rowVersion}"` } },
          body: materialInput(form, markdown, this.quizCodes()),
        }),
      ),
    transition: body => ok(this.api.post('/v1/materials/editorial/versions/{id}/transitions', { params: this.place(), body })),
    create: language =>
      ok(
        this.api.post('/v1/materials/editorial/contents/{id}/versions', {
          params: { path: { id: this.contentId() } },
          body: { language, fromVersionId: this.versionId() },
        }),
      ),
    confirmTranslation: () => ok(this.api.post('/v1/materials/editorial/versions/{id}/confirm-translation', { params: this.place() })),
    discard: () => ok(this.api.delete('/v1/materials/editorial/versions/{id}', { params: this.place() })),
    remove: () => ok(this.api.delete('/v1/materials/editorial/contents/{id}', { params: { path: { id: this.contentId() } } })),
  };

  private place = () => ({ path: { id: this.versionId() } });
}
