import { ButtonDirective } from 'primeng/button';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { form, FormField } from '@angular/forms/signals';
import { Permissions } from '../../core/permissions';
import { LongDay } from '../pipes/long-day';

/** When a checked version is to be published by itself: the plan, a way to call it off, or a place to make one. */
@Component({
  selector: 'app-publish-plan',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, DatePipe, LongDay, FormField],
  templateUrl: './publish-plan.html',
  styleUrl: './publish-plan.scss',
})
export class PublishPlan {
  /** The planned time, when there is one. */
  readonly at = input<string | null>();
  readonly by = input<string | null>();
  readonly busy = input(false);
  /** The time to publish at, as an instant. */
  readonly plan = output<string>();
  readonly callOff = output<void>();

  private readonly permissions = inject(Permissions);
  protected readonly allowed = computed(() => this.permissions.can('publish'));
  /** The time as the person typed it, in the time of their own clock. */
  protected readonly when = signal('');
  protected readonly field = form(this.when);
  protected readonly instant = computed(() => {
    const time = new Date(this.when());
    return this.when() && !Number.isNaN(time.getTime()) ? time : null;
  });
  protected readonly past = computed(() => {
    const time = this.instant();
    return time !== null && time.getTime() <= Date.now();
  });

  protected send(): void {
    const time = this.instant();
    if (!time || this.past()) return;
    this.plan.emit(time.toISOString());
    this.when.set('');
  }
}
