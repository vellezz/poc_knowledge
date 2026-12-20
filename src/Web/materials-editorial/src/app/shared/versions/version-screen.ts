import { computed, DestroyRef, Directive, effect, inject, input, linkedSignal, resource, type ResourceRef, signal } from '@angular/core';
import { Router } from '@angular/router';
import type { ContentEditor } from '../editor/content-editor/content-editor';
import { ApiError } from '../../core/api-error';
import type { CommonForm } from './common-form';
import { Dictionaries } from '../../core/dictionaries';
import type { Gap } from '../gaps/gaps';
import type { VersionLike } from '../labels';
import { Layout } from '../../core/layout';
import { Permissions } from '../../core/permissions';
import { Ask } from '../../core/ask';
import type { Transition } from './version-bar/version-bar';

const AUTOSAVE_MS = 4_000;

interface StoredVersion {
  language: string;
  state: string;
  rowVersion: string;
  isStale?: boolean;
  sourceVersionId?: string | null;
}

/** The calls of one kind of versions: of a material or of a course. */
export interface VersionCalls<F> {
  save(form: F, markdown: string, rowVersion: string): Promise<{ rowVersion: string }>;
  transition(body: { action: string; comment?: string; publishAt?: string }): Promise<unknown>;
  create(language: string): Promise<{ id: string }>;
  confirmTranslation(): Promise<unknown>;
  discard(): Promise<unknown>;
  remove(): Promise<unknown>;
  /** Another subject that starts as a copy of this version; only where the kind can be copied. */
  duplicate?(): Promise<{ owner: string; versionId: string }>;
}

/** What the screens of a material and of a course share: the form, saving, the workflow and leaving. */
@Directive({
  host: { class: 'editor-screen', '(window:beforeunload)': 'warn($event)', '(keydown.control.s)': '$event.preventDefault(); saveDraft()' },
})
export abstract class VersionScreen<V extends StoredVersion, F extends CommonForm> {
  readonly versionId = input.required<string>();

  protected readonly router = inject(Router);
  protected readonly ask = inject(Ask);
  protected readonly layout = inject(Layout);
  private readonly permissions = inject(Permissions);
  private readonly dictionaries = inject(Dictionaries);

  protected abstract readonly home: string;
  protected abstract readonly calls: VersionCalls<F>;
  protected abstract readonly version: ResourceRef<V | undefined>;
  protected abstract readonly subject: ResourceRef<{ versions: VersionLike[] } | undefined>;
  /** The log of the workflow of the version, with what was said about it. */
  protected abstract readonly log: { reload(): unknown };
  protected abstract owner(): string;
  protected abstract editor(): ContentEditor | undefined;
  protected abstract formOf(version: V): F;
  /** What the version still lacks, whatever its state is. */
  protected abstract readonly missing: () => Gap[];

  protected readonly stored = computed(() => (this.version.hasValue() ? this.version.value() : undefined));
  protected readonly versions = computed(() => (this.subject.hasValue() ? this.subject.value()!.versions : []));

  private readonly storedForm = linkedSignal<F | undefined>(() => (this.stored() ? this.formOf(this.stored()!) : undefined));
  protected readonly form = linkedSignal<F | undefined>(() => (this.stored() ? this.formOf(this.stored()!) : undefined));
  private readonly rowVersion = linkedSignal(() => this.stored()?.rowVersion ?? '');

  protected readonly busy = signal(false);
  /** The text may not be changed while a step of the work goes on; a plain save leaves the fields as they are, with the cursor in them. */
  protected readonly locked = signal(false);
  /** Counts the drafts saved on their own, so that what was typed during one of them is saved by the next. */
  private readonly autosaved = signal(0);
  /** Whether the history is open. */
  protected readonly looking = signal(false);
  protected readonly error = linkedSignal<unknown, unknown>({ source: this.versionId, computation: () => null });
  protected readonly conflict = computed(() => this.error() instanceof ApiError && (this.error() as ApiError).code === 'concurrency_conflict');
  private readonly savedAt = linkedSignal<string, string>({ source: this.versionId, computation: () => '' });
  protected readonly saveFailed = linkedSignal<string, boolean>({ source: this.versionId, computation: () => false });
  private autosaving: Promise<void> | null = null;

  protected readonly draft = computed(() => this.stored()?.state === 'draft' && this.permissions.can('write') && !this.editor()?.refusal());
  protected readonly dirty = computed(
    () => this.draft() && (!!this.editor()?.changed() || JSON.stringify(this.form()) !== JSON.stringify(this.storedForm())),
  );
  protected readonly status = computed(() => {
    if (this.busy()) return 'Zapisywanie…';
    if (this.dirty()) return this.saveFailed() ? 'Nie udało się zapisać. Kliknij „Zapisz”, aby zobaczyć powód.' : 'Niezapisane zmiany';
    return this.savedAt() && `Zapisano ${this.savedAt()}`;
  });

  protected readonly gaps = computed(() => (['draft', 'in_review', 'approved'].includes(this.stored()?.state ?? '') ? this.missing() : []));
  protected readonly missingCount = computed(() => ({ review: this.gaps().filter(({ later, done }) => !later && !done).length, publish: this.gaps().filter(({ done }) => !done).length }));

  private readonly experiences = computed(() => {
    const all = this.dictionaries.experiences();
    return all.filter(({ code }) => this.form()?.experiences.includes(code));
  });
  protected readonly readers = computed(() => this.experiences().length ? `użytkownicy ${this.experiences().map(({ name }) => name).join(' i ')}` : '');
  /** The colours of the application, when there is just one. */
  protected readonly look = computed(() => (this.experiences().length === 1 ? this.experiences()[0].code : ''));
  private readonly tags = resource({ params: () => this.stored()?.language, loader: ({ params }) => this.dictionaries.tags(params) });
  protected readonly topic = computed(() => {
    const tags = this.tags.hasValue() ? this.tags.value() : [];
    return (this.form()?.tags ?? []).map(code => tags.find(tag => tag.code === code)?.name ?? code).join(', ');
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
      this.autosaved();
      if (!this.dirty() || this.busy()) return;
      this.form();
      this.editor()?.written();
      const timer = setTimeout(() => this.autosave(), AUTOSAVE_MS);
      onCleanup(() => clearTimeout(timer));
    });
    inject(DestroyRef).onDestroy(() => this.layout.previewing.set(false));
  }

  /** What every text needs, a material and the description of a course alike. */
  protected textGaps(): Gap[] {
    const form = this.form();
    const editor = this.editor();
    if (!form || !editor) return [];
    const gaps: Gap[] = [];
    gaps.push({ text: 'Wpisz tytuł', go: () => editor.focusTitle(), done: !!form.title.trim() });
    const [picture] = editor.undescribed();
    if (picture !== undefined) gaps.push({ text: 'Napisz, co widać na obrazach', go: () => editor.showPlace(picture) });
    const [link] = editor.broken();
    if (link !== undefined) gaps.push({ text: 'Popraw link do miejsca, którego nie ma już w tekście', go: () => editor.showPlace(link) });
    gaps.push({ text: 'Zaznacz, kto to zobaczy', go: () => editor.showSetting('experiences'), done: !!form.experiences.length });
    return gaps;
  }

  protected showGaps(): void {
    this.editor()?.showSetting('gaps');
  }

  protected patch(change: Partial<F>): void {
    this.form.update(form => form && { ...form, ...change });
  }

  protected saveDraft(): void {
    if (this.dirty() && !this.busy()) void this.save();
  }

  /** Sends the draft; the text stays on the page whatever the answer is. */
  protected async save(): Promise<boolean> {
    await this.autosaving;
    return !this.dirty() || this.run(() => this.write(), false);
  }

  private autosave(): void {
    if (this.autosaving || this.busy()) return;
    this.autosaving = this.write()
      .then(
        () => {
          this.saveFailed.set(false);
          this.autosaved.update(count => count + 1);
        },
        () => this.saveFailed.set(true),
      )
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
    this.saveFailed.set(false);
    this.savedAt.set(new Date().toLocaleTimeString('pl', { hour: '2-digit', minute: '2-digit' }));
    this.subject.reload(); // the title in the list of versions
  }

  /** Takes the steps one after another; when one is refused, the screen shows how far it got. */
  protected act({ actions, comment }: Transition): Promise<void> {
    return this.afterSaving(async () => {
      try {
        for (const action of actions) await this.calls.transition({ action, comment: comment || undefined });
      } finally {
        this.readAgain();
      }
    });
  }

  /** Adds a remark to the talk about the version; what is being typed in the text stays untouched. */
  protected async say(comment: string): Promise<void> {
    await this.run(async () => {
      await this.calls.transition({ action: 'comment', comment });
      this.log.reload();
    }, false);
  }

  /** Plans the publication of the checked version for the given instant, or calls the plan off when there is none. */
  protected planPublication(publishAt?: string): Promise<void> {
    return this.afterSaving(async () => {
      try {
        await this.calls.transition(publishAt ? { action: 'schedule', publishAt } : { action: 'unschedule' });
      } finally {
        this.readAgain();
      }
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

  /** Opens another subject that starts with what this version says, as it is stored. */
  protected async duplicate(): Promise<void> {
    await this.autosaving;
    const work = async () => {
      const { owner, versionId } = await this.calls.duplicate!();
      await this.router.navigate([this.home, owner, versionId]);
    };
    if (this.dirty()) await this.afterSaving(work);
    else await this.run(work);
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

  /** Saves what is left to save; only what cannot be saved needs a question. */
  async canLeave(): Promise<boolean> {
    if (await this.save()) return true;
    const answer = await this.ask.ask({ title: 'Wyjść bez zapisania?', text: 'Ostatnich zmian nie udało się zapisać i przepadną.', action: 'Wyjdź', danger: true });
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

  private async run(work: () => Promise<void>, lock = true): Promise<boolean> {
    this.busy.set(true);
    this.locked.set(lock);
    this.error.set(null);
    try {
      await work();
      return true;
    } catch (error) {
      this.error.set(error);
      return false;
    } finally {
      this.busy.set(false);
      this.locked.set(false);
    }
  }
}
