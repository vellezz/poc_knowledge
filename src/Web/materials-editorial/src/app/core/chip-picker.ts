import { Component, computed, input, output } from '@angular/core';
import { Icon } from './icon';

export interface Option {
  code: string;
  name: string;
}

/** Several positions of a dictionary: those chosen as chips, the rest in a list. */
@Component({
  selector: 'app-chip-picker',
  imports: [Icon],
  template: `
    <div class="field">
      <span class="label">{{ label() }}</span>
      <div class="row wrap">
        @for (option of chosen(); track option.code) {
          <span class="tag">{{ option.name }}
            @if (!disabled()) {
              <button type="button" [attr.aria-label]="'Usuń: ' + option.name" (click)="remove(option.code)"><app-icon name="close" /></button>
            }
          </span>
        } @empty {
          <span class="soft">Nie wybrano</span>
        }
      </div>
      @if (!disabled() && others().length) {
        <select #box [attr.aria-label]="'Dodaj: ' + label()" (change)="add(box.value); box.value = ''">
          <option value="">Dodaj…</option>
          @for (option of others(); track option.code) {
            <option [value]="option.code">{{ option.name }}</option>
          }
        </select>
      }
    </div>
  `,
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

  protected add(code: string): void {
    if (code) this.selectedChange.emit([...this.selected(), code]);
  }

  protected remove(code: string): void {
    this.selectedChange.emit(this.selected().filter(other => other !== code));
  }
}
