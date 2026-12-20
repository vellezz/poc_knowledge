import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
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
export class ChipPicker {
  readonly label = input.required<string>();
  readonly options = input.required<readonly Option[]>();
  readonly selected = input.required<readonly string[]>();
  readonly disabled = input(false);
  readonly selectedChange = output<string[]>();

  protected readonly chosen = computed(() => {
    const names = new Map(this.options().map(option => [option.code, option.name]));
    return this.selected().map(code => ({ code, name: names.get(code) ?? code }));
  });
  protected readonly others = computed(() => this.options().filter(option => !this.selected().includes(option.code)));

  protected readonly list = `chips-${++lists}`;

  /** Takes the position as soon as its whole name is in the field, typed or chosen from the list. */
  protected pick(box: HTMLInputElement): void {
    const name = box.value.trim().toLocaleLowerCase('pl');
    const option = this.others().find(other => other.name.toLocaleLowerCase('pl') === name);
    if (!option) return;
    box.value = '';
    this.selectedChange.emit([...this.selected(), option.code]);
  }

  protected remove(code: string): void {
    this.selectedChange.emit(this.selected().filter(other => other !== code));
  }
}
