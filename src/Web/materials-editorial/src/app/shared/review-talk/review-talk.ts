import { ButtonDirective } from 'primeng/button';
import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { form, FormField, maxLength } from '@angular/forms/signals';
import type { WorkflowLogItem } from '../../api/generated';
import { Permissions } from '../../core/permissions';
import { commentText } from '../labels';
import { LongDay } from '../pipes/long-day';

const STEPS: Record<string, string> = {
  draft: 'odesłano do poprawy',
  in_review: 'prośba o sprawdzenie',
  approved: 'sprawdzono',
  published: 'opublikowano',
  withdrawn: 'wycofano',
};

/** How many remarks a version has, and whether it came back from a check with one, which is then the thing to read first. */
export function remarksOf(version: string, entries: readonly WorkflowLogItem[]): { version: string; count: number; returned: boolean } {
  const last = entries.filter(({ fromState, toState }) => fromState !== toState).at(-1);
  return { version, count: entries.filter(({ comment }) => comment).length, returned: last?.toState === 'draft' && last.fromState !== 'draft' && !!last.comment };
}

/** What was said about a version, oldest first, and a place to add to it. */
@Component({
  selector: 'app-review-talk',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, DatePipe, LongDay, FormField],
  templateUrl: './review-talk.html',
  styleUrl: './review-talk.scss',
})
export class ReviewTalk {
  readonly entries = input.required<readonly WorkflowLogItem[]>();
  readonly busy = input(false);
  /** A remark to add to the talk. */
  readonly say = output<string>();

  private readonly permissions = inject(Permissions);
  protected readonly allowed = computed(() => this.permissions.can('write') || this.permissions.can('review'));
  protected readonly remarks = computed(() =>
    this.entries()
      .filter(({ comment }) => comment)
      .map(({ fromState, toState, userId, at, comment }) => ({ who: userId, at, comment: commentText(comment), step: fromState === toState ? '' : (STEPS[toState] ?? toState) })),
  );
  protected readonly text = signal('');
  protected readonly field = form(this.text, text => {
    maxLength(text, 2000);
  });

  protected add(): void {
    const text = this.text().trim();
    if (!text || this.field().invalid()) return;
    this.say.emit(text);
    this.text.set('');
  }
}
