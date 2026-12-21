import { ChangeDetectionStrategy, Component, computed, input, model, signal } from '@angular/core';
import type { FormValueControl } from '@angular/forms/signals';
import { Icon } from '../icon/icon';
import { contains } from '../search';

export interface Option {
  code: string;
  name: string;
}

let lists = 0;

/** Several positions of a dictionary: those chosen above, the rest in a list that opens under the field. */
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
  protected readonly open = signal(false);
  protected readonly typed = signal('');
  /** The position that Enter takes. */
  protected readonly at = signal(0);
  protected readonly shown = computed(() => this.others().filter(option => contains(option.name, this.typed())));

  protected type(text: string): void {
    this.typed.set(text);
    this.at.set(0);
    this.open.set(true);
  }

  protected move(by: number): void {
    if (!this.open()) return this.open.set(true);
    const count = this.shown().length;
    if (count) this.at.update(at => (at + by + count) % count);
  }

  /** The list stays open, so several positions are taken one after another. */
  protected take(option: Option | undefined): void {
    if (!option) return;
    this.value.update(codes => [...codes, option.code]);
    this.typed.set('');
    this.at.set(0);
  }

  protected close(): void {
    this.open.set(false);
    this.typed.set('');
    this.at.set(0);
  }

  protected remove(code: string): void {
    this.value.update(codes => codes.filter(other => other !== code));
  }
}
