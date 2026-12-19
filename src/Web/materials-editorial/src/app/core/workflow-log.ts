import { DatePipe } from '@angular/common';
import { Component, input } from '@angular/core';
import type { Schemas } from './api';
import { nameOf, STATES } from './labels';

@Component({
  selector: 'app-workflow-log',
  imports: [DatePipe],
  template: `
    <ol class="log">
      @for (entry of entries(); track $index) {
        <li>
          <strong>{{ label(entry.toState) }}</strong>
          <span class="muted">{{ entry.at | date: 'yyyy-MM-dd HH:mm' }} · {{ entry.userId }}</span>
          @if (entry.comment) {
            <span>{{ entry.comment }}</span>
          }
        </li>
      } @empty {
        <li class="muted">Brak wpisów.</li>
      }
    </ol>
  `,
})
export class WorkflowLog {
  readonly entries = input.required<readonly Schemas['WorkflowLogItem'][]>();
  protected label = (state: string) => STATES[state]?.label ?? nameOf({}, state);
}
