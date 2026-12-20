import { Component, computed, input, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import type { Schemas } from './api';
import { STATES, type VersionLike } from './labels';
import { Dialog, Problem } from './ui';
import { WorkflowLog } from './workflow-log';

/** What has happened to a version, and its other versions to look at or to compare. */
@Component({
  selector: 'app-version-history',
  imports: [Dialog, Problem, RouterLink, WorkflowLog],
  template: `
    <app-dialog title="Historia zmian">
      @if (opened()) {
        <app-problem [error]="error()" />
        <app-workflow-log [entries]="entries()" />
        @if (line().length > 1) {
          <h3>Wersje tego tekstu</h3>
          <ul class="versions">
            @for (one of line(); track one.id) {
              <li>
                @if (one.id === version().id) {
                  <b>Wersja {{ one.versionNo }}, {{ stateName(one.state) }} (otwarta teraz)</b>
                } @else {
                  <a [routerLink]="[home(), owner(), one.id]" (click)="close()">Wersja {{ one.versionNo }}, {{ stateName(one.state) }}</a>
                  <a [routerLink]="[home(), owner(), 'compare']" [queryParams]="comparison(one)" [attr.aria-label]="'Porównaj z wersją ' + one.versionNo" (click)="close()">Zobacz, co się zmieniło</a>
                }
              </li>
            }
          </ul>
        }
      }
    </app-dialog>
  `,
})
export class VersionHistory {
  readonly home = input.required<string>();
  readonly owner = input.required<string>();
  readonly version = input.required<VersionLike>();
  readonly versions = input<readonly VersionLike[]>([]);
  readonly entries = input<readonly Schemas['WorkflowLogItem'][]>([]);
  readonly error = input<unknown>();
  /** The history is read only when someone looks at it. */
  readonly looking = output<boolean>();

  private readonly dialog = viewChild.required(Dialog);
  protected readonly opened = signal(false);
  protected stateName = (state: string) => (STATES[state]?.label ?? state).toLowerCase();

  protected readonly line = computed(() =>
    this.versions()
      .filter(({ language }) => language === this.version().language)
      .sort((a, b) => (b.versionNo ?? 0) - (a.versionNo ?? 0)),
  );

  protected comparison(other: VersionLike): { left: string; right: string } {
    const { id, versionNo } = this.version();
    return (other.versionNo ?? 0) < (versionNo ?? 0) ? { left: other.id, right: id } : { left: id, right: other.id };
  }

  open(): void {
    this.opened.set(true);
    this.looking.emit(true);
    this.dialog().open(() => {
      this.opened.set(false);
      this.looking.emit(false);
    });
  }

  protected close(): void {
    this.dialog().close();
  }
}
