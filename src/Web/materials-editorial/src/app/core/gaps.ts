import { Component, input } from '@angular/core';

/** Something a version needs before the next step. */
export interface Gap {
  text: string;
  /** Leads to the place where it is given. */
  go?: () => void;
  /** Needed only for publication, so it does not hold the review. */
  later?: boolean;
}

@Component({
  selector: 'app-gaps',
  template: `
    @if (gaps().length) {
      <div class="todo" id="gaps" tabindex="-1">
        <strong>Zanim opublikujesz</strong>
        @for (gap of gaps(); track gap.text) {
          @if (gap.go; as go) {
            <button type="button" (click)="go()">{{ gap.text }}</button>
          } @else {
            <p>{{ gap.text }}</p>
          }
        }
      </div>
    }
  `,
})
export class Gaps {
  readonly gaps = input.required<readonly Gap[]>();
}
