import { ChangeDetectionStrategy, Component, computed, inject, input, model, resource } from '@angular/core';
import { disabled, form, FormField } from '@angular/forms/signals';
import { ChipPicker } from '../../chip-picker/chip-picker';
import { Dictionaries } from '../../../core/dictionaries';
import { CommonForm } from '../common-form';

/** Who sees the text and what it is about. */
@Component({
  selector: 'app-common-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ChipPicker, FormField],
  templateUrl: './common-settings.html',
  styleUrl: './common-settings.scss',
})
export class CommonSettings {
  readonly value = model.required<CommonForm>();
  readonly language = input.required<string>();
  readonly disabled = input(false);
  protected readonly fields = form(this.value, path => disabled(path, { when: () => this.disabled() }));

  private readonly dictionaries = inject(Dictionaries);
  private readonly tagList = resource({ params: () => this.language(), loader: ({ params }) => this.dictionaries.tags(params) });
  protected readonly tags = computed(() => (this.tagList.hasValue() ? this.tagList.value() : []));
  protected readonly experiences = computed(() => this.dictionaries.experiences());

  protected toggle(code: string): void {
    this.fields.experiences().value.update(codes => (codes.includes(code) ? codes.filter(other => other !== code) : [...codes, code]));
  }
}
