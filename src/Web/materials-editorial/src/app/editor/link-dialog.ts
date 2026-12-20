import { Component, computed, debounced, inject, input, linkedSignal, resource, signal, viewChild } from '@angular/core';
import { Api, ok } from '../core/api';
import { messageFrom } from '../core/api-error';
import { Dictionaries } from '../core/dictionaries';
import { CONTENT_TYPES, nameOf, titleOf } from '../core/labels';
import { Dialog, Problem } from '../core/ui';
import type { Place } from './blocks';
import type { LinkKind } from './body';

export interface PickedLink {
  kind: LinkKind;
  target: string;
  text: string;
}

export interface SourceRef {
  code: string;
  text: string;
}

export type LinkWindow = 'link' | 'term' | 'cite';

interface Target {
  kind: LinkKind;
  target: string;
  label: string;
  note: string;
}

const MAX_SHOWN = 6;

/** An address typed or pasted, also without "https://". */
export function addressIn(text: string): string | null {
  const typed = text.trim();
  if (!typed || /\s/.test(typed)) return null;
  const address = /^[a-z][a-z0-9+.-]*:/i.test(typed) ? typed : /^[^/]+\.[a-z]{2,}([/?#]|$)/i.test(typed) ? `https://${typed}` : '';
  return address.startsWith('https://') && URL.canParse(address) ? address : null;
}

/** Windows for a link, an explained word and a source. */
@Component({
  selector: 'app-link-dialog',
  imports: [Dialog, Problem],
  template: `
    <app-dialog [title]="heading()">
      @if (opened()) {
        <form (submit)="$event.preventDefault(); submit()">
          @switch (window()) {
            @case ('link') {
              <label>Tekst<input #words required [value]="text()" (input)="text.set(words.value)" /></label>
              <label>Dokąd prowadzi
                <input #box autofocus autocomplete="off" required placeholder="Wklej adres albo wpisz tytuł" [value]="query()" (input)="query.set(box.value)" />
                <small>Strona w internecie, inny materiał albo miejsce w tym tekście.</small>
              </label>
              <app-problem [error]="contents.error()" />
              <div class="choices" role="group" aria-label="Podpowiedzi">
                @for (option of options(); track option.kind + option.target) {
                  <button type="button" [attr.aria-pressed]="option === chosen()" (click)="chosen.set(option)">{{ option.label }}<small>{{ option.note }}</small></button>
                } @empty {
                  @if (query().trim()) {
                    <p class="soft">{{ contents.isLoading() ? 'Szukam…' : 'Nic takiego nie ma. Adres strony musi zaczynać się od https://.' }}</p>
                  }
                }
              </div>
            }
            @case ('term') {
              <p>Po dotknięciu słowa czytelnik zobaczy wyjaśnienie ze słownika.</p>
              <label>Tekst<input #words required [value]="text()" (input)="text.set(words.value)" /></label>
              <label>Pojęcie<input #box type="search" autocomplete="off" placeholder="Szukaj w słowniku" [value]="query()" (input)="query.set(box.value)" /></label>
              <div class="choices" role="group" aria-label="Pojęcia">
                @for (option of options(); track option.target) {
                  <button type="button" [attr.aria-pressed]="option === chosen()" (click)="chosen.set(option)">{{ option.label }}<small>{{ option.note }}</small></button>
                } @empty {
                  <p class="soft">{{ terms.isLoading() ? 'Wczytywanie…' : (termsError() ?? 'Nie ma takiego pojęcia. Dodasz je w Słownikach.') }}</p>
                }
              </div>
            }
            @case ('cite') {
              <p>W tekście pojawi się numer źródła.</p>
              <div class="choices" role="group" aria-label="Źródła">
                @for (option of options(); track option.target) {
                  <button type="button" [attr.aria-pressed]="option === chosen()" (click)="chosen.set(option)">{{ option.label }}</button>
                }
              </div>
              <label>Nowe źródło<textarea #fresh rows="2" placeholder="Autor, tytuł, rok" [value]="newSource()" (input)="newSource.set(fresh.value)"></textarea></label>
            }
          }
          <div class="row end">
            <button type="button" (click)="close()">Anuluj</button>
            <button type="submit" class="primary" [disabled]="!ready()">{{ action() }}</button>
          </div>
        </form>
      }
    </app-dialog>
  `,
})
export class LinkDialog {
  readonly language = input('pl');
  readonly sources = input<readonly SourceRef[]>([]);

  private readonly api = inject(Api);
  private readonly dictionaries = inject(Dictionaries);
  private readonly dialog = viewChild.required(Dialog);
  private answer: ((picked: PickedLink | null) => void) | null = null;
  private places: readonly Place[] = [];

  protected readonly opened = signal(false);
  protected readonly window = signal<LinkWindow>('link');
  protected readonly editing = signal(false);
  protected readonly text = signal('');
  protected readonly query = signal('');
  protected readonly newSource = signal('');
  private readonly settled = debounced(this.query, 300);

  protected readonly heading = computed(() => ({ link: this.editing() ? 'Zmień link' : 'Dodaj link', term: 'Wyjaśnij pojęcie', cite: 'Dodaj źródło' })[this.window()]);
  protected readonly action = computed(() => ({ link: this.editing() ? 'Zapisz link' : 'Dodaj link', term: 'Dodaj wyjaśnienie', cite: 'Dodaj źródło' })[this.window()]);

  protected readonly contents = resource({
    params: () => (this.opened() && this.window() === 'link' && this.settled.value().trim() && !addressIn(this.settled.value()) ? this.settled.value().trim() : undefined),
    loader: async ({ params: q, abortSignal }) =>
      (await ok(this.api.get('/v1/materials/editorial/contents', { params: { query: { q, limit: MAX_SHOWN } }, signal: abortSignal }))).items,
  });
  protected readonly terms = resource({
    params: () => (this.opened() && this.window() === 'term' ? this.language() : undefined),
    loader: ({ params }) => this.dictionaries.terms(params),
  });
  protected readonly termsError = computed(() => (this.terms.error() ? messageFrom(this.terms.error()) : null));

  protected readonly options = computed<Target[]>(() => {
    const query = this.query().trim().toLowerCase();
    const fits = (label: string) => label.toLowerCase().includes(query);
    if (this.window() === 'cite') return this.sources().map(({ code, text }, index) => ({ kind: 'cite', target: code, label: `${index + 1}. ${text || 'Źródło bez opisu'}`, note: '' }));
    if (this.window() === 'term') {
      const terms = this.terms.hasValue() ? this.terms.value() : [];
      return terms.filter(({ name }) => fits(name)).map(({ code, name, definition }) => ({ kind: 'term', target: code, label: name, note: definition }));
    }
    const address = addressIn(this.query());
    if (address) return [{ kind: 'url', target: address, label: address, note: 'Strona w internecie' }];
    const places = this.places.filter(({ id, label }) => fits(label) || `#${id}`.includes(query)).slice(0, MAX_SHOWN);
    const contents = query && this.contents.hasValue() ? this.contents.value() : [];
    return [
      ...places.map<Target>(({ id, label }) => ({ kind: 'place', target: id, label, note: 'Miejsce w tym tekście' })),
      ...contents.map<Target>(content => ({ kind: 'content', target: content.id, label: titleOf(content.versions), note: `Inny materiał, ${nameOf(CONTENT_TYPES, content.type).toLowerCase()}` })),
    ];
  });
  /** Taken for granted when there is no other, or when its name was typed in full. */
  protected readonly chosen = linkedSignal<Target[], Target | null>({
    source: this.options,
    computation: (options, previous) => {
      const kept = options.find(({ kind, target }) => kind === previous?.value?.kind && target === previous.value.target);
      const typed = options.find(({ label }) => label.toLowerCase() === this.query().trim().toLowerCase());
      return kept ?? typed ?? (options.length === 1 && this.window() !== 'cite' ? options[0] : null);
    },
  });
  protected readonly ready = computed(() => (this.window() === 'cite' ? !!this.newSource().trim() || !!this.chosen() : !!this.chosen() && !!this.text().trim()));

  /** Answers with a link, or with null when the window was closed. A new source comes with a code and its description as the text. */
  pick(window: LinkWindow, { text = '', query = '', places = [] as readonly Place[], editing = false } = {}): Promise<PickedLink | null> {
    this.places = places;
    this.window.set(window);
    this.text.set(text);
    this.query.set(query);
    this.newSource.set('');
    this.editing.set(editing);
    this.opened.set(true);
    return new Promise(resolve => {
      this.answer = resolve;
      this.dialog().open(() => this.finish(null));
    });
  }

  protected submit(): void {
    if (!this.ready()) return;
    const chosen = this.chosen();
    if (this.window() === 'cite' && this.newSource().trim()) this.finish({ kind: 'cite', target: '', text: this.newSource().trim() });
    else if (chosen) this.finish({ kind: chosen.kind, target: chosen.target, text: this.text().trim() });
    this.close();
  }

  protected close(): void {
    this.dialog().close();
  }

  private finish(picked: PickedLink | null): void {
    this.answer?.(picked);
    this.answer = null;
    this.opened.set(false);
  }
}
