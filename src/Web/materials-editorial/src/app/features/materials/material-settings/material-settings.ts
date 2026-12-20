import { ChangeDetectionStrategy, Component, computed, inject, input, model, resource } from '@angular/core';
import { applyEach, disabled, form, FormField, maxLength, min } from '@angular/forms/signals';
import { ChipPicker } from '../../../shared/chip-picker/chip-picker';
import { CommonSettings } from '../../../shared/versions/common-settings/common-settings';
import { MoreSettings } from '../../../shared/versions/more-settings/more-settings';
import { numberIn } from '../../../shared/versions/common-form';
import { Dictionaries } from '../../../core/dictionaries';
import { EMBED_KINDS } from '../../../shared/labels';
import type { MaterialForm } from '../material-form';

/** What "read" means until an editor says otherwise. */
const READ_PERCENT = 90;

@Component({
  selector: 'app-material-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CommonSettings, MoreSettings, ChipPicker, FormField],
  templateUrl: './material-settings.html',
  styleUrl: './material-settings.scss',
})
export class MaterialSettings {
  readonly value = model.required<MaterialForm>();
  readonly language = input.required<string>();
  readonly disabled = input(false);
  protected readonly fields = form(this.value, path => {
    disabled(path, { when: () => this.disabled() });
    min(path.completionMinSec, 0);
    maxLength(path.minAppVersion, 20);
    applyEach(path.followUps, item => {
      maxLength(item.label, 300);
      maxLength(item.code, 22);
    });
  });
  /** Quizzes in the text and among the buttons under it. */
  readonly quizCodes = input<readonly string[]>([]);

  private readonly dictionaries = inject(Dictionaries);
  private readonly personList = resource({ params: () => this.language(), loader: ({ params }) => this.dictionaries.persons(params) });
  protected readonly persons = computed(() => (this.personList.hasValue() ? this.personList.value() : []));
  protected readonly kinds = Object.entries(EMBED_KINDS);

  protected withRole = (role: string) => this.value().persons.filter(person => person.role === role).map(person => person.personCode);

  protected setPersons(role: string, codes: string[]): void {
    this.fields.persons().value.update(persons => [...persons.filter(person => person.role !== role), ...codes.map(personCode => ({ personCode, role }))]);
  }

  protected setReading(on: boolean): void {
    this.value.update(value => ({ ...value, completionPercent: on ? READ_PERCENT : null, completionMinSec: null }));
  }

  /** An empty field would hide the fields themselves, so it counts as zero. */
  protected setPercent(field: HTMLInputElement): void {
    this.fields.completionPercent().value.set(Math.round(numberIn(field) ?? 0));
  }

  protected toggleQuiz(code: string): void {
    const required = !this.value().requiredQuizCodes.includes(code);
    this.value.update(value => ({
      ...value,
      requiredQuizCodes: required ? [...value.requiredQuizCodes, code] : value.requiredQuizCodes.filter(other => other !== code),
      // The service keeps the mark on the button too; they always say the same.
      followUps: value.followUps.map(item => (item.kind === 'quiz' && item.code === code ? { ...item, requiredForCompletion: required } : item)),
    }));
  }

  protected addSource(): void {
    const taken = new Set(this.value().sources.map(source => source.code));
    let number = 1;
    while (taken.has(`z${number}`)) number++;
    this.fields.sources().value.update(sources => [...sources, { code: `z${number}`, text: '', url: '', doi: '' }]);
  }

  protected dropSource(index: number): void {
    this.fields.sources().value.update(sources => sources.filter((_, at) => at !== index));
  }

  protected addFollowUp(): void {
    this.fields.followUps().value.update(followUps => [...followUps, { kind: 'quiz', code: '', label: '', role: 'checks', requiredForCompletion: false }]);
  }

  protected dropFollowUp(index: number): void {
    this.fields.followUps().value.update(followUps => followUps.filter((_, at) => at !== index));
  }

  protected moveUp(index: number): void {
    const followUps = [...this.value().followUps];
    followUps.splice(index - 1, 0, ...followUps.splice(index, 1));
    this.fields.followUps().value.set(followUps);
  }
}
