import { Component, computed, effect, inject, input, linkedSignal, output, resource, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api, ok, type Schemas } from '../core/api';
import { Dictionaries } from '../core/dictionaries';
import { fileSize, MEDIA_KINDS, MEDIA_STATES, nameOf } from '../core/labels';
import { Ask, Problem } from '../core/ui';
import { MediaPreviews } from './media-previews';

const POLL_MS = 10_000;

interface Texts {
  alt: string;
  caption: string;
  transcript: string;
}

const sameTexts = (one: Texts, other: Texts) => one.alt === other.alt && one.caption === other.caption && one.transcript === other.transcript;

/** A file of the registry: preview, texts in every language, where it is used, deletion. */
@Component({
  selector: 'app-media-details',
  imports: [Problem, RouterLink],
  template: `
    <app-problem [error]="detail.error()" />
    @if (file(); as current) {
      <h2>{{ current.originalFileName }}</h2>
      <p class="muted">{{ kindName() }} · {{ size() }} · {{ current.code }}</p>
      @if (current.status !== 'ready') {
        <p class="comment" role="status">{{ statusName() }}</p>
      }
      @if (preview.hasValue() && preview.value(); as media) {
        @switch (current.kind) {
          @case ('image') { <img class="large" [src]="media.url" alt="" /> }
          @case ('video') { <video class="large" controls preload="metadata" [src]="media.url"></video> }
          @case ('audio') { <audio class="large" controls preload="metadata" [src]="media.url"></audio> }
          @default { <a [href]="media.url" target="_blank" rel="noopener">Otwórz plik</a> }
        }
      }
      <div class="row" role="group" aria-label="Język tekstów">
        @for (option of languages(); track option.code) {
          <button type="button" class="chip" [attr.aria-pressed]="language() === option.code" (click)="language.set(option.code)">{{ option.name }}</button>
        }
      </div>
      <form (submit)="$event.preventDefault(); save()">
        @if (current.kind === 'image') {
          <label>Tekst alternatywny<input #alt maxlength="300" [value]="texts().alt" (input)="edit({ alt: alt.value })" /></label>
        }
        <label>Podpis<input #caption maxlength="500" [value]="texts().caption" (input)="edit({ caption: caption.value })" /></label>
        @if (timed()) {
          <label>Transkrypcja<textarea #transcript rows="5" maxlength="100000" [value]="texts().transcript" (input)="edit({ transcript: transcript.value })"></textarea></label>
        }
        <div class="row end">
          <button type="submit" class="primary" [disabled]="busy() || !changed()">Zapisz teksty</button>
        </div>
      </form>
      @if (timed()) {
        <div class="row between">
          <span>Napisy (WebVTT): {{ own()?.hasSubtitles ? 'dodane' : 'brak' }}</span>
          <span class="row">
            <input #vtt type="file" accept=".vtt,text/vtt" hidden (change)="putSubtitles(vtt)" />
            <button type="button" [disabled]="busy()" (click)="vtt.click()">{{ own()?.hasSubtitles ? 'Zmień' : 'Dodaj' }}</button>
            @if (own()?.hasSubtitles) {
              <button type="button" class="danger" [disabled]="busy()" (click)="dropSubtitles()">Usuń napisy</button>
            }
          </span>
        </div>
      }
      <div class="field">
        <span class="label">Gdzie użyto</span>
        @for (use of uses(); track $index) {
          @if (use.link) {
            <a [routerLink]="use.link">{{ use.title }}</a>
          } @else {
            <span>{{ use.title }}</span>
          }
        } @empty {
          <span class="muted">{{ usage.isLoading() ? 'Sprawdzanie…' : 'Plik nie jest używany w żadnej wersji.' }}</span>
        }
        <app-problem [error]="usage.error()" />
      </div>
      <app-problem [error]="error()" />
      <button type="button" class="danger" [disabled]="busy() || !usage.hasValue() || uses().length > 0" (click)="remove()">Usuń plik</button>
      @if (uses().length) {
        <p class="muted">Usunąć można tylko plik, którego nie używa żadna wersja ani osoba.</p>
      }
    } @else if (detail.isLoading()) {
      <p class="muted">Wczytywanie…</p>
    }
  `,
})
export class MediaDetails {
  readonly code = input.required<string>();
  readonly changedFile = output<void>();
  readonly deleted = output<void>();

  private readonly api = inject(Api);
  private readonly ask = inject(Ask);
  private readonly previews = inject(MediaPreviews);
  private readonly dictionaries = inject(Dictionaries);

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
      return file?.status === 'ready' ? { code: file.code, kind: file.kind } : undefined;
    },
    loader: ({ params: { code, kind } }) => this.previews.get(code, kind),
  });

  protected readonly kindName = computed(() => nameOf(MEDIA_KINDS, this.file()?.kind ?? ''));
  protected readonly statusName = computed(() => nameOf(MEDIA_STATES, this.file()?.status ?? ''));
  protected readonly size = computed(() => fileSize(this.file()?.sizeBytes));
  protected readonly timed = computed(() => ['audio', 'video'].includes(this.file()?.kind ?? ''));
  protected readonly languages = computed(() => (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []));
  protected readonly uses = computed(() => (this.usage.hasValue() ? this.usage.value().map(use) : []));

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
  protected readonly changed = computed(() => !sameTexts(this.texts(), this.stored()));

  protected readonly busy = signal(false);
  protected readonly error = linkedSignal<unknown, unknown>({ source: this.code, computation: () => null });

  constructor() {
    // A file that is still being processed is asked about until it is ready.
    effect(onCleanup => {
      const file = this.file();
      if (!file || file.status === 'ready' || file.status === 'failed') return;
      const timer = setTimeout(() => {
        this.detail.reload();
        this.changedFile.emit();
      }, POLL_MS);
      onCleanup(() => clearTimeout(timer));
    });
  }

  protected edit(change: Partial<Texts>): void {
    this.texts.update(texts => ({ ...texts, ...change }));
  }

  protected save(): Promise<void> {
    const { alt, caption, transcript } = this.texts();
    const body = { alt: alt.trim() || undefined, caption: caption.trim() || undefined, transcript: transcript.trim() || undefined };
    return this.run(() => ok(this.api.put('/v1/media/{code}/texts/{language}', { params: { path: this.place() }, body })));
  }

  protected async putSubtitles(field: HTMLInputElement): Promise<void> {
    const file = field.files?.[0];
    field.value = '';
    if (!file) return;
    const { code, language } = this.place();
    // The type of a .vtt file is unknown to some systems.
    const typed = new File([file], file.name, { type: 'text/vtt' });
    await this.run(() => this.api.upload('PUT', `/v1/media/${code}/texts/${language}/subtitles`, typed));
  }

  protected dropSubtitles(): Promise<void> {
    return this.run(() => ok(this.api.delete('/v1/media/{code}/texts/{language}/subtitles', { params: { path: this.place() } })));
  }

  protected async remove(): Promise<void> {
    const answer = await this.ask.ask({ title: 'Usunąć plik?', text: 'Pliku nie da się przywrócić.', action: 'Usuń', danger: true });
    if (answer === null) return;
    this.busy.set(true);
    this.error.set(null);
    try {
      await ok(this.api.delete('/v1/media/{code}', { params: { path: { code: this.code() } } }));
      this.deleted.emit();
    } catch (error) {
      this.error.set(error);
    } finally {
      this.busy.set(false);
    }
  }

  private place = () => ({ code: this.code(), language: this.language() });

  private async run(work: () => Promise<unknown>): Promise<void> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await work();
      this.detail.reload();
      this.changedFile.emit();
    } catch (error) {
      this.error.set(error);
    } finally {
      this.busy.set(false);
    }
  }
}

function use(item: Schemas['WhereUsedItem']): { title: string; link: string[] | null } {
  const title = `${item.title || 'Bez tytułu'}${item.language ? ` (${item.language.toUpperCase()})` : ''}`;
  if (item.contentId && item.versionId) return { title, link: ['/materials', item.contentId, item.versionId] };
  if (item.courseId && item.versionId) return { title, link: ['/courses', item.courseId, item.versionId] };
  return { title, link: null };
}
