import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { disabled, form, FormField, maxLength } from '@angular/forms/signals';
import { type CommonForm, numberIn } from '../common-form';

const LEVELS = ['podstawowy', 'średni', 'zaawansowany'];

/** The settings changed less often. */
@Component({
  selector: 'app-more-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormField],
  templateUrl: './more-settings.html',
  styleUrl: './more-settings.scss',
})
export class MoreSettings {
  readonly value = model.required<CommonForm>();
  readonly disabled = input(false);
  protected readonly fields = form(this.value, path => {
    disabled(path, { when: () => this.disabled() });
    maxLength(path.ageBand, 32);
  });

  /** A level written before the list existed stays on it. */
  protected readonly levels = computed(() => [...new Set([...LEVELS, this.value().level])].filter(Boolean));
  protected readonly inMinutes = computed(() => {
    const { durationSec } = this.value();
    return durationSec === null ? '' : Math.round(durationSec / 6) / 10;
  });

  protected setMinutes(field: HTMLInputElement): void {
    const minutes = numberIn(field);
    this.fields.durationSec().value.set(minutes === null ? null : Math.round(minutes * 60));
  }
}
