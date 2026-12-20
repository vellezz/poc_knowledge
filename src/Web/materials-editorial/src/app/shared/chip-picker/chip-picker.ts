import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import type { FormValueControl } from '@angular/forms/signals';
import { Icon } from '../icon/icon';

export interface Option {
  code: string;
  name: string;
}

let lists = 0;

/** Several positions of a dictionary: those chosen as chips, the rest in a list. */
@Component({
  selector: 'app-chip-picker',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  templateUrl: './chip-picker.html',
  styleUrl: './chip-picker.scss',
})
export class ChipPicker implements FormValueControl<string[]> {
  readonly label = input.required<string>();
  readonly options = input.required<readonly Option[]>();
  readonly value = model<string[]>([]);
  readonly disabled = input(false);

  protected readonly chosen = computed(() => {
    const names = new Map(this.options().map(option => [option.code, option.name]));
    return this.value().map(code => ({ code, name: names.get(code) ?? code }));
  });
  protected readonly others = computed(() => this.options().filter(option => !this.value().includes(option.code)));

  protected readonly list = `chips-${++lists}`;

  /** Takes the position as soon as its whole name is in the field, typed or chosen from the list. */
  protected pick(box: HTMLInputElement): void {
    const name = box.value.trim().toLocaleLowerCase('pl');
    const option = this.others().find(other => other.name.toLocaleLowerCase('pl') === name);
    if (!option) return;
    box.value = '';
    this.value.update(codes => [...codes, option.code]);
  }

  protected remove(code: string): void {
    this.value.update(codes => codes.filter(other => other !== code));
  }
}
