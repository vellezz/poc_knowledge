import { Component, computed, inject, input, output, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Dictionaries } from './dictionaries';
import { Icon } from './icon';
import { languageName, newestOf, type VersionLike } from './labels';
import { type Device, Layout } from './layout';
import { Permissions } from './permissions';
import { Popup } from './popup';
import { Ask } from './ui';

type Permission = 'write' | 'review' | 'publish';

interface Step {
  label: string;
  /** The transitions of the service it takes, one after another. */
  actions: string[];
  needs: Permission[];
  title: string;
  text?: string;
  confirm?: string;
  comment?: 'optional' | 'required';
  main?: boolean;
  danger?: boolean;
}

export interface Transition {
  actions: string[];
  comment: string;
}

const OPEN = ['draft', 'in_review', 'approved'];

const DEVICES: { code: Device; label: string }[] = [
  { code: 'pc', label: 'Komputer' },
  { code: 'tablet', label: 'Tablet' },
  { code: 'phone', label: 'Telefon' },
];

/** The bar over an edited version of a material or a course: languages, the state in words and the next step. */
@Component({
  selector: 'app-version-bar',
  imports: [RouterLink, Icon, Popup],
  host: { '(document:keydown.escape)': 'layout.previewing.set(false)' },
  template: `
    @if (layout.previewing()) {
      <header class="bar looking">
        <button type="button" class="back-button" (click)="layout.previewing.set(false)"><app-icon name="back" />Wróć do edycji</button>
        <div class="segments" role="group" aria-label="Urządzenie">
          @for (device of devices; track device.code) {
            <button type="button" [attr.aria-pressed]="layout.device() === device.code" (click)="layout.device.set(device.code)">{{ device.label }}</button>
          }
        </div>
        <span class="soft">Tak zobaczy to czytelnik</span>
      </header>
    } @else {
      <header class="bar">
        <a class="button quiet" [routerLink]="back()"><app-icon name="back" />{{ list() }}</a>
        <div class="segments" role="group" aria-label="Język">
          @for (option of languages(); track option.code) {
            @if (option.version; as other) {
              <a [routerLink]="[back(), owner(), other.id]" [attr.aria-current]="option.code === version().language ? 'true' : null">{{ option.name }}</a>
            } @else if (can('write')) {
              <button type="button" [disabled]="busy()" (click)="create.emit(option.code)">Dodaj {{ option.name.toLowerCase() }}</button>
            }
          }
        </div>
        <div class="state" role="status">
          <span [class]="'badge ' + tone()">{{ state()[0] }}</span>
          <span class="soft small">{{ status() || state()[1] }}</span>
        </div>
        @if (saveFailed()) {
          <button type="button" [disabled]="busy()" (click)="save.emit()">Zapisz</button>
        }
        <button type="button" class="quiet" (click)="history.emit()">Historia zmian</button>
        <button type="button" (click)="layout.previewing.set(true)"><app-icon name="eye" />Podgląd</button>
        @if (hasMore()) {
          <button #moreButton type="button" class="quiet" (click)="more.open(moreButton.getBoundingClientRect(), true)">Więcej</button>
        }
        @for (step of steps(); track step.label) {
          <button type="button" [class.primary]="step.main" [class.danger]="step.danger" [disabled]="busy()" [attr.data-left]="left(step) || null" [title]="left(step) ? 'Zanim to zrobisz, zostało do uzupełnienia: ' + left(step) : ''" (click)="start(step)">{{ step.label }}</button>
        }
        @if (renewable()) {
          <button type="button" class="primary" [disabled]="busy()" (click)="create.emit(version().language)">Zmień</button>
        } @else if (newer(); as draft) {
          <a class="button primary" [routerLink]="[back(), owner(), draft.id]">Otwórz nowszy szkic</a>
        }
      </header>
      <app-popup #more label="Więcej" look="menu">
        @if (editable()) {
          <button type="button" [disabled]="!dirty() || busy()" (click)="more.close(); save.emit()">Zapisz teraz<small>Ctrl S</small></button>
        }
        @if (discardable()) {
          <button type="button" class="danger" [disabled]="busy()" (click)="more.close(); confirmDiscard()">Porzuć szkic</button>
        }
        @if (can('delete')) {
          <button type="button" class="danger" [disabled]="busy()" (click)="more.close(); confirmRemove()">{{ course() ? 'Usuń kurs' : 'Usuń materiał' }}</button>
        }
      </app-popup>
    }
  `,
})
export class VersionBar {
  readonly back = input.required<string>();
  readonly owner = input.required<string>();
  readonly title = input.required<string>();
  readonly version = input.required<VersionLike>();
  readonly versions = input<readonly VersionLike[]>([]);
  /** Those who will see it once it is published. */
  readonly readers = input('');
  readonly editable = input(false);
  readonly dirty = input(false);
  readonly busy = input(false);
  /** What is happening to the changes; empty when there is nothing to say. */
  readonly status = input('');
  readonly saveFailed = input(false);
  /** How many things are missing before the review, and before the publication. */
  readonly missing = input({ review: 0, publish: 0 });
  readonly incomplete = output<void>();
  readonly save = output<void>();
  readonly act = output<Transition>();
  /** The language of a version to create from this one. */
  readonly create = output<string>();
  readonly discard = output<void>();
  readonly remove = output<void>();
  readonly history = output<void>();

  protected readonly layout = inject(Layout);
  private readonly ask = inject(Ask);
  private readonly dictionaries = inject(Dictionaries);
  private readonly permissions = inject(Permissions);
  protected readonly more = viewChild<Popup>('more');

  protected readonly devices = DEVICES;
  protected can = (permission: 'write' | 'delete') => this.permissions.can(permission);

  protected readonly course = computed(() => this.back() === '/courses');
  protected readonly list = computed(() => (this.course() ? 'Kursy' : 'Materiały'));

  /** Versions of the language on the screen, the newest first. */
  private readonly line = computed(() =>
    this.versions()
      .filter(({ language }) => language === this.version().language)
      .sort((a, b) => (b.versionNo ?? 0) - (a.versionNo ?? 0)),
  );
  private readonly replaces = computed(() => this.line().some(({ id, state }) => id !== this.version().id && state === 'published'));
  protected readonly newer = computed(() => (OPEN.includes(this.version().state) ? undefined : this.line().find(({ state }) => OPEN.includes(state))));
  protected readonly renewable = computed(() => !OPEN.includes(this.version().state) && !this.newer() && this.can('write'));
  protected readonly discardable = computed(() => this.version().state === 'draft' && this.versions().length > 1 && this.can('write'));
  protected readonly hasMore = computed(() => this.editable() || this.discardable() || this.can('delete'));

  protected readonly languages = computed(() =>
    (this.dictionaries.languages.hasValue() ? this.dictionaries.languages.value() : []).map(({ code, name }) => ({
      code,
      name: languageName(code, name),
      version: newestOf(this.versions(), code),
    })),
  );

  protected readonly state = computed(() => {
    const before = this.replaces() ? 'Czytelnicy widzą na razie poprzednią wersję.' : 'Czytelnicy jeszcze tego nie widzą.';
    switch (this.version().state) {
      case 'draft':
        return ['Szkic', before];
      case 'in_review':
        return ['Czeka na sprawdzenie', this.permissions.can('review') ? 'Możesz sprawdzić i opublikować.' : before];
      case 'approved':
        return ['Sprawdzone', this.permissions.can('publish') ? 'Możesz opublikować.' : before];
      case 'published':
        return ['Opublikowane', 'Czytelnicy widzą dokładnie to.'];
      default:
        return ['Wycofane', this.replaces() ? 'Czytelnicy widzą inną wersję.' : 'Czytelnicy tego nie widzą.'];
    }
  });

  protected readonly tone = computed(() => ({ draft: 'draft', in_review: 'review', approved: 'approved', published: 'published' })[this.version().state] ?? 'withdrawn');

  protected readonly steps = computed(() => this.allSteps().filter(({ needs }) => needs.every(permission => this.permissions.can(permission))));

  private allSteps(): Step[] {
    const seen = `Od razu zobaczą to ${this.readers() || 'czytelnicy'}.${this.replaces() ? ' Zastąpi obecną wersję.' : ''}`;
    const publish = (actions: string[], needs: Permission[], text = seen): Step => ({
      label: 'Opublikuj',
      actions,
      needs,
      title: `Opublikować „${this.title() || 'Bez tytułu'}”?`,
      text,
      main: true,
    });
    switch (this.version().state) {
      case 'draft':
        return [
          {
            label: 'Poproś o sprawdzenie',
            confirm: 'Poproś',
            actions: ['submit'],
            needs: ['write'],
            title: 'Poprosić o sprawdzenie?',
            text: 'Trafi na listę „Do zrobienia” osób, które mogą to sprawdzić. Ty też możesz to potem zrobić.',
            comment: 'optional',
            main: !this.permissions.can('publish'),
          },
          publish(['submit', 'approve', 'publish'], ['write', 'review', 'publish'], `${seen} Nikt inny tego nie sprawdzał. W historii zapiszemy, że sprawdzasz i publikujesz Ty.`),
        ];
      case 'in_review':
        return [
          {
            label: 'Odeślij z uwagami',
            confirm: 'Odeślij',
            actions: ['reject'],
            needs: ['review'],
            title: 'Odesłać z uwagami?',
            text: 'Tekst wróci do szkicu razem z Twoimi uwagami.',
            comment: 'required',
          },
          ...(this.permissions.can('publish')
            ? [publish(['approve', 'publish'], ['review'])]
            : [{ label: 'Zatwierdź', actions: ['approve'], needs: ['review'], title: 'Zatwierdzić?', text: 'Opublikuje to osoba, która ma do tego prawo.', comment: 'optional', main: true } satisfies Step]),
        ];
      case 'approved':
        return [
          { label: 'Wróć do szkicu', actions: ['send_back'], needs: ['publish'], title: 'Wrócić do szkicu?', text: 'Po zmianach tekst trzeba będzie sprawdzić jeszcze raz.', comment: 'optional' },
          publish(['publish'], ['publish']),
        ];
      case 'published':
        return [{ label: 'Wycofaj', actions: ['withdraw'], needs: ['publish'], title: 'Wycofać?', text: 'Czytelnicy przestaną to widzieć.', comment: 'optional', danger: true }];
      default:
        return [];
    }
  }

  /** How many things the step still waits for. */
  protected left(step: Step): number {
    return step.actions.includes('publish') ? this.missing().publish : step.actions.includes('submit') ? this.missing().review : 0;
  }

  protected async start(step: Step): Promise<void> {
    if (this.left(step)) return this.incomplete.emit();
    const { title, text, label, confirm, danger, comment } = step;
    const answer = await this.ask.ask({ title, text, action: confirm ?? label, danger, comment });
    if (answer !== null) this.act.emit({ actions: step.actions, comment: answer });
  }

  protected async confirmDiscard(): Promise<void> {
    const answer = await this.ask.ask({
      title: 'Porzucić szkic?',
      text: 'Szkic zniknie na zawsze. Pozostałe wersje zostaną bez zmian.',
      action: 'Porzuć',
      danger: true,
    });
    if (answer !== null) this.discard.emit();
  }

  protected async confirmRemove(): Promise<void> {
    const answer = await this.ask.ask({
      ...(this.course()
        ? { title: 'Usunąć kurs?', text: 'Kurs zniknie razem ze wszystkimi wersjami językowymi. Materiały z lekcji zostaną.' }
        : { title: 'Usunąć materiał?', text: 'Materiał zniknie razem ze wszystkimi wersjami językowymi, także opublikowanymi.' }),
      action: 'Usuń',
      danger: true,
    });
    if (answer !== null) this.remove.emit();
  }
}
