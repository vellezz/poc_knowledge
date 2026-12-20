import { ChangeDetectionStrategy, Component, computed, effect, type ElementRef, inject, input, linkedSignal, output, resource, signal, untracked, viewChild } from '@angular/core';
import { Api, ok } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { Icon } from '../../../shared/icon/icon';
import { dayOf, fileSize, languageName, MEDIA_KINDS, MEDIA_STATES, nameOf } from '../../../shared/labels';
import { Permissions } from '../../../core/permissions';
import { Ask } from '../../../core/ask';
import { Dialog } from '../../../shared/dialog/dialog';
import { Problem } from '../../../shared/problem/problem';
import { Usages, usagesOf } from '../../../shared/usages/usages';
import { extensionsOf, kindOf, refusalOf, typed } from '../file-types';
import { MediaPreviews } from '../media-previews';
import { MediaRemoval } from '../media-removal';

const POLL_MS = 10_000;

interface Texts {
  alt: string;
  caption: string;
  transcript: string;
}

const sameTexts = (one: Texts, other: Texts) => one.alt === other.alt && one.caption === other.caption && one.transcript === other.transcript;

/** A file of the library. What is typed is saved when the field is left. */
@Component({
  selector: 'app-media-details',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Problem, Usages, Icon, Dialog],
  templateUrl: './media-details.html',
  styleUrl: './media-details.scss',
})
export class MediaDetails {
  readonly code = input.required<string>();
  readonly first = input(true);
  readonly last = input(true);
  /** How many images are still to be described one after another; null when it is not being done. */
  readonly filling = input<number | null>(null);
  readonly step = output<-1 | 1>();
  readonly fillNext = output<void>();
  readonly zoom = output<void>();
  readonly download = output<void>();
  readonly closed = output<void>();
  readonly changedFile = output<void>();
  readonly deleted = output<string>();

  private readonly api = inject(Api);
  private readonly ask = inject(Ask);
  private readonly permissions = inject(Permissions);
  private readonly previews = inject(MediaPreviews);
  private readonly dictionaries = inject(Dictionaries);
  private readonly removal = inject(MediaRemoval);
  private readonly replacing = viewChild.required<Dialog>('replacing');
  private readonly altBox = viewChild<ElementRef<HTMLTextAreaElement>>('alt');

  protected readonly detail = resource({
    params: () => this.code(),
    loader: ({ params: code, abortSignal }) => ok(this.api.get('/v1/media/{code}', { params: { path: { code } }, signal: abortSignal })),
  });
  protected readonly usage = resource({
    params: () => this.code(),
    loader: async ({ params: code, abortSignal }) =>
      (await ok(this.api.get('/v1/materials/editorial/where-used', { params: { query: { kind: 'media', code } }, signal: abortSignal }))).items,
  });
  protected readonly file = computed(() => (this.detail.hasValue() ? this.detail.value() : undefined));
  protected readonly preview = resource({
    params: () => {
      const file = this.file();
      return file?.status === 'ready' ? `${file.kind} ${file.code} ${this.previews.versionOf(file.code)}` : undefined;
    },
    loader: ({ params }) => {
      const [kind, code] = params.split(' ');
      return this.previews.get(code, kind);
    },
  });

  protected readonly statusName = computed(() => nameOf(MEDIA_STATES, this.file()?.status ?? ''));
  protected readonly size = computed(() => fileSize(this.file()?.sizeBytes));
  protected readonly dimensions = linkedSignal<string, string>({ source: this.code, computation: () => '' });
  protected readonly facts = computed(() => {
    const file = this.file();
    if (!file) return '';
    return `${[nameOf(MEDIA_KINDS, file.kind), this.dimensions(), this.size()].filter(Boolean).join(', ')}. Dodano ${dayOf(file.createdAt)}.`;
  });
  protected readonly timed = computed(() => ['audio', 'video'].includes(this.file()?.kind ?? ''));
  protected readonly languages = computed(() =>
    (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []).map(({ code, name }) => ({ code, name: languageName(code, name) })),
  );
  protected readonly uses = computed(() => (this.usage.hasValue() ? usagesOf(this.usage.value()) : []));
  protected readonly accepted = computed(() => extensionsOf(this.file()?.kind));

  protected readonly language = signal('pl');
  protected readonly own = computed(() => this.file()?.texts.find(text => text.language === this.language()));
  private readonly stored = computed<Texts>(
    () => ({ alt: this.own()?.alt ?? '', caption: this.own()?.caption ?? '', transcript: this.own()?.transcript ?? '' }),
    { equal: sameTexts }, // reading the file again must not take away what is being typed
  );
  protected readonly texts = linkedSignal({
    source: () => ({ code: this.code(), language: this.language(), stored: this.stored() }),
    computation: ({ stored }) => stored,
  });
  readonly unsaved = computed(() => !sameTexts(this.texts(), this.stored()));
  /** The service keeps no texts of an image that is not described. */
  protected readonly lacksAlt = computed(() => this.file()?.kind === 'image' && !this.texts().alt.trim() && (!!this.texts().caption.trim() || !!this.stored().alt));

  protected readonly writable = computed(() => this.permissions.can('mediaWrite'));
  protected readonly removable = computed(() => this.permissions.can('mediaDelete'));

  protected readonly busy = signal(false);
  protected readonly saved = linkedSignal<string, boolean>({ source: this.code, computation: () => false });
  protected readonly error = linkedSignal<unknown, unknown>({ source: this.code, computation: () => null });
  protected readonly chosen = signal<{ file: File; size: string; url: string } | null>(null);
  private work: Promise<unknown> = Promise.resolve();

  constructor() {
    // A file that is still being prepared is asked about until it is ready.
    effect(onCleanup => {
      const file = this.file();
      if (!file || file.status === 'ready' || file.status === 'failed') return;
      const timer = setTimeout(() => {
        this.detail.reload();
        this.changedFile.emit();
      }, POLL_MS);
      onCleanup(() => clearTimeout(timer));
    });
    // Describing one image after another needs no mouse in between.
    effect(() => {
      const box = this.altBox()?.nativeElement;
      this.code();
      if (box && untracked(this.filling) !== null) box.focus();
    });
  }

  /** Saves what was typed; asks only when that cannot be done. */
  async canLeave(): Promise<boolean> {
    await this.work;
    if (this.unsaved()) await this.save();
    return !this.unsaved() || this.ask.abandon();
  }

  protected async show(language: string): Promise<void> {
    if (language !== this.language() && (await this.canLeave())) this.language.set(language);
  }

  protected edit(change: Partial<Texts>): void {
    this.texts.update(texts => ({ ...texts, ...change }));
    this.saved.set(false);
  }

  protected async save(): Promise<void> {
    if (!this.writable() || !this.unsaved() || this.lacksAlt()) return;
    const { code, language } = this.place();
    const typedTexts = this.texts();
    const { alt, caption, transcript } = typedTexts;
    const body = { alt: alt.trim() || undefined, caption: caption.trim() || undefined, transcript: transcript.trim() || undefined };
    await this.run(async () => {
      await ok(this.api.put('/v1/media/{code}/texts/{language}', { params: { path: { code, language } }, body }));
      // Without reading the file again, so that nothing typed in the meantime is lost.
      if (this.code() !== code) return;
      this.detail.update(file => {
        if (!file) return file;
        const own = file.texts.find(text => text.language === language);
        const others = file.texts.filter(text => text.language !== language);
        return { ...file, texts: [...others, { language, hasSubtitles: own?.hasSubtitles ?? false, ...typedTexts }] };
      });
    });
  }

  protected async rename(field: HTMLInputElement): Promise<void> {
    const name = field.value.trim();
    const { code } = this.place();
    if (!name) {
      field.value = this.file()?.originalFileName ?? '';
      return;
    }
    await this.run(async () => {
      await ok(this.api.put('/v1/media/{code}/name', { params: { path: { code } }, body: { fileName: name } }));
      this.detail.reload();
    });
  }

  protected async putSubtitles(field: HTMLInputElement): Promise<void> {
    const file = field.files?.[0];
    field.value = '';
    if (!file) return;
    const { code, language } = this.place();
    // The type of a .vtt file is unknown to some systems.
    const subtitles = new File([file], file.name, { type: 'text/vtt' });
    await this.run(async () => {
      await this.api.upload('PUT', `/v1/media/${code}/texts/${language}/subtitles`, subtitles);
      this.detail.reload();
    });
  }

  protected dropSubtitles(): Promise<void> {
    return this.run(async () => {
      await ok(this.api.delete('/v1/media/{code}/texts/{language}/subtitles', { params: { path: this.place() } }));
      this.detail.reload();
    });
  }

  protected choose(field: HTMLInputElement): void {
    const file = field.files?.[0];
    field.value = '';
    if (!file) return;
    this.error.set(kindOf(file) === this.file()?.kind ? refusalOf(file) : 'Wybierz plik tego samego rodzaju.');
    if (this.error()) return;
    const url = kindOf(file) === 'image' ? URL.createObjectURL(file) : '';
    this.chosen.set({ file, size: fileSize(file.size), url });
    this.replacing().open(() => {
      if (url) URL.revokeObjectURL(url);
    });
  }

  protected async replace(): Promise<void> {
    const file = this.chosen()?.file;
    const { code } = this.place();
    if (!file) return;
    await this.run(async () => {
      await this.api.upload('PUT', `/v1/media/${code}/file`, typed(file));
      this.previews.forget(code);
      this.detail.reload();
    });
  }

  protected async remove(): Promise<void> {
    const { code } = this.place();
    this.busy.set(true);
    this.error.set(null);
    try {
      const removed = await this.removal.remove([{ code, name: this.file()?.originalFileName ?? '' }]);
      if (removed?.length) this.deleted.emit(code);
      else if (removed) this.usage.reload();
    } catch (error) {
      this.error.set(error);
    } finally {
      this.busy.set(false);
    }
  }

  private place = () => ({ code: this.code(), language: this.language() });

  private run(work: () => Promise<unknown>): Promise<void> {
    const done = this.work.then(async () => {
      this.busy.set(true);
      this.error.set(null);
      try {
        await work();
        this.saved.set(true);
        this.changedFile.emit();
      } catch (error) {
        this.error.set(error);
      } finally {
        this.busy.set(false);
      }
    });
    this.work = done;
    return done;
  }
}
