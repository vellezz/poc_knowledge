import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, input, output, signal } from '@angular/core';
import { form, FormField, maxLength } from '@angular/forms/signals';
import { ok } from '../../../core/api';
import { Problem } from '../../../shared/problem/problem';
import { inParts, labelsOf } from '../media-labels';
import { mediaChangeLabels, mediaGet, mediaSetRights } from '../../../api/generated';

const EMPTY = { add: '', remove: '', author: '', source: '', license: '', expireOn: '' };

/** Labels and rights given to all the marked files at once. */
@Component({
  selector: 'app-media-bulk',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, FormField, Problem],
  templateUrl: './media-bulk.html',
  styleUrl: './media-bulk.scss',
})
export class MediaBulk {
  readonly codes = input.required<readonly string[]>();
  readonly closed = output<void>();
  readonly changed = output<void>();

  protected readonly typed = signal(EMPTY);
  protected readonly fields = form(this.typed, path => {
    maxLength(path.author, 200);
    maxLength(path.source, 500);
    maxLength(path.license, 100);
  });
  protected readonly busy = signal(false);
  protected readonly done = signal(0);
  protected readonly error = signal<unknown>(null);
  protected readonly nothing = computed(() => Object.values(this.typed()).every(value => !value.trim()));

  /** Labels go to all the files or to none; of the rights only the filled fields change. */
  protected async apply(): Promise<void> {
    const { add, remove, author, source, license, expireOn } = this.typed();
    const codes = this.codes();
    const rights = { author: author.trim(), source: source.trim(), license: license.trim(), rightsExpireOn: expireOn };
    this.busy.set(true);
    this.done.set(0);
    this.error.set(null);
    try {
      if (labelsOf(add).length || labelsOf(remove).length) {
        for (const part of inParts(codes)) await ok(mediaChangeLabels({ body: { codes: part, add: labelsOf(add), remove: labelsOf(remove) } }));
      }
      if (Object.values(rights).some(Boolean)) {
        for (const code of codes) {
          const file = await ok(mediaGet({ path: { code } }));
          const body = {
            author: rights.author || file.author,
            source: rights.source || file.source,
            license: rights.license || file.license,
            rightsExpireOn: rights.rightsExpireOn || file.rightsExpireOn,
          };
          await ok(mediaSetRights({ path: { code }, body }));
        }
      }
      this.done.set(codes.length);
      this.typed.set(EMPTY);
    } catch (error) {
      this.error.set(error);
    } finally {
      this.busy.set(false);
      this.changed.emit();
    }
  }
}
