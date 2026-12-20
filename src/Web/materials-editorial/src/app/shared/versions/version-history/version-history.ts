import { ChangeDetectionStrategy, Component, computed, input, output, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { type VersionLike } from '../../labels';
import { Dialog } from '../../dialog/dialog';
import { Problem } from '../../problem/problem';
import { WorkflowLog } from '../../workflow-log/workflow-log';
import type { WorkflowLogItem } from '../../../api/generated';
import { VersionTitle } from '../../pipes/version-title';

/** What has happened to a version, and its other versions to look at or to compare. */
@Component({
  selector: 'app-version-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Dialog, Problem, RouterLink, WorkflowLog, VersionTitle],
  templateUrl: './version-history.html',
  styleUrl: './version-history.scss',
})
export class VersionHistory {
  readonly home = input.required<string>();
  readonly owner = input.required<string>();
  readonly version = input.required<VersionLike>();
  readonly versions = input<readonly VersionLike[]>([]);
  readonly entries = input<readonly WorkflowLogItem[]>([]);
  readonly error = input<unknown>();
  /** The history is read only when someone looks at it. */
  readonly looking = output<boolean>();

  private readonly dialog = viewChild.required(Dialog);
  protected readonly opened = signal(false);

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
