import { Component, computed, type ElementRef, inject, input, output, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Dictionaries } from './dictionaries';
import { newestOf, STATES, type VersionLike } from './labels';
import { Permissions } from './permissions';
import { Ask, StateBadge } from './ui';

interface Action {
  code: string;
  label: string;
  title: string;
  text?: string;
  comment: 'optional' | 'required';
  main?: boolean;
  danger?: boolean;
  needs: 'write' | 'review' | 'publish';
}

const ACTIONS: Record<string, Action[]> = {
  draft: [{ code: 'submit', label: 'Wyślij do recenzji', title: 'Wysłać do recenzji?', comment: 'optional', main: true, needs: 'write' }],
  in_review: [
    { code: 'reject', label: 'Odrzuć', title: 'Odrzucić wersję?', text: 'Wersja wróci do szkicu z Twoim komentarzem.', comment: 'required', danger: true, needs: 'review' },
    { code: 'approve', label: 'Zatwierdź', title: 'Zatwierdzić wersję?', comment: 'optional', main: true, needs: 'review' },
  ],
  approved: [
    { code: 'send_back', label: 'Cofnij do szkicu', title: 'Cofnąć do szkicu?', comment: 'optional', needs: 'publish' },
    { code: 'publish', label: 'Opublikuj', title: 'Opublikować wersję?', text: 'Zastąpi wersję opublikowaną teraz w tym języku.', comment: 'optional', main: true, needs: 'publish' },
  ],
  published: [
    { code: 'withdraw', label: 'Wycofaj', title: 'Wycofać wersję?', text: 'Czytelnicy stracą do niej dostęp.', comment: 'optional', danger: true, needs: 'publish' },
  ],
};

export interface Transition {
  action: string;
  comment: string;
}

/** Something a version needs before the next step, and the place on the screen where it is given. */
export interface Gap {
  text: string;
  place: string;
  /** Needed only for publication, so it does not hold the review. */
  later?: boolean;
}

/** The bar over an edited version of a material or a course: title, state, languages, saving and the workflow. */
@Component({
  selector: 'app-version-bar',
  imports: [RouterLink, StateBadge],
  template: `
    <div class="version-bar">
      <a class="back" [routerLink]="back()" aria-label="Wróć do listy">‹</a>
      <input #box #titleBox class="title" aria-label="Tytuł" placeholder="Tytuł" maxlength="300" [readonly]="!editable()" [value]="title()" (input)="titleChange.emit(box.value)" />
      @if (line().length > 1) {
        <span class="info">{{ kind() }}</span>
        <select #picked class="versions" aria-label="Wersja" (change)="open(picked)">
          @for (one of line(); track one.id) {
            <option [value]="one.id" [selected]="one.id === version()?.id">wersja {{ one.versionNo }} · {{ stateName(one.state) }}</option>
          }
        </select>
      } @else {
        <span class="info">{{ kind() }} · wersja {{ version()?.versionNo }}</span>
      }
      <app-state [state]="version()?.state" [stale]="stale()" />
      <span class="info" role="status">{{ status() }}</span>
      @if (gaps().length) {
        <button #gapsButton type="button" class="gaps" popovertarget="version-gaps">Do uzupełnienia: {{ gaps().length }}</button>
        <div id="version-gaps" class="more" popover>
          <strong>Przed publikacją potrzeba jeszcze</strong>
          @for (gap of gaps(); track gap.text) {
            <button type="button" popovertarget="version-gaps" (click)="show(gap)">{{ gap.text }}</button>
          }
        </div>
      }
      <span class="grow"></span>
      <div class="languages" role="group" aria-label="Język">
        @for (option of languages(); track option.code) {
          @if (option.version; as other) {
            <a [routerLink]="[back(), owner(), other.id]" [attr.aria-current]="option.code === version()?.language ? 'true' : null">{{ option.code.toUpperCase() }}</a>
          } @else if (can('write')) {
            <button type="button" [disabled]="busy()" [attr.aria-label]="'Utwórz wersję: ' + option.name" (click)="create.emit(option.code)">+ {{ option.code.toUpperCase() }}</button>
          }
        }
      </div>
      <button type="button" [attr.aria-pressed]="preview()" (click)="previewChange.emit(!preview())">{{ preview() ? 'Zamknij podgląd' : 'Podgląd' }}</button>
      @if (comparison(); as pair) {
        <a class="button" [routerLink]="[back(), owner(), 'compare']" [queryParams]="pair">Porównaj</a>
      }
      @if (editable()) {
        <button type="button" [disabled]="!dirty() || busy()" (click)="save.emit()">Zapisz</button>
      }
      @if (renewable()) {
        <button type="button" [disabled]="busy()" (click)="create.emit(version()!.language)">Nowa wersja</button>
      }
      @for (action of actions(); track action.code) {
        <button type="button" [class.primary]="action.main" [class.danger]="action.danger" [disabled]="busy()" (click)="start(action)">{{ action.label }}</button>
      }
      @if (discardable() || can('delete')) {
        <button type="button" popovertarget="version-more">Więcej</button>
        <div id="version-more" class="more" popover>
          @if (discardable()) {
            <button type="button" class="danger" popovertarget="version-more" [disabled]="busy()" (click)="confirmDiscard()">Porzuć szkic</button>
          }
          @if (can('delete')) {
            <button type="button" class="danger" popovertarget="version-more" [disabled]="busy()" (click)="confirmRemove()">{{ removal().label }}</button>
          }
        </div>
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
  readonly missing = input<readonly Gap[]>([]);
  /** The place of a gap to show. */
  readonly fill = output<string>();
  readonly titleChange = output<string>();
  readonly save = output<void>();
  readonly act = output<Transition>();
  /** The language of a version to create from this one. */
  readonly create = output<string>();
  readonly discard = output<void>();
  readonly remove = output<void>();
  readonly preview = input(false);
  readonly previewChange = output<boolean>();

  private readonly titleBox = viewChild.required<ElementRef<HTMLInputElement>>('titleBox');
  private readonly gapsButton = viewChild<ElementRef<HTMLButtonElement>>('gapsButton');

  private readonly ask = inject(Ask);
  private readonly dictionaries = inject(Dictionaries);

  private readonly permissions = inject(Permissions);
  private readonly router = inject(Router);

  protected can = (permission: 'write' | 'delete') => this.permissions.can(permission);
  protected stateName = (state: string) => STATES[state]?.label.toLowerCase() ?? state;

  protected readonly actions = computed(() => (ACTIONS[this.version()?.state ?? ''] ?? []).filter(action => this.permissions.can(action.needs)));
  protected readonly gaps = computed<readonly Gap[]>(() =>
    ['draft', 'in_review', 'approved'].includes(this.version()?.state ?? '')
      ? [...(this.title().trim() ? [] : [{ text: 'Wpisz tytuł', place: 'title' }]), ...this.missing()]
      : [],
  );
  /** Versions of the language on the screen, the newest first. */
  protected readonly line = computed(() =>
    this.versions()
      .filter(({ language }) => language === this.version()?.language)
      .sort((a, b) => (b.versionNo ?? 0) - (a.versionNo ?? 0)),
  );
  /** This version against the published one, or else against the one before it. */
  protected readonly comparison = computed(() => {
    const version = this.version();
    const others = this.line().filter(({ id }) => id !== version?.id);
    const other = others.find(({ state }) => state === 'published') ?? others.find(({ versionNo }) => (versionNo ?? 0) < (version?.versionNo ?? 0)) ?? others[0];
    if (!version || !other) return null;
    const older = (other.versionNo ?? 0) < (version.versionNo ?? 0);
    return older ? { left: other.id, right: version.id } : { left: version.id, right: other.id };
  });
  protected readonly discardable = computed(() => this.version()?.state === 'draft' && this.versions().length > 1 && this.can('write'));
  protected readonly removal = computed(() =>
    this.back() === '/courses'
      ? { label: 'Usuń kurs', text: 'Kurs zniknie razem ze wszystkimi wersjami językowymi. Materiały z lekcji zostaną.' }
      : { label: 'Usuń materiał', text: 'Materiał zniknie razem ze wszystkimi wersjami językowymi, także opublikowanymi.' },
  );
  protected readonly languages = computed(() =>
    (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []).map(({ code, name }) => ({
      code,
      name,
      version: newestOf(this.versions(), code),
    })),
  );
  /** A language has one open version at a time; an older version can be taken up again. */
  protected readonly renewable = computed(
    () =>
      ['published', 'withdrawn'].includes(this.version()?.state ?? '') &&
      this.can('write') &&
      !this.line().some(({ state }) => ['draft', 'in_review', 'approved'].includes(state)),
  );

  protected show({ place }: Gap): void {
    if (place === 'title') this.titleBox().nativeElement.focus();
    else this.fill.emit(place);
  }

  protected async open(box: HTMLSelectElement): Promise<void> {
    const opened = await this.router.navigate([this.back(), this.owner(), box.value]);
    if (opened === false) box.value = this.version()?.id ?? '';
  }

  protected async confirmDiscard(): Promise<void> {
    const answer = await this.ask.ask({
      title: 'Porzucić szkic?',
      text: 'Szkic zniknie bezpowrotnie. Pozostałe wersje zostaną bez zmian.',
      action: 'Porzuć',
      danger: true,
    });
    if (answer !== null) this.discard.emit();
  }

  protected async confirmRemove(): Promise<void> {
    const { label, text } = this.removal();
    const answer = await this.ask.ask({ title: `${label}?`, text, action: 'Usuń', danger: true });
    if (answer !== null) this.remove.emit();
  }

  protected async start(action: Action): Promise<void> {
    if (action.code === 'submit' && this.gaps().some(gap => !gap.later)) return this.gapsButton()?.nativeElement.click();
    const comment = await this.ask.ask({ title: action.title, text: action.text, action: action.label, danger: action.danger, comment: action.comment });
    if (comment !== null) this.act.emit({ action: action.code, comment });
  }
}
