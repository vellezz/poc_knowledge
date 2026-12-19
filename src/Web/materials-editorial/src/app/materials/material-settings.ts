import { Component, computed, inject, input, model, resource } from '@angular/core';
import type { Schemas } from '../core/api';
import { ChipPicker } from '../core/chip-picker';
import { type CommonForm, commonForm, commonInput, CommonSettings, numberIn } from '../core/common-settings';
import { Dictionaries } from '../core/dictionaries';
import { EMBED_KINDS } from '../core/labels';

export interface Source {
  code: string;
  text: string;
  url: string;
  doi: string;
}

export interface FollowUp {
  kind: string;
  code: string;
  label: string;
  role: string;
  requiredForCompletion: boolean;
}

export interface MaterialForm extends CommonForm {
  completionPercent: number | null;
  completionMinSec: number | null;
  minAppVersion: string;
  allowOffline: boolean;
  offlineSizeBytes: number | null;
  persons: { personCode: string; role: string }[];
  sources: Source[];
  followUps: FollowUp[];
  requiredQuizCodes: string[];
}

export function materialForm(version: Schemas['VersionDetail']): MaterialForm {
  return {
    ...commonForm(version),
    completionPercent: version.completionPercent ?? null,
    completionMinSec: version.completionMinSec ?? null,
    minAppVersion: version.minAppVersion ?? '',
    allowOffline: version.allowOffline ?? false,
    offlineSizeBytes: version.offlineSizeBytes ?? null,
    persons: version.persons.map(({ personCode, role }) => ({ personCode, role })),
    sources: version.sources.map(({ code, text, url, doi }) => ({ code, text, url: url ?? '', doi: doi ?? '' })),
    followUps: version.followUps.map(({ kind, code, label, role, requiredForCompletion }) => ({
      kind,
      code,
      label: label ?? '',
      role,
      requiredForCompletion: requiredForCompletion ?? false,
    })),
    requiredQuizCodes: version.requiredQuizCodes,
  };
}

/** What is sent on save; a quiz taken out of the text no longer is a condition. */
export function materialInput(form: MaterialForm, bodyMarkdown: string, quizCodes: readonly string[]): Schemas['SaveVersionInput'] {
  return {
    ...form,
    ...commonInput(form),
    bodyMarkdown,
    minAppVersion: form.minAppVersion.trim() || undefined,
    sources: form.sources.map(source => ({ ...source, url: source.url.trim() || undefined, doi: source.doi.trim() || undefined })),
    followUps: form.followUps.map(followUp => ({ ...followUp, label: followUp.label.trim() || undefined })),
    requiredQuizCodes: form.requiredQuizCodes.filter(code => quizCodes.includes(code)),
  };
}

const MAX_PERCENT = 100;

@Component({
  selector: 'app-material-settings',
  imports: [CommonSettings, ChipPicker],
  template: `
    @switch (tab()) {
      @case ('material') {
        <app-common-settings [form]="form()" [language]="language()" [disabled]="disabled()" (formChange)="patch($event)" />
        <app-chip-picker label="Autorzy (podpis)" [options]="persons()" [selected]="withRole('author')" [disabled]="disabled()" (selectedChange)="setPersons('author', $event)" />
        <app-chip-picker label="Recenzenci merytoryczni" [options]="persons()" [selected]="withRole('reviewer')" [disabled]="disabled()" (selectedChange)="setPersons('reviewer', $event)" />
        <fieldset class="plain" [disabled]="disabled()">
          <label class="check"><input #offline type="checkbox" [checked]="form().allowOffline" (change)="patch({ allowOffline: offline.checked })" /> Dostępny offline</label>
          <label>Najstarsza wersja aplikacji<input #app maxlength="20" placeholder="np. 3.2.0" [value]="form().minAppVersion" (input)="patch({ minAppVersion: app.value })" /></label>
          <div class="field">
            <span class="label">Źródła</span>
            @for (source of form().sources; track source.code; let index = $index) {
              <div class="box">
                <strong>{{ index + 1 }}.</strong>
                <label>Opis<textarea #text rows="2" [value]="source.text" (input)="setSource(index, { text: text.value })"></textarea></label>
                <label>Adres<input #url type="url" [value]="source.url" (input)="setSource(index, { url: url.value })" /></label>
                <label>DOI<input #doi [value]="source.doi" (input)="setSource(index, { doi: doi.value })" /></label>
                <button type="button" class="danger" (click)="dropSource(index)">Usuń źródło</button>
              </div>
            }
            <button type="button" (click)="addSource()">Dodaj źródło</button>
          </div>
        </fieldset>
      }
      @case ('completion') {
        <p class="muted">Materiał jest ukończony, gdy spełnione są wszystkie zaznaczone warunki. Co najmniej jeden jest wymagany do publikacji.</p>
        <fieldset class="plain" [disabled]="disabled()">
          <label class="check"><input #reading type="checkbox" [checked]="form().completionPercent !== null" (change)="setReading(reading.checked)" /> Próg czytania</label>
          <div class="pair">
            <label>Procent treści<input #percent type="number" min="1" max="100" [disabled]="form().completionPercent === null" [value]="form().completionPercent ?? ''" (input)="patch({ completionPercent: number(percent) ?? 0 })" /></label>
            <label>Min. czas (s)<input #seconds type="number" min="0" [disabled]="form().completionPercent === null" [value]="form().completionMinSec ?? ''" (input)="patch({ completionMinSec: number(seconds) })" /></label>
          </div>
          <div class="field">
            <span class="label">Wymagane quizy</span>
            @for (code of quizCodes(); track code) {
              <label class="check"><input type="checkbox" [checked]="form().requiredQuizCodes.includes(code)" (change)="toggleQuiz(code)" /> {{ code }}</label>
            } @empty {
              <span class="muted">Wstaw quiz do treści albo do zakładki „Co dalej”.</span>
            }
          </div>
        </fieldset>
      }
      @case ('next') {
        <p class="muted">Przyciski pokazywane po przeczytaniu, w tej kolejności.</p>
        <fieldset class="plain" [disabled]="disabled()">
          @for (item of form().followUps; track $index; let index = $index, first = $first) {
            <div class="box">
              <label>Rodzaj
                <select #kind (change)="setFollowUp(index, { kind: kind.value, requiredForCompletion: false })">
                  @for (option of kinds; track option[0]) {
                    <option [value]="option[0]" [selected]="option[0] === item.kind">{{ option[1] }}</option>
                  }
                </select>
              </label>
              <label>Kod<input #code maxlength="22" [value]="item.code" (input)="setFollowUp(index, { code: code.value.trim() })" /></label>
              <label>Etykieta<input #label maxlength="300" [value]="item.label" (input)="setFollowUp(index, { label: label.value })" /></label>
              <label>Rola
                <select #role (change)="setFollowUp(index, { role: role.value })">
                  <option value="checks" [selected]="item.role === 'checks'">Sprawdza wiedzę</option>
                  <option value="suggests" [selected]="item.role === 'suggests'">Propozycja</option>
                </select>
              </label>
              <div class="row">
                <button type="button" [disabled]="first" (click)="moveUp(index)">W górę</button>
                <button type="button" class="danger" (click)="dropFollowUp(index)">Usuń</button>
              </div>
            </div>
          }
          <button type="button" (click)="addFollowUp()">Dodaj pozycję</button>
        </fieldset>
      }
    }
  `,
})
export class MaterialSettings {
  readonly form = model.required<MaterialForm>();
  readonly tab = input.required<string>();
  readonly language = input.required<string>();
  readonly disabled = input(false);
  /** Quizzes in the text and among the follow-ups. */
  readonly quizCodes = input<readonly string[]>([]);

  private readonly dictionaries = inject(Dictionaries);
  private readonly personList = resource({ params: () => this.language(), loader: ({ params }) => this.dictionaries.persons(params) });
  protected readonly persons = computed(() => (this.personList.hasValue() ? this.personList.value() : []));
  protected readonly kinds = Object.entries(EMBED_KINDS);
  protected number = numberIn;

  protected patch(change: Partial<MaterialForm>): void {
    this.form.update(form => ({ ...form, ...change }));
  }

  protected withRole = (role: string) => this.form().persons.filter(person => person.role === role).map(person => person.personCode);

  protected setPersons(role: string, codes: string[]): void {
    this.patch({ persons: [...this.form().persons.filter(person => person.role !== role), ...codes.map(personCode => ({ personCode, role }))] });
  }

  protected setReading(on: boolean): void {
    this.patch({ completionPercent: on ? MAX_PERCENT : null, completionMinSec: null });
  }

  protected toggleQuiz(code: string): void {
    const { requiredQuizCodes } = this.form();
    const required = !requiredQuizCodes.includes(code);
    this.patch({
      requiredQuizCodes: required ? [...requiredQuizCodes, code] : requiredQuizCodes.filter(other => other !== code),
      // The service keeps the mark on the follow-up too; they always say the same.
      followUps: this.form().followUps.map(item => (item.kind === 'quiz' && item.code === code ? { ...item, requiredForCompletion: required } : item)),
    });
  }

  protected addSource(): void {
    const taken = new Set(this.form().sources.map(source => source.code));
    let number = 1;
    while (taken.has(`z${number}`)) number++;
    this.patch({ sources: [...this.form().sources, { code: `z${number}`, text: '', url: '', doi: '' }] });
  }

  protected setSource(index: number, change: Partial<Source>): void {
    this.patch({ sources: changed(this.form().sources, index, change) });
  }

  protected dropSource(index: number): void {
    this.patch({ sources: this.form().sources.filter((_, at) => at !== index) });
  }

  protected addFollowUp(): void {
    this.patch({ followUps: [...this.form().followUps, { kind: 'quiz', code: '', label: '', role: 'checks', requiredForCompletion: false }] });
  }

  protected setFollowUp(index: number, change: Partial<FollowUp>): void {
    this.patch({ followUps: changed(this.form().followUps, index, change) });
  }

  protected dropFollowUp(index: number): void {
    this.patch({ followUps: this.form().followUps.filter((_, at) => at !== index) });
  }

  protected moveUp(index: number): void {
    const followUps = [...this.form().followUps];
    followUps.splice(index - 1, 0, ...followUps.splice(index, 1));
    this.patch({ followUps });
  }
}

const changed = <T>(items: readonly T[], index: number, change: Partial<T>): T[] =>
  items.map((item, at) => (at === index ? { ...item, ...change } : item));
