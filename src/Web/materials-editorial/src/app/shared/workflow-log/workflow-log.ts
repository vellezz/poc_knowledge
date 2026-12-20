import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { commentText, nameOf } from '../labels';
import type { WorkflowLogItem } from '../../api/generated';
import { LongDay } from '../pipes/long-day';

const EVENTS: Record<string, string> = {
  draft: 'Szkic',
  in_review: 'Prośba o sprawdzenie',
  approved: 'Sprawdzono',
  published: 'Opublikowano',
  withdrawn: 'Wycofano',
};

@Component({
  selector: 'app-workflow-log',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, LongDay],
  templateUrl: './workflow-log.html',
  styleUrl: './workflow-log.scss',
})
export class WorkflowLog {
  readonly entries = input.required<readonly WorkflowLogItem[]>();
  protected label = (state: string) => nameOf(EVENTS, state);
  protected said = commentText;
}
