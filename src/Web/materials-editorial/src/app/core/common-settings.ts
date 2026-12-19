import { Component, computed, inject, input, model, resource } from '@angular/core';
import { ChipPicker } from './chip-picker';
import { Dictionaries } from './dictionaries';

/** What a version of a material and of a course have in common, apart from the title and the body. */
export interface CommonForm {
  title: string;
  summary: string;
  durationSec: number | null;
  level: string;
  ageBand: string;
  reviewDueAt: string;
  isMajorChange: boolean;
  experiences: string[];
  tags: string[];
}

interface StoredCommon {
  title: string;
  summary?: string | null;
  durationSec?: number | null;
  level?: string | null;
  ageBand?: string | null;
  reviewDueAt?: unknown;
  isMajorChange?: boolean;
  experiences: string[];
  tags: string[];
}

export const commonForm = (version: StoredCommon): CommonForm => ({
  title: version.title,
  summary: version.summary ?? '',
  durationSec: version.durationSec ?? null,
  level: version.level ?? '',
  ageBand: version.ageBand ?? '',
  reviewDueAt: String(version.reviewDueAt ?? '').slice(0, 10),
  isMajorChange: version.isMajorChange ?? false,
  experiences: version.experiences,
  tags: version.tags,
});

const LEVELS = ['podstawowy', 'średni', 'zaawansowany'];

/** An empty field means no value. */
export const commonInput = (form: CommonForm) => ({
  ...form,
  summary: form.summary.trim() || undefined,
  level: form.level.trim() || undefined,
  ageBand: form.ageBand.trim() || undefined,
  reviewDueAt: form.reviewDueAt || null,
});

/** The number in a field, or null when it is empty. */
export const numberIn = (field: HTMLInputElement) => (field.value === '' || Number.isNaN(field.valueAsNumber) ? null : Math.round(field.valueAsNumber));

@Component({
  selector: 'app-common-settings',
  imports: [ChipPicker],
  template: `
    <fieldset class="plain" [disabled]="disabled()">
      <label>Streszczenie<textarea #summary rows="3" [value]="form().summary" (input)="patch({ summary: summary.value })"></textarea></label>
      <fieldset class="plain field">
        <legend>Experience</legend>
        @for (option of experiences(); track option.code) {
          <label class="check"><input type="checkbox" [checked]="form().experiences.includes(option.code)" (change)="toggle(option.code)" /> {{ option.name }}</label>
        }
      </fieldset>
    </fieldset>
    <app-chip-picker label="Tagi" [options]="tags()" [selected]="form().tags" [disabled]="disabled()" (selectedChange)="patch({ tags: $event })" />
    <fieldset class="plain" [disabled]="disabled()">
      <div class="pair">
        <label>Poziom
          <select #level (change)="patch({ level: level.value })">
            <option value="">Nie podano</option>
            @for (option of levels(); track option) {
              <option [value]="option" [selected]="option === form().level">{{ option }}</option>
            }
          </select>
        </label>
        <label>Grupa wiekowa<input #age maxlength="32" [value]="form().ageBand" (input)="patch({ ageBand: age.value })" /></label>
        <label>Czas trwania (s)<input #duration type="number" min="0" [value]="form().durationSec ?? ''" (input)="patch({ durationSec: number(duration) })" /></label>
        <label>Termin przeglądu<input #review type="date" [value]="form().reviewDueAt" (input)="patch({ reviewDueAt: review.value })" /></label>
      </div>
      <label class="check"><input #major type="checkbox" [checked]="form().isMajorChange" (change)="patch({ isMajorChange: major.checked })" /> Duża zmiana: tłumaczenia staną się nieaktualne</label>
    </fieldset>
  `,
})
export class CommonSettings {
  readonly form = model.required<CommonForm>();
  readonly language = input.required<string>();
  readonly disabled = input(false);

  private readonly dictionaries = inject(Dictionaries);
  private readonly tagList = resource({ params: () => this.language(), loader: ({ params }) => this.dictionaries.tags(params) });

  protected readonly experiences = computed(() => (this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : []));
  protected readonly tags = computed(() => (this.tagList.hasValue() ? this.tagList.value() : []));
  /** A level written before the list existed stays on it. */
  protected readonly levels = computed(() => [...new Set([...LEVELS, this.form().level])].filter(Boolean));
  protected number = numberIn;

  protected patch(change: Partial<CommonForm>): void {
    this.form.update(form => ({ ...form, ...change }));
  }

  protected toggle(code: string): void {
    const { experiences } = this.form();
    this.patch({ experiences: experiences.includes(code) ? experiences.filter(other => other !== code) : [...experiences, code] });
  }
}
