import { Component, computed, inject, input, resource, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { type Gap, Gaps } from '../core/gaps';
import { CONTENT_TYPES, nameOf } from '../core/labels';
import { Problem } from '../core/ui';
import { Usages, usagesOf } from '../core/usages';
import { VersionBar } from '../core/version-bar';
import { VersionHistory } from '../core/version-history';
import { type VersionCalls, VersionScreen } from '../core/version-screen';
import { ContentEditor } from '../editor/content-editor';
import type { SourceRef } from '../editor/link-dialog';
import { type MaterialForm, materialForm, materialInput, MaterialSettings } from './material-settings';

@Component({
  selector: 'app-material-editor',
  imports: [VersionBar, VersionHistory, ContentEditor, MaterialSettings, Gaps, Problem, Usages, RouterLink],
  template: `
    <app-problem [error]="version.error()" />
    @if (stored(); as current) {
      <app-version-bar
        back="/materials"
        [owner]="owner()"
        [title]="form()!.title"
        [version]="current"
        [versions]="versions()"
        [readers]="readers()"
        [editable]="draft()"
        [dirty]="dirty()"
        [busy]="busy()"
        [status]="status()"
        [saveFailed]="saveFailed()"
        [missing]="missingCount()"
        (incomplete)="showGaps()"
        (history)="history.open()"
        (discard)="discard()"
        (remove)="remove()"
        (save)="save()"
        (act)="act($event)"
        (create)="create($event)"
      />
      <app-version-history #history [home]="home" [owner]="owner()" [version]="current" [versions]="versions()" [entries]="log.hasValue() ? log.value().items : []" [error]="log.error()" (looking)="looking.set($event)" />
      <app-problem [error]="error()" [locatable]="true" (locate)="editor()?.showLine($event)">
        @if (conflict()) {
          <button type="button" (click)="reload()">Wczytaj aktualną wersję</button>
        }
      </app-problem>
      @if (sourceChange(); as change) {
        <p class="comment stale" [hidden]="layout.previewing()">
          Tekst, z którego powstało to tłumaczenie, zmienił się ({{ change.language }}).
          <a [routerLink]="[home, owner(), 'compare']" [queryParams]="{ left: change.left, right: change.right, from: versionId() }">Zobacz, co się zmieniło</a>
          @if (draft()) {
            <button type="button" [disabled]="busy()" (click)="confirmTranslation()">Tłumaczenie jest aktualne</button>
          }
        </p>
      }
      @if (current.state === 'draft' && current.reviewComment) {
        <p class="comment" [hidden]="layout.previewing()"><strong>Uwagi ze sprawdzenia:</strong> {{ current.reviewComment }}</p>
      }
      <app-content-editor [body]="current" [editable]="draft() && !busy()" [title]="form()!.title" [topic]="topic()" [meta]="meta()" [look]="look()" [language]="current.language" [owner]="{ contentId: contentId() }" [sources]="form()!.sources" (titleChange)="patch({ title: $event })" (newSource)="addSource($event)">
        @if (layout.previewing() && buttons().length) {
          <div under class="buttons">
            @for (label of buttons(); track $index) {
              <span>{{ label }}</span>
            }
          </div>
        }
        <app-gaps [gaps]="gaps()" />
        <app-material-settings [form]="form()!" [language]="current.language" [disabled]="!draft() || busy()" [quizCodes]="quizCodes()" (formChange)="form.set($event)" />
        <details #used (toggle)="askingUsage.set(used.open)">
          <summary>Gdzie jest użyty</summary>
          <div>
            <app-problem [error]="usage.error()" />
            <app-usages [uses]="uses()" [loading]="usage.isLoading()" empty="Nie ma go w żadnym kursie i nie prowadzi do niego żaden link." />
          </div>
        </details>
      </app-content-editor>
    } @else if (version.isLoading()) {
      <p class="notice">Wczytywanie…</p>
    }
  `,
})
export class MaterialEditor extends VersionScreen<Schemas['VersionDetail'], MaterialForm> {
  readonly contentId = input.required<string>();

  private readonly api = inject(Api);
  protected readonly editor = viewChild(ContentEditor);

  protected readonly home = '/materials';
  protected owner = () => this.contentId();
  protected formOf = materialForm;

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
    params: () => (this.looking() ? { id: this.versionId(), state: this.stored()?.state } : undefined),
    loader: ({ params: { id }, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/versions/{id}/workflow-log', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly askingUsage = signal(false);
  protected readonly usage = resource({
    params: () => (this.askingUsage() ? this.contentId() : undefined),
    loader: async ({ params: code, abortSignal }) =>
      (await ok(this.api.get('/v1/materials/editorial/where-used', { params: { query: { kind: 'content', code } }, signal: abortSignal }))).items,
  });
  protected readonly uses = computed(() => (this.usage.hasValue() ? usagesOf(this.usage.value()) : []));

  protected readonly meta = computed(() => {
    const type = this.subject.hasValue() ? nameOf(CONTENT_TYPES, this.subject.value().type) : '';
    const { durationSec } = this.form() ?? {};
    return [type, durationSec && `${Math.max(1, Math.round(durationSec / 60))} min`].filter(Boolean).join(', ');
  });
  protected readonly buttons = computed(() => (this.form()?.followUps ?? []).map(({ label }) => label || 'Przycisk bez napisu'));
  protected readonly quizCodes = computed(() => [
    ...new Set([
      ...(this.editor()?.quizCodes() ?? []),
      ...(this.form()?.followUps ?? []).filter(item => item.kind === 'quiz' && item.code).map(item => item.code),
    ]),
  ]);

  /** The conditions of publication, as the service checks them, and a text to check. */
  protected readonly missing = computed<Gap[]>(() => {
    const form = this.form();
    const editor = this.editor();
    if (!form || !editor) return [];
    const gaps = this.textGaps();
    if (!editor.refusal()) gaps.push({ text: 'Napisz tekst', go: () => editor.focus(), done: !!editor.written().markdown.trim() });
    const quiz = form.requiredQuizCodes.some(code => this.quizCodes().includes(code)) || form.followUps.some(item => item.requiredForCompletion);
    gaps.push({ text: 'Zaznacz, kiedy materiał jest przeczytany', go: () => editor.showSetting('completion'), done: form.completionPercent !== null || quiz });
    return gaps;
  });

  protected addSource({ code, text }: SourceRef): void {
    this.patch({ sources: [...this.form()!.sources, { code, text, url: '', doi: '' }] });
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
