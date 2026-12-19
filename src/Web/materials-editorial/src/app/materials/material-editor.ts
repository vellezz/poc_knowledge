import { Component, computed, inject, input, linkedSignal, resource, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { Api, ok } from '../core/api';
import { ApiError } from '../core/api-error';
import { CONTENT_TYPES, nameOf } from '../core/labels';
import { Ask, Problem } from '../core/ui';
import { type Transition, VersionBar } from '../core/version-bar';
import { WorkflowLog } from '../core/workflow-log';
import { ContentEditor } from '../editor/content-editor';
import { type MaterialForm, materialForm, materialInput, MaterialSettings } from './material-settings';

const TABS = [
  { id: 'material', label: 'Materiał' },
  { id: 'completion', label: 'Ukończenie' },
  { id: 'next', label: 'Co dalej' },
  { id: 'log', label: 'Historia' },
];

@Component({
  selector: 'app-material-editor',
  imports: [VersionBar, ContentEditor, MaterialSettings, Problem, WorkflowLog],
  host: { class: 'editor-screen', '(window:beforeunload)': 'warn($event)', '(keydown.control.s)': '$event.preventDefault(); saveDraft()' },
  template: `
    <app-problem [error]="version.error()" />
    @if (stored(); as current) {
      <app-version-bar
        back="/materials"
        [owner]="contentId()"
        [kind]="type()"
        [title]="form()!.title"
        [version]="current"
        [versions]="versions()"
        [stale]="!!current.isStale"
        [editable]="draft()"
        [dirty]="dirty()"
        [busy]="busy()"
        [status]="status()"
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
      @if (current.state === 'draft' && current.reviewComment) {
        <p class="comment"><strong>Komentarz recenzenta:</strong> {{ current.reviewComment }}</p>
      }
      <app-content-editor [body]="current" [editable]="draft() && !busy()" [language]="current.language" [owner]="{ contentId: contentId() }" [sources]="form()!.sources" [tabs]="tabs" [(tab)]="tab">
        <app-material-settings [form]="form()!" [tab]="tab()" [language]="current.language" [disabled]="!draft() || busy()" [quizCodes]="quizCodes()" (formChange)="form.set($event)" />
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
export class MaterialEditor {
  readonly contentId = input.required<string>();
  readonly versionId = input.required<string>();

  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly ask = inject(Ask);
  protected readonly editor = viewChild(ContentEditor);

  protected readonly tabs = TABS;
  protected readonly tab = signal('material');

  protected readonly version = resource({
    params: () => this.versionId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/versions/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly content = resource({
    params: () => this.contentId(),
    loader: ({ params: id, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/contents/{id}', { params: { path: { id } }, signal: abortSignal })),
  });
  protected readonly log = resource({
    params: () => (this.tab() === 'log' ? { id: this.versionId(), state: this.stored()?.state } : undefined),
    loader: ({ params: { id }, abortSignal }) =>
      ok(this.api.get('/v1/materials/editorial/versions/{id}/workflow-log', { params: { path: { id } }, signal: abortSignal })),
  });

  protected readonly stored = computed(() => (this.version.hasValue() ? this.version.value() : undefined));
  protected readonly versions = computed(() => (this.content.hasValue() ? this.content.value().versions : []));
  protected readonly type = computed(() => (this.content.hasValue() ? nameOf(CONTENT_TYPES, this.content.value().type) : ''));

  private readonly storedForm = linkedSignal<MaterialForm | undefined>(() => (this.stored() ? materialForm(this.stored()!) : undefined));
  protected readonly form = linkedSignal<MaterialForm | undefined>(() => (this.stored() ? materialForm(this.stored()!) : undefined));
  private readonly rowVersion = linkedSignal(() => this.stored()?.rowVersion ?? '');

  protected readonly busy = signal(false);
  protected readonly error = linkedSignal<unknown, unknown>({ source: this.versionId, computation: () => null });
  protected readonly conflict = computed(() => this.error() instanceof ApiError && (this.error() as ApiError).code === 'concurrency_conflict');
  private readonly savedAt = linkedSignal<string, string>({ source: this.versionId, computation: () => '' });

  protected readonly draft = computed(() => this.stored()?.state === 'draft' && !this.editor()?.refusal());
  protected readonly dirty = computed(
    () => this.draft() && (!!this.editor()?.changed() || JSON.stringify(this.form()) !== JSON.stringify(this.storedForm())),
  );
  protected readonly status = computed(() => {
    if (this.busy()) return 'Zapisywanie…';
    if (this.dirty()) return 'Niezapisane zmiany';
    return this.savedAt() && `Zapisano ${this.savedAt()}`;
  });
  protected readonly quizCodes = computed(() => [
    ...new Set([
      ...(this.editor()?.quizCodes() ?? []),
      ...(this.form()?.followUps ?? []).filter(item => item.kind === 'quiz' && item.code).map(item => item.code),
    ]),
  ]);

  protected patch(change: Partial<MaterialForm>): void {
    this.form.update(form => form && { ...form, ...change });
  }

  protected saveDraft(): void {
    if (this.dirty() && !this.busy()) void this.save();
  }

  /** Sends the draft; the text stays on the page whatever the answer is. */
  protected async save(): Promise<boolean> {
    const editor = this.editor();
    const form = this.form();
    if (!editor || !form) return false;
    const { markdown } = editor.written();
    return this.run(async () => {
      const saved = await ok(
        this.api.put('/v1/materials/editorial/versions/{id}', {
          params: { path: { id: this.versionId() }, header: { 'If-Match': `"${this.rowVersion()}"` } },
          body: materialInput(form, markdown, this.quizCodes()),
        }),
      );
      this.rowVersion.set(saved.rowVersion);
      this.storedForm.set(form);
      editor.markStored(markdown);
      this.savedAt.set(new Date().toLocaleTimeString('pl', { hour: '2-digit', minute: '2-digit' }));
      this.content.reload(); // the title in the list of versions
    });
  }

  protected async act({ action, comment }: Transition): Promise<void> {
    if (this.dirty() && !(await this.save())) return;
    await this.run(async () => {
      await ok(
        this.api.post('/v1/materials/editorial/versions/{id}/transitions', {
          params: { path: { id: this.versionId() } },
          body: { action, comment: comment || undefined },
        }),
      );
      this.version.reload();
      this.content.reload();
    });
  }

  protected async create(language: string): Promise<void> {
    if (this.dirty() && !(await this.save())) return;
    await this.run(async () => {
      const created = await ok(
        this.api.post('/v1/materials/editorial/contents/{id}/versions', {
          params: { path: { id: this.contentId() } },
          body: { language, fromVersionId: this.versionId() },
        }),
      );
      this.content.reload();
      await this.router.navigate(['/materials', this.contentId(), created.id]);
    });
  }

  protected async reload(): Promise<void> {
    const answer = await this.ask.ask({
      title: 'Wczytać aktualną wersję?',
      text: 'Twoje niezapisane zmiany przepadną. Skopiuj wcześniej to, co chcesz zachować.',
      action: 'Wczytaj',
      danger: true,
    });
    if (answer === null) return;
    this.error.set(null);
    this.version.reload();
  }

  async canLeave(): Promise<boolean> {
    if (!this.dirty()) return true;
    const answer = await this.ask.ask({ title: 'Wyjść bez zapisania?', text: 'Niezapisane zmiany przepadną.', action: 'Wyjdź', danger: true });
    return answer !== null;
  }

  protected warn(event: Event): void {
    if (this.dirty()) event.preventDefault();
  }

  private async run(work: () => Promise<void>): Promise<boolean> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await work();
      return true;
    } catch (error) {
      this.error.set(error);
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
