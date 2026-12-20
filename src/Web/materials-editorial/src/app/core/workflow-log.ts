import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import type { Schemas } from './api';
import { dayOf, nameOf } from './labels';

const EVENTS: Record<string, string> = {
  draft: 'Szkic',
  in_review: 'Prośba o sprawdzenie',
  approved: 'Sprawdzono',
  published: 'Opublikowano',
  withdrawn: 'Wycofano',
};

@Component({
  selector: 'app-workflow-log',
  imports: [DatePipe],
  template: `
    <ol class="log">
      @for (entry of entries(); track $index) {
        <li>
          <strong>{{ label(entry.toState) }}</strong>
          <span class="soft small">{{ entry.userId }}, {{ day(entry.at) }}, {{ entry.at | date: 'HH:mm' }}</span>
          @if (entry.comment) {
            <span class="said">{{ entry.comment }}</span>
          }
        </li>
      } @empty {
        <li class="soft">Brak wpisów.</li>
      }
    </ol>
  `,
})
export class WorkflowLog {
  readonly entries = input.required<readonly Schemas['WorkflowLogItem'][]>();
  protected day = dayOf;
  protected label = (state: string) => nameOf(EVENTS, state);
}
