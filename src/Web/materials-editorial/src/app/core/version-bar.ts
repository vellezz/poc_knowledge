import { Component, computed, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Dictionaries } from './dictionaries';
import { newestOf, type VersionLike } from './labels';
import { Ask, StateBadge } from './ui';

interface Action {
  code: string;
  label: string;
  title: string;
  text?: string;
  comment: 'optional' | 'required';
  main?: boolean;
  danger?: boolean;
}

const ACTIONS: Record<string, Action[]> = {
  draft: [{ code: 'submit', label: 'Wyślij do recenzji', title: 'Wysłać do recenzji?', comment: 'optional', main: true }],
  in_review: [
    { code: 'reject', label: 'Odrzuć', title: 'Odrzucić wersję?', text: 'Wersja wróci do szkicu z Twoim komentarzem.', comment: 'required', danger: true },
    { code: 'approve', label: 'Zatwierdź', title: 'Zatwierdzić wersję?', comment: 'optional', main: true },
  ],
  approved: [
    { code: 'send_back', label: 'Cofnij do szkicu', title: 'Cofnąć do szkicu?', comment: 'optional' },
    { code: 'publish', label: 'Opublikuj', title: 'Opublikować wersję?', text: 'Zastąpi wersję opublikowaną teraz w tym języku.', comment: 'optional', main: true },
  ],
  published: [
    { code: 'withdraw', label: 'Wycofaj', title: 'Wycofać wersję?', text: 'Czytelnicy stracą do niej dostęp.', comment: 'optional', danger: true },
  ],
};

export interface Transition {
  action: string;
  comment: string;
}

/** The bar over an edited version of a material or a course: title, state, languages, saving and the workflow. */
@Component({
  selector: 'app-version-bar',
  imports: [RouterLink, StateBadge],
  template: `
    <div class="version-bar">
      <a class="back" [routerLink]="back()" aria-label="Wróć do listy">‹</a>
      <input #box class="title" aria-label="Tytuł" placeholder="Tytuł" maxlength="300" [readonly]="!editable()" [value]="title()" (input)="titleChange.emit(box.value)" />
      <span class="info">{{ kind() }} · wersja {{ version()?.versionNo }}</span>
      <app-state [state]="version()?.state" [stale]="stale()" />
      <span class="info" role="status">{{ status() }}</span>
      <span class="grow"></span>
      <div class="languages" role="group" aria-label="Język">
        @for (option of languages(); track option.code) {
          @if (option.version; as other) {
            <a [routerLink]="[back(), owner(), other.id]" [attr.aria-current]="option.code === version()?.language ? 'true' : null">{{ option.code.toUpperCase() }}</a>
          } @else {
            <button type="button" [disabled]="busy()" [attr.aria-label]="'Utwórz wersję: ' + option.name" (click)="create.emit(option.code)">+ {{ option.code.toUpperCase() }}</button>
          }
        }
      </div>
      @if (editable()) {
        <button type="button" [disabled]="!dirty() || busy()" (click)="save.emit()">Zapisz</button>
      }
      @if (renewable()) {
        <button type="button" [disabled]="busy()" (click)="create.emit(version()!.language)">Nowa wersja</button>
      }
      @for (action of actions(); track action.code) {
        <button type="button" [class.primary]="action.main" [class.danger]="action.danger" [disabled]="busy()" (click)="start(action)">{{ action.label }}</button>
      }
    </div>
  `,
})
export class VersionBar {
  readonly back = input.required<string>();
  readonly owner = input.required<string>();
  readonly kind = input.required<string>();
  readonly title = input.required<string>();
  readonly version = input<VersionLike>();
  readonly versions = input<readonly VersionLike[]>([]);
  readonly stale = input(false);
  readonly editable = input(false);
  readonly dirty = input(false);
  readonly busy = input(false);
  readonly status = input('');
  readonly titleChange = output<string>();
  readonly save = output<void>();
  readonly act = output<Transition>();
  /** The language of a version to create from this one. */
  readonly create = output<string>();

  private readonly ask = inject(Ask);
  private readonly dictionaries = inject(Dictionaries);

  protected readonly actions = computed(() => ACTIONS[this.version()?.state ?? ''] ?? []);
  protected readonly languages = computed(() =>
    (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []).map(({ code, name }) => ({
      code,
      name,
      version: newestOf(this.versions(), code),
    })),
  );
  protected readonly renewable = computed(() => {
    const version = this.version();
    return !!version && ['published', 'withdrawn'].includes(version.state) && newestOf(this.versions(), version.language)?.id === version.id;
  });

  protected async start(action: Action): Promise<void> {
    const comment = await this.ask.ask({ title: action.title, text: action.text, action: action.label, danger: action.danger, comment: action.comment });
    if (comment !== null) this.act.emit({ action: action.code, comment });
  }
}
