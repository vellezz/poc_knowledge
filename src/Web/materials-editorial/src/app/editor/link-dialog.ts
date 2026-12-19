import { Component, computed, inject, input, resource, signal, viewChild } from '@angular/core';
import { messageFrom } from '../core/api-error';
import { Dictionaries } from '../core/dictionaries';
import { titleOf } from '../core/labels';
import { Dialog } from '../core/ui';
import { ContentPicker } from '../materials/content-picker';
import type { LinkKind } from './body';

export interface PickedLink {
  kind: LinkKind;
  target: string;
  /** What to write when no text was selected. */
  text: string;
}

export interface SourceRef {
  code: string;
  text: string;
}

const KINDS: { kind: LinkKind; label: string }[] = [
  { kind: 'url', label: 'Adres' },
  { kind: 'content', label: 'Materiał' },
  { kind: 'cite', label: 'Źródło' },
  { kind: 'term', label: 'Pojęcie' },
];

@Component({
  selector: 'app-link-dialog',
  imports: [Dialog, ContentPicker],
  template: `
    <app-dialog title="Odnośnik">
      <div class="row" role="group" aria-label="Rodzaj odnośnika">
        @for (option of kinds(); track option.kind) {
          <button type="button" class="chip" [attr.aria-pressed]="kind() === option.kind" (click)="kind.set(option.kind)">{{ option.label }}</button>
        }
      </div>
      @switch (kind()) {
        @case ('url') {
          <form (submit)="$event.preventDefault(); choose('url', url.value.trim(), url.value.trim())">
            <label>Adres (https)<input #url type="url" required pattern="https://.+" placeholder="https://" [value]="address()" /></label>
            <div class="row end"><button type="submit" class="primary">Wstaw odnośnik</button></div>
          </form>
        }
        @case ('content') {
          <button type="button" (click)="chooseContent()">Wybierz materiał…</button>
        }
        @case ('cite') {
          <div class="choices">
            @for (source of sources(); track source.code; let index = $index) {
              <button type="button" (click)="choose('cite', source.code, '' + (index + 1))">{{ index + 1 }}. {{ source.text || source.code }}</button>
            } @empty {
              <p class="muted">Dodaj najpierw źródło w zakładce „Materiał”.</p>
            }
          </div>
        }
        @case ('term') {
          <div class="choices">
            @for (term of termList(); track term.code) {
              <button type="button" (click)="choose('term', term.code, term.name)"><strong>{{ term.name }}</strong></button>
            } @empty {
              <p class="muted">{{ terms.isLoading() ? 'Wczytywanie…' : (termsError() ?? 'Słownik nie ma pojęć w tym języku.') }}</p>
            }
          </div>
        }
      }
    </app-dialog>
    <app-content-picker />
  `,
})
export class LinkDialog {
  readonly language = input('pl');
  readonly sources = input<readonly SourceRef[]>([]);
  readonly citable = input(true);

  private readonly dictionaries = inject(Dictionaries);
  private readonly dialog = viewChild.required(Dialog);
  private readonly contents = viewChild.required(ContentPicker);
  private answer: ((picked: PickedLink | null) => void) | null = null;

  protected readonly kind = signal<LinkKind>('url');
  protected readonly address = signal('');
  protected readonly kinds = computed(() => KINDS.filter(option => this.citable() || option.kind !== 'cite'));
  protected readonly terms = resource({
    params: () => (this.kind() === 'term' ? this.language() : undefined),
    loader: ({ params }) => this.dictionaries.terms(params),
  });
  protected readonly termList = computed(() => (this.terms.hasValue() ? this.terms.value() : []));
  protected readonly termsError = computed(() => (this.terms.error() ? messageFrom(this.terms.error()) : null));

  pick(kind: LinkKind, address = ''): Promise<PickedLink | null> {
    this.kind.set(kind);
    this.address.set(address);
    return new Promise(resolve => {
      this.answer = resolve;
      this.dialog().open(() => this.finish(null));
    });
  }

  protected choose(kind: LinkKind, target: string, text: string): void {
    this.finish({ kind, target, text });
    this.dialog().close();
  }

  protected async chooseContent(): Promise<void> {
    const content = await this.contents().pick();
    if (content) this.choose('content', content.id, titleOf(content.versions));
  }

  private finish(picked: PickedLink | null): void {
    this.answer?.(picked);
    this.answer = null;
  }
}
