import { Component, computed, inject, input, model, resource } from '@angular/core';
import type { Schemas } from '../core/api';
import { ChipPicker } from '../core/chip-picker';
import { type CommonForm, commonForm, commonInput, CommonSettings, MoreSettings, numberIn } from '../core/common-settings';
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

/** What "read" means until an editor says otherwise. */
const READ_PERCENT = 90;

@Component({
  selector: 'app-material-settings',
  imports: [CommonSettings, MoreSettings, ChipPicker],
  template: `
    <app-common-settings [form]="form()" [language]="language()" [disabled]="disabled()" (formChange)="patch($event)" />
    <fieldset [disabled]="disabled()" role="group" aria-labelledby="completion-title">
      <h3 id="completion-title">Kiedy materiał jest przeczytany?</h3>
      <label class="check"><input #reading id="completion" type="checkbox" [checked]="form().completionPercent !== null" (change)="setReading(reading.checked)" /> Po przewinięciu tekstu</label>
      @if (form().completionPercent !== null) {
        <div class="pair">
          <label>Ile procent<input #percent type="number" min="1" max="100" [value]="form().completionPercent ?? ''" (input)="patch({ completionPercent: whole(percent) ?? 0 })" /></label>
          <label>Najkrócej sekund<input #seconds type="number" min="0" [value]="form().completionMinSec ?? ''" (input)="patch({ completionMinSec: whole(seconds) })" /></label>
        </div>
      }
      @for (code of quizCodes(); track code) {
        <label class="check"><input type="checkbox" [checked]="form().requiredQuizCodes.includes(code)" (change)="toggleQuiz(code)" /> Po rozwiązaniu quizu {{ code }}</label>
      }
      <p class="soft small">Od tego zależy postęp w kursie.</p>
    </fieldset>
    <fieldset [disabled]="disabled()" role="group" aria-labelledby="follow-ups-title">
      <h3 id="follow-ups-title">Przyciski pod tekstem</h3>
      @for (item of form().followUps; track $index; let index = $index, first = $first) {
        <div class="box">
          <label>Napis na przycisku<input #label maxlength="300" [value]="item.label" (input)="setFollowUp(index, { label: label.value })" /></label>
          <label>Dokąd prowadzi
            <select #kind (change)="setFollowUp(index, { kind: kind.value, requiredForCompletion: false })">
              @for (option of kinds; track option[0]) {
                <option [value]="option[0]" [selected]="option[0] === item.kind">{{ option[1] }}</option>
              }
            </select>
          </label>
          <label>Kod<input #code maxlength="22" [value]="item.code" (input)="setFollowUp(index, { code: code.value.trim() })" /></label>
          <label>Po co tam iść
            <select #role (change)="setFollowUp(index, { role: role.value })">
              <option value="checks" [selected]="item.role === 'checks'">Sprawdzić wiedzę</option>
              <option value="suggests" [selected]="item.role === 'suggests'">To propozycja na później</option>
            </select>
          </label>
          <div class="row">
            <button type="button" [disabled]="first" (click)="moveUp(index)">Wyżej</button>
            <button type="button" class="danger" (click)="dropFollowUp(index)">Usuń</button>
          </div>
        </div>
      }
      <button type="button" (click)="addFollowUp()">Dodaj przycisk</button>
    </fieldset>
    <section>
      <h3>Podpisy</h3>
      <app-chip-picker label="Autor" [options]="persons()" [selected]="withRole('author')" [disabled]="disabled()" (selectedChange)="setPersons('author', $event)" />
      <app-chip-picker label="Kto sprawdził merytorycznie" [options]="persons()" [selected]="withRole('reviewer')" [disabled]="disabled()" (selectedChange)="setPersons('reviewer', $event)" />
    </section>
    <details>
      <summary>Więcej ustawień</summary>
      <div>
        <app-more-settings [form]="form()" [disabled]="disabled()" (formChange)="patch($event)" />
        <fieldset [disabled]="disabled()">
          <label class="check"><input #offline type="checkbox" [checked]="form().allowOffline" (change)="patch({ allowOffline: offline.checked })" /> Dostępny bez internetu</label>
          <label>Najstarsza wersja aplikacji<input #app maxlength="20" placeholder="np. 3.2.0" [value]="form().minAppVersion" (input)="patch({ minAppVersion: app.value })" /></label>
        </fieldset>
      </div>
    </details>
    <details>
      <summary>Źródła ({{ form().sources.length }})</summary>
      <fieldset [disabled]="disabled()">
        @for (source of form().sources; track source.code; let index = $index) {
          <div class="box">
            <label>{{ index + 1 }}. Autor, tytuł, rok<textarea #text rows="2" [value]="source.text" (input)="setSource(index, { text: text.value })"></textarea></label>
            <label>Adres<input #url type="url" [value]="source.url" (input)="setSource(index, { url: url.value })" /></label>
            <label>DOI<input #doi [value]="source.doi" (input)="setSource(index, { doi: doi.value })" /></label>
            <button type="button" class="danger" (click)="dropSource(index)">Usuń źródło</button>
          </div>
        }
        <button type="button" (click)="addSource()">Dodaj źródło</button>
      </fieldset>
    </details>
  `,
})
export class MaterialSettings {
  readonly form = model.required<MaterialForm>();
  readonly language = input.required<string>();
  readonly disabled = input(false);
  /** Quizzes in the text and among the buttons under it. */
  readonly quizCodes = input<readonly string[]>([]);

  private readonly dictionaries = inject(Dictionaries);
  private readonly personList = resource({ params: () => this.language(), loader: ({ params }) => this.dictionaries.persons(params) });
  protected readonly persons = computed(() => (this.personList.hasValue() ? this.personList.value() : []));
  protected readonly kinds = Object.entries(EMBED_KINDS);

  protected whole(field: HTMLInputElement): number | null {
    const number = numberIn(field);
    return number === null ? null : Math.round(number);
  }

  protected patch(change: Partial<MaterialForm>): void {
    this.form.update(form => ({ ...form, ...change }));
  }

  protected withRole = (role: string) => this.form().persons.filter(person => person.role === role).map(person => person.personCode);

  protected setPersons(role: string, codes: string[]): void {
    this.patch({ persons: [...this.form().persons.filter(person => person.role !== role), ...codes.map(personCode => ({ personCode, role }))] });
  }

  protected setReading(on: boolean): void {
    this.patch({ completionPercent: on ? READ_PERCENT : null, completionMinSec: null });
  }

  protected toggleQuiz(code: string): void {
    const { requiredQuizCodes } = this.form();
    const required = !requiredQuizCodes.includes(code);
    this.patch({
      requiredQuizCodes: required ? [...requiredQuizCodes, code] : requiredQuizCodes.filter(other => other !== code),
      // The service keeps the mark on the button too; they always say the same.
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
