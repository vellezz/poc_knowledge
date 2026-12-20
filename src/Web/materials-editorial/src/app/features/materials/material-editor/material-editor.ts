import { ChangeDetectionStrategy, Component, computed, inject, input, resource, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../../../core/api';
import { type Gap, Gaps } from '../../../shared/gaps/gaps';
import { CONTENT_TYPES, nameOf } from '../../../shared/labels';
import { Problem } from '../../../shared/problem/problem';
import { Usages, usagesOf } from '../../../shared/usages/usages';
import { VersionBar } from '../../../shared/versions/version-bar/version-bar';
import { VersionHistory } from '../../../shared/versions/version-history/version-history';
import { type VersionCalls, VersionScreen } from '../../../shared/versions/version-screen';
import { ContentEditor } from '../../../shared/editor/content-editor/content-editor';
import type { SourceRef } from '../../../shared/editor/link-dialog/link-dialog';
import { type MaterialForm, materialForm, materialInput } from '../material-form';
import { MaterialSettings } from '../material-settings/material-settings';

@Component({
  selector: 'app-material-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [VersionBar, VersionHistory, ContentEditor, MaterialSettings, Gaps, Problem, Usages, RouterLink],
  templateUrl: './material-editor.html',
  styleUrl: './material-editor.scss',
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
