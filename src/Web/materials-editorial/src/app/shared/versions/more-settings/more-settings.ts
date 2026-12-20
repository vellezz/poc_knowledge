import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { type CommonForm, numberIn } from '../common-form';

const LEVELS = ['podstawowy', 'średni', 'zaawansowany'];

/** The settings changed less often. */
@Component({
  selector: 'app-more-settings',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './more-settings.html',
  styleUrl: './more-settings.scss',
})
export class MoreSettings {
  readonly form = model.required<CommonForm>();
  readonly disabled = input(false);

  /** A level written before the list existed stays on it. */
  protected readonly levels = computed(() => [...new Set([...LEVELS, this.form().level])].filter(Boolean));
  protected readonly inMinutes = computed(() => {
    const { durationSec } = this.form();
    return durationSec === null ? '' : Math.round(durationSec / 6) / 10;
  });

  protected patch(change: Partial<CommonForm>): void {
    this.form.update(form => ({ ...form, ...change }));
  }

  protected setMinutes(field: HTMLInputElement): void {
    const minutes = numberIn(field);
    this.patch({ durationSec: minutes === null ? null : Math.round(minutes * 60) });
  }
}
