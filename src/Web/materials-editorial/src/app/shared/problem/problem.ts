import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ApiError, messageFrom } from '../../core/api-error';

/** An error with the details the service gave. */
@Component({
  selector: 'app-problem',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './problem.html',
  styleUrl: './problem.scss',
})
export class Problem {
  readonly error = input<unknown>();
  /** Whether the screen can show the place of an error in the text. */
  readonly locatable = input(false);
  readonly locate = output<number>();
  protected readonly text = computed(() => (typeof this.error() === 'string' ? (this.error() as string) : messageFrom(this.error())));
  protected readonly items = computed(() => {
    const error = this.error();
    return error instanceof ApiError ? error.items : [];
  });
}
