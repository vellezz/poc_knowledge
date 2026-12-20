import { ChangeDetectionStrategy, Component, computed, inject, input, model, resource } from '@angular/core';
import { ChipPicker } from '../../../shared/chip-picker/chip-picker';
import { CommonSettings } from '../../../shared/versions/common-settings/common-settings';
import { MoreSettings } from '../../../shared/versions/more-settings/more-settings';
import { numberIn } from '../../../shared/versions/common-form';
import { Dictionaries } from '../../../core/dictionaries';
import { EMBED_KINDS } from '../../../shared/labels';
import { type FollowUp, type MaterialForm, type Source } from '../material-form';

const changed = <T>(items: readonly T[], index: number, change: Partial<T>): T[] =>
  items.map((item, at) => (at === index ? { ...item, ...change } : item));

/** What "read" means until an editor says otherwise. */
const READ_PERCENT = 90;

@Component({
  selector: 'app-material-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [CommonSettings, MoreSettings, ChipPicker],
  templateUrl: './material-settings.html',
  styleUrl: './material-settings.scss',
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
