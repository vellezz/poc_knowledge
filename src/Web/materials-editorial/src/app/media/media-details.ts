import { Component, computed, effect, type ElementRef, inject, input, linkedSignal, output, resource, signal, untracked, viewChild } from '@angular/core';
import { Api, ok } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { Icon } from '../core/icon';
import { dayOf, fileSize, languageName, MEDIA_KINDS, MEDIA_STATES, nameOf } from '../core/labels';
import { Permissions } from '../core/permissions';
import { Ask, Dialog, Problem } from '../core/ui';
import { Usages, usagesOf } from '../core/usages';
import { extensionsOf, kindOf, refusalOf, typed } from './file-types';
import { MediaPreviews } from './media-previews';
import { MediaRemoval } from './media-removal';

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
  imports: [Problem, Usages, Icon, Dialog],
  template: `
    <div class="row">
      <button type="button" class="icon" aria-label="Poprzedni plik" [disabled]="first()" (click)="step.emit(-1)"><app-icon name="back" /></button>
      <button type="button" class="icon" aria-label="Następny plik" [disabled]="last()" (click)="step.emit(1)"><app-icon name="forward" /></button>
      <span class="grow small soft" role="status">{{ busy() ? 'Zapisywanie…' : saved() ? 'Zapisano' : '' }}</span>
      <button type="button" (click)="closed.emit()">Zamknij</button>
    </div>
    <app-problem [error]="detail.error()" />
    @if (file(); as current) {
      @if (current.status !== 'ready') {
        <p class="comment" role="status">{{ statusName() }}{{ current.status === 'failed' ? '. Usuń ten plik i dodaj go jeszcze raz.' : '. Możesz już wstawić ten plik do materiału.' }}</p>
      }
      @if (preview.hasValue() && preview.value(); as media) {
        @switch (current.kind) {
          @case ('image') {
            <button type="button" class="big" aria-label="Pokaż duży podgląd" (click)="zoom.emit()"><img #picture [src]="media.url" alt="" (load)="dimensions.set(picture.naturalWidth + ' × ' + picture.naturalHeight)" /></button>
          }
          @case ('video') { <video controls preload="metadata" [src]="media.url"></video> }
          @case ('audio') { <audio controls preload="metadata" [src]="media.url"></audio> }
        }
      }
      <app-problem [error]="error()" />
      <label>Nazwa pliku<input #name type="text" maxlength="255" [readonly]="!writable()" [value]="current.originalFileName" (change)="rename(name)" /></label>
      @if (current.kind !== 'attachment') {
        <div class="segments" role="group" aria-label="Język opisu">
          @for (option of languages(); track option.code) {
            <button type="button" [attr.aria-pressed]="language() === option.code" (click)="show(option.code)">{{ option.name }}</button>
          }
        </div>
      }
      @if (current.kind === 'image') {
        <label>Co widać na obrazie<textarea #alt rows="2" maxlength="300" [readonly]="!writable()" [value]="texts().alt" (input)="edit({ alt: alt.value })" (change)="save()"></textarea>
          @if (lacksAlt()) {
            <span class="small warn" role="alert">Najpierw napisz, co widać na obrazie. Bez tego nie zapiszemy podpisu.</span>
          } @else {
            <small>Czyta to osoba, która nie widzi obrazu.</small>
          }
        </label>
      }
      @if (current.kind !== 'attachment') {
        <label>Podpis pod {{ current.kind === 'image' ? 'obrazem' : 'nagraniem' }}<input #caption type="text" maxlength="500" [readonly]="!writable()" [value]="texts().caption" (input)="edit({ caption: caption.value })" (change)="save()" /></label>
      }
      @if (timed()) {
        <label>Zapis nagrania<textarea #transcript rows="5" maxlength="100000" [readonly]="!writable()" [value]="texts().transcript" (input)="edit({ transcript: transcript.value })" (change)="save()"></textarea></label>
        <div class="row">
          <span class="grow">Napisy: {{ own()?.hasSubtitles ? 'dodane' : 'brak' }}</span>
          @if (writable()) {
            <input #vtt type="file" accept=".vtt,text/vtt" hidden aria-label="Plik z napisami" (change)="putSubtitles(vtt)" />
            <button type="button" [disabled]="busy()" (click)="vtt.click()">{{ own()?.hasSubtitles ? 'Zmień napisy' : 'Dodaj napisy' }}</button>
            @if (own()?.hasSubtitles) {
              <button type="button" class="danger" [disabled]="busy()" (click)="dropSubtitles()">Usuń napisy</button>
            }
          }
        </div>
      }
      @if (filling() !== null) {
        <button type="button" class="primary" [disabled]="!filling()" (click)="fillNext.emit()">{{ filling() ? 'Następny obraz (zostało ' + filling() + ')' : 'To już ostatni obraz' }}</button>
      }
      <div class="field">
        <h3>Gdzie użyto</h3>
        <app-usages [uses]="uses()" [loading]="usage.isLoading()" empty="Nigdzie." />
        <app-problem [error]="usage.error()" />
      </div>
      <div class="row">
        @if (writable() && current.kind !== 'video') {
          <input #other type="file" hidden aria-label="Nowy plik" [accept]="accepted()" (change)="choose(other)" />
          <button type="button" [disabled]="busy()" (click)="other.click()">Zastąp plik</button>
        }
        <button type="button" [disabled]="current.status !== 'ready'" (click)="download.emit()">Pobierz</button>
        @if (removable()) {
          <button type="button" class="danger" [disabled]="busy() || !usage.hasValue() || uses().length > 0" (click)="remove()">Usuń plik</button>
        }
      </div>
      @if (removable() && uses().length) {
        <p class="small soft">Usunąć można tylko plik, którego nic nie używa.{{ current.kind === 'video' ? '' : ' Aby zmienić go wszędzie naraz, wybierz „Zastąp plik”.' }}</p>
      }
      <p class="small soft">{{ facts() }}</p>
    } @else if (detail.isLoading()) {
      <p class="soft">Wczytywanie…</p>
    }
    <app-dialog #replacing title="Zastąpić plik?">
      @if (chosen(); as next) {
        <div class="pair">
          <figure>
            @if (file()?.kind === 'image' && preview.hasValue() && preview.value(); as media) {
              <img [src]="media.url" alt="" />
            }
            <figcaption>Teraz: {{ size() }}</figcaption>
          </figure>
          <figure>
            @if (next.url) {
              <img [src]="next.url" alt="" />
            }
            <figcaption>Po zmianie: {{ next.size }}</figcaption>
          </figure>
        </div>
        <p>{{ uses().length ? 'Nowy plik od razu zobaczą czytelnicy wszędzie, gdzie jest użyty (liczba miejsc: ' + uses().length + ').' : 'Plik nie jest nigdzie użyty.' }} Opisy zostają, sprawdź, czy nadal pasują.</p>
        @if (file()?.kind === 'audio') {
          <p>Jeśli nagranie wymaga przygotowania, przez kilka minut nie będzie można go odtworzyć.</p>
        }
      }
      <div class="row end">
        <button type="button" (click)="replacing.close()">Anuluj</button>
        <button type="button" class="primary" (click)="replacing.close(); replace()">Zastąp</button>
      </div>
    </app-dialog>
  `,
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
