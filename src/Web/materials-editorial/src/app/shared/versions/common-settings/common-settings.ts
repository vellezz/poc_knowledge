import { ChangeDetectionStrategy, Component, computed, inject, input, model, resource } from '@angular/core';
import { ChipPicker } from '../../chip-picker/chip-picker';
import { Dictionaries } from '../../../core/dictionaries';
import { CommonForm } from '../common-form';

/** Who sees the text and what it is about. */
@Component({
  selector: 'app-common-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ChipPicker],
  templateUrl: './common-settings.html',
  styleUrl: './common-settings.scss',
})
export class CommonSettings {
  readonly form = model.required<CommonForm>();
  readonly language = input.required<string>();
  readonly disabled = input(false);

  private readonly dictionaries = inject(Dictionaries);
  private readonly tagList = resource({ params: () => this.language(), loader: ({ params }) => this.dictionaries.tags(params) });
  protected readonly tags = computed(() => (this.tagList.hasValue() ? this.tagList.value() : []));
  protected readonly experiences = computed(() => (this.dictionaries.experiences.hasValue() ? this.dictionaries.experiences.value() : []));

  protected patch(change: Partial<CommonForm>): void {
    this.form.update(form => ({ ...form, ...change }));
  }

  protected toggle(code: string): void {
    const { experiences } = this.form();
    this.patch({ experiences: experiences.includes(code) ? experiences.filter(other => other !== code) : [...experiences, code] });
  }
}
