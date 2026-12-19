import { computed, Directive, effect, inject, input, linkedSignal, type ResourceRef, signal } from '@angular/core';
import { Router } from '@angular/router';
import type { ContentEditor } from '../editor/content-editor';
import { ApiError } from './api-error';
import type { VersionLike } from './labels';
import { Ask } from './ui';
import type { Transition } from './version-bar';

const AUTOSAVE_MS = 20_000;

interface StoredVersion {
  state: string;
  rowVersion: string;
  isStale?: boolean;
  sourceVersionId?: string | null;
}

/** The calls of one kind of versions: of a material or of a course. */
export interface VersionCalls<F> {
  save(form: F, markdown: string, rowVersion: string): Promise<{ rowVersion: string }>;
  transition(body: { action: string; comment?: string }): Promise<unknown>;
  create(language: string): Promise<{ id: string }>;
  confirmTranslation(): Promise<unknown>;
  discard(): Promise<unknown>;
  remove(): Promise<unknown>;
}

/** What the screens of a material and of a course share: the form, saving, the workflow and leaving. */
@Directive({
  host: { class: 'editor-screen', '(window:beforeunload)': 'warn($event)', '(keydown.control.s)': '$event.preventDefault(); saveDraft()' },
})
export abstract class VersionScreen<V extends StoredVersion, F extends { title: string }> {
  readonly versionId = input.required<string>();

  protected readonly router = inject(Router);
  protected readonly ask = inject(Ask);

  protected abstract readonly home: string;
  protected abstract readonly calls: VersionCalls<F>;
  protected abstract readonly version: ResourceRef<V | undefined>;
  protected abstract readonly subject: ResourceRef<{ versions: VersionLike[] } | undefined>;
  protected abstract owner(): string;
  protected abstract editor(): ContentEditor | undefined;
  protected abstract formOf(version: V): F;

  protected readonly stored = computed(() => (this.version.hasValue() ? this.version.value() : undefined));
  protected readonly versions = computed(() => (this.subject.hasValue() ? this.subject.value()!.versions : []));

  private readonly storedForm = linkedSignal<F | undefined>(() => (this.stored() ? this.formOf(this.stored()!) : undefined));
  protected readonly form = linkedSignal<F | undefined>(() => (this.stored() ? this.formOf(this.stored()!) : undefined));
  private readonly rowVersion = linkedSignal(() => this.stored()?.rowVersion ?? '');

  protected readonly busy = signal(false);
  protected readonly preview = signal(false);
  protected readonly error = linkedSignal<unknown, unknown>({ source: this.versionId, computation: () => null });
  protected readonly conflict = computed(() => this.error() instanceof ApiError && (this.error() as ApiError).code === 'concurrency_conflict');
  private readonly savedAt = linkedSignal<string, string>({ source: this.versionId, computation: () => '' });
  private readonly autosaveFailed = linkedSignal<string, boolean>({ source: this.versionId, computation: () => false });
  private autosaving: Promise<void> | null = null;

  protected readonly draft = computed(() => this.stored()?.state === 'draft' && this.canWrite() && !this.editor()?.refusal());
  protected readonly dirty = computed(
    () => this.draft() && (!!this.editor()?.changed() || JSON.stringify(this.form()) !== JSON.stringify(this.storedForm())),
  );
  protected readonly status = computed(() => {
    if (this.busy()) return 'Zapisywanie…';
    if (this.dirty()) return this.autosaveFailed() ? 'Autozapis się nie udał. Kliknij „Zapisz”, aby zobaczyć powód.' : 'Niezapisane zmiany';
    return this.savedAt() && `Zapisano ${this.savedAt()}`;
  });

  /** For a translation: the version it came from and the one that is in force now. */
  protected readonly sourceChange = computed(() => {
    const version = this.stored();
    const source = this.versions().find(({ id }) => id === version?.sourceVersionId);
    if (!version?.isStale || !source) return null;
    const current = this.versions()
      .filter(({ language, state }) => language === source.language && ['published', 'withdrawn'].includes(state))
      .reduce((newest, other) => ((other.versionNo ?? 0) > (newest.versionNo ?? 0) ? other : newest), source);
    return { left: source.id, right: current.id, language: source.language.toUpperCase() };
  });

  constructor() {
    // A draft is saved on its own some time after the last change; typing goes on in the meantime.
    effect(onCleanup => {
      if (!this.dirty() || this.busy()) return;
      this.form();
      this.editor()?.written();
      const timer = setTimeout(() => this.autosave(), AUTOSAVE_MS);
      onCleanup(() => clearTimeout(timer));
    });
  }

  protected abstract canWrite(): boolean;

  protected patch(change: Partial<F>): void {
    this.form.update(form => form && { ...form, ...change });
  }

  protected saveDraft(): void {
    if (this.dirty() && !this.busy()) void this.save();
  }

  /** Sends the draft; the text stays on the page whatever the answer is. */
  protected async save(): Promise<boolean> {
    await this.autosaving;
    return !this.dirty() || this.run(() => this.write());
  }

  private autosave(): void {
    if (this.autosaving || this.busy()) return;
    this.autosaving = this.write()
      .then(() => this.autosaveFailed.set(false), () => this.autosaveFailed.set(true))
      .finally(() => (this.autosaving = null));
  }

  private async write(): Promise<void> {
    const editor = this.editor();
    const form = this.form();
    const id = this.versionId();
    if (!editor || !form) return;
    const { markdown } = editor.written();
    const saved = await this.calls.save(form, markdown, this.rowVersion());
    if (id !== this.versionId()) return;
    this.rowVersion.set(saved.rowVersion);
    this.storedForm.set(form);
    editor.markStored(markdown);
    this.autosaveFailed.set(false);
    this.savedAt.set(new Date().toLocaleTimeString('pl', { hour: '2-digit', minute: '2-digit' }));
    this.subject.reload(); // the title in the list of versions
  }

  protected act({ action, comment }: Transition): Promise<void> {
    return this.afterSaving(async () => {
      await this.calls.transition({ action, comment: comment || undefined });
      this.readAgain();
    });
  }

  protected create(language: string): Promise<void> {
    return this.afterSaving(async () => this.goTo((await this.calls.create(language)).id));
  }

  protected confirmTranslation(): Promise<void> {
    return this.afterSaving(async () => {
      await this.calls.confirmTranslation();
      this.readAgain();
    });
  }

  /** Leaves the draft for the version it would have replaced. */
  protected async discard(): Promise<void> {
    await this.autosaving;
    await this.run(async () => {
      const id = this.versionId();
      await this.calls.discard();
      this.forget();
      const others = this.versions().filter(version => version.id !== id);
      const language = this.versions().find(version => version.id === id)?.language;
      const next = others.filter(version => version.language === language).sort((a, b) => (b.versionNo ?? 0) - (a.versionNo ?? 0))[0] ?? others[0];
      if (next) await this.goTo(next.id);
      else await this.router.navigate([this.home]);
    });
  }

  protected async remove(): Promise<void> {
    await this.autosaving;
    await this.run(async () => {
      await this.calls.remove();
      this.forget();
      await this.router.navigate([this.home]);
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
    await this.autosaving;
    if (!this.dirty()) return true;
    const answer = await this.ask.ask({ title: 'Wyjść bez zapisania?', text: 'Niezapisane zmiany przepadną.', action: 'Wyjdź', danger: true });
    return answer !== null;
  }

  protected warn(event: Event): void {
    if (this.dirty()) event.preventDefault();
  }

  /** What is on the page no longer exists, so there is nothing to ask about on leaving. */
  private forget(): void {
    this.storedForm.set(this.form());
    const editor = this.editor();
    if (editor) editor.markStored(editor.written().markdown);
  }

  private async goTo(versionId: string): Promise<void> {
    this.subject.reload();
    await this.router.navigate([this.home, this.owner(), versionId]);
  }

  private readAgain(): void {
    this.version.reload();
    this.subject.reload();
  }

  private async afterSaving(work: () => Promise<void>): Promise<void> {
    if (await this.save()) await this.run(work);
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
