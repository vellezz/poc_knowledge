import { Component, computed, input } from '@angular/core';
import { Icon } from './icon';

/** Something a version needs before the next step. */
export interface Gap {
  text: string;
  /** Leads to the place where it is given. */
  go?: () => void;
  /** Needed only for publication, so it does not hold the review. */
  later?: boolean;
  /** Already given: it stays on the list, ticked. */
  done?: boolean;
}

@Component({
  selector: 'app-gaps',
  imports: [Icon],
  template: `
    @if (gaps().length) {
      <div class="todo" id="gaps" tabindex="-1" [class.ready]="!left()">
        <strong>{{ left() ? 'Zanim opublikujesz' : 'Gotowe do publikacji' }}</strong>
        @if (left()) {
          <span class="small soft">Zostało: {{ left() }} z {{ gaps().length }}</span>
        }
        <ul>
          @for (gap of gaps(); track gap.text) {
            <li [class.done]="gap.done">
              <app-icon [name]="gap.done ? 'takeaways' : 'circle'" />
              @if (gap.done) {
                <span>{{ gap.text }}</span>
              } @else if (gap.go; as go) {
                <button type="button" (click)="go()">{{ gap.text }}</button>
              } @else {
                <p>{{ gap.text }}</p>
              }
            </li>
          }
        </ul>
      </div>
    }
  `,
})
export class Gaps {
  readonly gaps = input.required<readonly Gap[]>();
  protected readonly left = computed(() => this.gaps().filter(({ done }) => !done).length);
}
