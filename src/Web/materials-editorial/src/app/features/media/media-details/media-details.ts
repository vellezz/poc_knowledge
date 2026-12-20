import { ChangeDetectionStrategy, Component, afterRenderEffect, computed, effect, type ElementRef, inject, input, linkedSignal, output, resource, signal, untracked, viewChild } from '@angular/core';
import { form, FormField, maxLength, readonly } from '@angular/forms/signals';
import { ok, Uploads } from '../../../core/api';
import { Dictionaries } from '../../../core/dictionaries';
import { Icon } from '../../../shared/icon/icon';
import { dayOf, fileSize, languageName, MEDIA_KINDS, MEDIA_STATES, nameOf, playTime, today } from '../../../shared/labels';
import { Permissions } from '../../../core/permissions';
import { Ask } from '../../../core/ask';
import { Dialog } from '../../../shared/dialog/dialog';
import { Problem } from '../../../shared/problem/problem';
import { Usages, usagesOf } from '../../../shared/usages/usages';
import { FileSize } from '../../../shared/pipes/file-size';
import { LongDay } from '../../../shared/pipes/long-day';
import { extensionsOf, kindOf, refusalOf, typed } from '../file-types';
import { CROPPABLE, ImageCrop } from '../image-crop/image-crop';
import { labelsOf } from '../media-labels';
import { playTimeOf } from '../media-upload';
import { MediaPreviews } from '../media-previews';
import { MediaRemoval } from '../media-removal';
import { mediaChangeLabels, mediaDeleteSubtitles, mediaPutTexts, mediaRename, mediaRestoreVersion, mediaSetFocalPoint, mediaSetRights } from '../../../api/generated';
import { mediaGetResource, mediaLabelsResource, whereUsedFindResource } from '../../../api/generated/@angular/common.gen';

const POLL_MS = 10_000;

interface Texts {
  alt: string;
  caption: string;
  transcript: string;
}

interface Rights {
  author: string;
  source: string;
  license: string;
  expireOn: string;
}

const sameRights = (one: Rights, other: Rights) =>
  one.author === other.author && one.source === other.source && one.license === other.license && one.expireOn === other.expireOn;
/** As many labels in use as are offered to be added with one press. */
const OFFERED = 8;
const NUDGE = 0.05;

const sameTexts = (one: Texts, other: Texts) => one.alt === other.alt && one.caption === other.caption && one.transcript === other.transcript;

/** A file of the library. What is typed is saved when the field is left. */
/**
 * What is stored, except the fields the user has changed: saving one field or reading the file again must not take away what
 * is being typed in another. Another file or another language starts from what is stored.
 */
function typedOver<T extends object>(now: { place: string; stored: T }, before?: { source: { place: string; stored: T }; value: T }): T {
  if (!before || before.source.place !== now.place) return now.stored;
  const typed = before.value as Record<string, unknown>;
  const was = before.source.stored as Record<string, unknown>;
  return Object.fromEntries(Object.entries(now.stored).map(([field, stored]) => [field, typed[field] !== was[field] ? typed[field] : stored])) as T;
}

@Component({
  selector: 'app-media-details',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Problem, Usages, Icon, Dialog, FormField, ImageCrop, FileSize, LongDay],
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
  /** The file went into the bin. */
  readonly deleted = output<string>();

  private readonly uploads = inject(Uploads);
  private readonly ask = inject(Ask);
  private readonly permissions = inject(Permissions);
  private readonly previews = inject(MediaPreviews);
  private readonly dictionaries = inject(Dictionaries);
  private readonly removal = inject(MediaRemoval);
  private readonly replacing = viewChild.required<Dialog>('replacing');
  private readonly altBox = viewChild<ElementRef<HTMLTextAreaElement>>('alt');

  protected readonly detail = mediaGetResource(() => ({ path: { code: this.code() } }));
  protected readonly usage = whereUsedFindResource(() => ({ query: { kind: 'media', code: this.code() } }));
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
    return `${[nameOf(MEDIA_KINDS, file.kind), this.dimensions(), playTime(file.durationSeconds), this.size()].filter(Boolean).join(', ')}. Dodano ${dayOf(file.createdAt)}.`;
  });
  protected readonly timed = computed(() => ['audio', 'video'].includes(this.file()?.kind ?? ''));
  protected readonly languages = computed(() =>
    this.dictionaries.languages().map(({ code, name }) => ({ code, name: languageName(code, name) })),
  );
  protected readonly uses = computed(() => (this.usage.hasValue() ? usagesOf(this.usage.value().items) : []));
  protected readonly accepted = computed(() => extensionsOf(this.file()?.kind));

  protected readonly language = signal('pl');
  protected readonly own = computed(() => this.file()?.texts.find(text => text.language === this.language()));
  private readonly stored = computed<Texts>(
    () => ({ alt: this.own()?.alt ?? '', caption: this.own()?.caption ?? '', transcript: this.own()?.transcript ?? '' }),
    { equal: sameTexts }, // reading the file again must not take away what is being typed
  );
  protected readonly texts = linkedSignal<{ place: string; stored: Texts }, Texts>({
    source: () => ({ place: `${this.code()} ${this.language()}`, stored: this.stored() }),
    computation: typedOver,
  });
  protected readonly fields = form(this.texts, path => {
    readonly(path, { when: () => !this.writable() });
    maxLength(path.alt, 300);
    maxLength(path.caption, 500);
    maxLength(path.transcript, 100_000);
  });
  readonly unsaved = computed(() => !sameTexts(this.texts(), this.stored()));
  /** The service keeps no texts of an image that is not described. */
  protected readonly lacksAlt = computed(() => this.file()?.kind === 'image' && !this.texts().alt.trim() && (!!this.texts().caption.trim() || !!this.stored().alt));

  // Labels: typed one after another with commas between them.
  private readonly inUse = mediaLabelsResource(() => ({}));
  private readonly storedLabels = computed(() => this.file()?.labels.join(', ') ?? '');
  protected readonly labelText = linkedSignal<{ code: string; stored: string }, string>({
    source: () => ({ code: this.code(), stored: this.storedLabels() }),
    // Labels being typed stay while the file is read again; once they are the stored ones, they are shown as stored.
    computation: ({ code, stored }, before) =>
      before && before.source.code === code && labelsOf(before.value).join(', ') !== before.source.stored && labelsOf(before.value).join(', ') !== stored ? before.value : stored,
  });
  protected readonly offered = computed(() => {
    const own = new Set(labelsOf(this.labelText()));
    const known = this.inUse.hasValue() ? this.inUse.value() : [];
    return known.filter(({ name }) => !own.has(name)).slice(0, OFFERED).map(({ name }) => name);
  });

  // Rights to the file.
  private readonly storedRights = computed<Rights>(
    () => {
      const file = this.file();
      return { author: file?.author ?? '', source: file?.source ?? '', license: file?.license ?? '', expireOn: file?.rightsExpireOn ?? '' };
    },
    { equal: sameRights },
  );
  protected readonly rights = linkedSignal<{ place: string; stored: Rights }, Rights>({
    source: () => ({ place: this.code(), stored: this.storedRights() }),
    computation: typedOver,
  });
  protected readonly labelField = form(this.labelText, path => readonly(path, { when: () => !this.writable() }));
  protected readonly rightFields = form(this.rights, path => {
    readonly(path, { when: () => !this.writable() });
    maxLength(path.author, 200);
    maxLength(path.source, 500);
    maxLength(path.license, 100);
  });
  /** The day after which the file may not be shown has passed. */
  protected readonly expired = computed(() => {
    const day = this.file()?.rightsExpireOn;
    return day && day < today() ? dayOf(day) : '';
  });

  // The part of an image that stays in view when the image is trimmed to a frame.
  protected readonly pointing = linkedSignal<string, boolean>({ source: this.code, computation: () => false });
  protected readonly cropping = linkedSignal<string, boolean>({ source: this.code, computation: () => false });
  protected readonly croppable = computed(() => CROPPABLE.includes(this.file()?.contentType ?? ''));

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
    afterRenderEffect(() => {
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

  protected async save(): Promise<void> {
    if (!this.writable() || !this.unsaved() || this.lacksAlt()) return;
    const { code, language } = this.place();
    const typedTexts = this.texts();
    const { alt, caption, transcript } = typedTexts;
    const body = { alt: alt.trim() || undefined, caption: caption.trim() || undefined, transcript: transcript.trim() || undefined };
    await this.run(async () => {
      await ok(mediaPutTexts({ path: { code, language }, body }));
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
      await ok(mediaRename({ path: { code }, body: { fileName: name } }));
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
      await this.uploads.send('PUT', `/v1/media/${code}/texts/${language}/subtitles`, subtitles);
      this.detail.reload();
    });
  }

  protected dropSubtitles(): Promise<void> {
    return this.run(async () => {
      await ok(mediaDeleteSubtitles({ path: this.place() }));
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
    await this.run(() => this.put(code, typed(file)));
  }

  /** The cropped picture takes the place of the file; the service takes away the point of the old frame, which means nothing in the new one. */
  protected async putCropped(file: File): Promise<void> {
    const { code } = this.place();
    await this.run(async () => {
      await this.put(code, file);
      this.cropping.set(false);
    });
  }

  private async put(code: string, file: File): Promise<void> {
    const seconds = await playTimeOf(file);
    await this.uploads.send('PUT', `/v1/media/${code}/file${seconds ? `?durationSeconds=${seconds}` : ''}`, file);
    this.previews.forget(code);
    this.detail.reload();
  }

  protected restoreVersion(versionId: string): Promise<void> {
    const { code } = this.place();
    return this.run(async () => {
      await ok(mediaRestoreVersion({ path: { code, versionId } }));
      this.previews.forget(code);
      this.detail.reload();
    });
  }

  protected async saveLabels(): Promise<void> {
    const { code } = this.place();
    const stored = this.file()?.labels ?? [];
    const typedLabels = labelsOf(this.labelText());
    const add = typedLabels.filter(label => !stored.includes(label));
    const remove = stored.filter(label => !typedLabels.includes(label));
    if (!this.writable() || !(add.length || remove.length)) return;
    await this.run(async () => {
      await ok(mediaChangeLabels({ body: { codes: [code], add, remove } }));
      this.detail.reload();
      this.inUse.reload();
    });
  }

  protected addLabel(label: string): Promise<void> {
    this.labelText.update(text => [...labelsOf(text), label].join(', '));
    return this.saveLabels();
  }

  protected async saveRights(): Promise<void> {
    const { code } = this.place();
    const { author, source, license, expireOn } = this.rights();
    if (!this.writable() || sameRights(this.rights(), this.storedRights())) return;
    const body = { author: author.trim() || null, source: source.trim() || null, license: license.trim() || null, rightsExpireOn: expireOn || null };
    await this.run(async () => {
      await ok(mediaSetRights({ path: { code }, body }));
      if (this.code() === code) this.detail.update(file => file && { ...file, ...body });
    });
  }

  /** The point is where the picture was pressed. */
  protected point(event: MouseEvent, picture: HTMLImageElement): Promise<void> {
    const { left, top, width, height } = picture.getBoundingClientRect();
    return this.setPoint((event.clientX - left) / width, (event.clientY - top) / height);
  }

  /** Arrows move the point while it is being set. */
  protected nudge(event: KeyboardEvent): void {
    const by: Record<string, [number, number]> = { ArrowLeft: [-NUDGE, 0], ArrowRight: [NUDGE, 0], ArrowUp: [0, -NUDGE], ArrowDown: [0, NUDGE] };
    const step = by[event.key];
    if (!this.pointing() || !step) return;
    event.preventDefault();
    const at = this.file()?.focalPoint;
    void this.setPoint((at?.x ?? 0.5) + step[0], (at?.y ?? 0.5) + step[1]);
  }

  protected dropPoint(): Promise<void> {
    this.pointing.set(false);
    return this.savePoint(null);
  }

  private setPoint(x: number, y: number): Promise<void> {
    const within = (value: number) => Math.round(Math.min(Math.max(value, 0), 1) * 1000) / 1000;
    return this.savePoint({ x: within(x), y: within(y) });
  }

  private savePoint(at: { x: number; y: number } | null): Promise<void> {
    const { code } = this.place();
    return this.run(async () => {
      await ok(mediaSetFocalPoint({ path: { code }, body: at ?? { x: null, y: null } }));
      if (this.code() === code) this.detail.update(file => file && { ...file, focalPoint: at });
    });
  }

  protected async remove(): Promise<void> {
    const { code } = this.place();
    this.busy.set(true);
    this.error.set(null);
    try {
      const { binned } = await this.removal.bin([code]);
      if (binned.length) this.deleted.emit(code);
      else this.usage.reload();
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
