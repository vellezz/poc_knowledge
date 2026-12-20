import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { Icon } from '../icon/icon';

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
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon],
  templateUrl: './gaps.html',
  styleUrl: './gaps.scss',
})
export class Gaps {
  readonly gaps = input.required<readonly Gap[]>();
  protected readonly left = computed(() => this.gaps().filter(({ done }) => !done).length);
}
