import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, input, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ok } from '../../../core/api';
import { type Gap, Gaps } from '../../../shared/gaps/gaps';
import { CONTENT_TYPES, nameOf } from '../../../shared/labels';
import { PublishPlan } from '../../../shared/publish-plan/publish-plan';
import { remarksOf, ReviewTalk } from '../../../shared/review-talk/review-talk';
import { Problem } from '../../../shared/problem/problem';
import { Usages, usagesOf } from '../../../shared/usages/usages';
import { VersionBar } from '../../../shared/versions/version-bar/version-bar';
import { VersionHistory } from '../../../shared/versions/version-history/version-history';
import { type VersionCalls, VersionScreen } from '../../../shared/versions/version-screen';
import { ContentEditor } from '../../../shared/editor/content-editor/content-editor';
import type { SourceRef } from '../../../shared/editor/link-dialog/link-dialog';
import { type MaterialForm, materialForm, materialInput } from '../material-form';
import { MaterialSettings } from '../material-settings/material-settings';
import { contentsAddVersion, contentsDelete, versionsConfirmTranslation, versionsDiscard, versionsDuplicate, versionsSave, versionsTransition, type VersionDetail } from '../../../api/generated';
import { contentsGetResource, versionsGetResource, versionsWorkflowLogResource, whereUsedFindResource } from '../../../api/generated/@angular/common.gen';

@Component({
  selector: 'app-material-editor',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, PublishPlan, ReviewTalk, VersionBar, VersionHistory, ContentEditor, MaterialSettings, Gaps, Problem, Usages, RouterLink],
  templateUrl: './material-editor.html',
  styleUrl: './material-editor.scss',
})
export class MaterialEditor extends VersionScreen<VersionDetail, MaterialForm> {
  readonly contentId = input.required<string>();
  protected readonly editor = viewChild(ContentEditor);

  protected readonly home = '/materials';
  protected owner = () => this.contentId();
  protected formOf = materialForm;

  protected readonly version = versionsGetResource(() => ({ path: { id: this.versionId() } }));
  protected readonly subject = contentsGetResource(() => ({ path: { id: this.contentId() } }));
  /** Read with the version, and again after every change of the state. */
  protected readonly log = versionsWorkflowLogResource(() => (this.stored()?.state ? { path: { id: this.versionId() } } : undefined));
  protected readonly remarks = computed(() => (this.log.hasValue() ? remarksOf(this.versionId(), this.log.value().items) : null));
  protected readonly askingUsage = signal(false);
  protected readonly usage = whereUsedFindResource(() => (this.askingUsage() ? { query: { kind: 'content', code: this.contentId() } } : undefined));
  protected readonly uses = computed(() => (this.usage.hasValue() ? usagesOf(this.usage.value().items) : []));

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
        versionsSave({
          ...this.place(), headers: { 'If-Match': `"${rowVersion}"` },
          body: materialInput(form, markdown, this.quizCodes()),
        }),
      ),
    transition: body => ok(versionsTransition({ ...this.place(), body })),
    create: language =>
      ok(
        contentsAddVersion({
          path: { id: this.contentId() },
          body: { language, fromVersionId: this.versionId() },
        }),
      ),
    confirmTranslation: () => ok(versionsConfirmTranslation(this.place())),
    discard: () => ok(versionsDiscard(this.place())),
    remove: () => ok(contentsDelete({ path: { id: this.contentId() } })),
    duplicate: async () => {
      const { contentId, versionId } = await ok(versionsDuplicate(this.place()));
      return { owner: contentId, versionId };
    },
  };

  private place = () => ({ path: { id: this.versionId() } });
}
