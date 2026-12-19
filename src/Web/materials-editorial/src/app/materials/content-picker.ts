import { Component, debounced, inject, input, signal, viewChild } from '@angular/core';
import { Api, ok, type Schemas } from '../core/api';
import { CONTENT_TYPES, nameOf, titleOf } from '../core/labels';
import { paged } from '../core/paged';
import { Dialog, Problem } from '../core/ui';

type Content = Schemas['ContentListItem'];

@Component({
  selector: 'app-content-picker',
  imports: [Dialog, Problem],
  template: `
    <app-dialog title="Wybierz materiał">
      @if (opened()) {
        <input #search type="search" aria-label="Szukaj w tytułach" placeholder="Szukaj w tytułach" [value]="query()" (input)="query.set(search.value)" />
        <app-problem [error]="list.error()" />
        <div class="choices">
          @for (content of list.items(); track content.id) {
            <button type="button" [disabled]="taken().includes(content.id)" (click)="choose(content)">
              <strong>{{ title(content) }}</strong>
              <span class="muted">· {{ type(content) }}{{ taken().includes(content.id) ? ' · ' + takenNote() : '' }}</span>
            </button>
          } @empty {
            <p class="muted">{{ list.loading() ? 'Wczytywanie…' : 'Brak materiałów.' }}</p>
          }
        </div>
        @if (list.hasMore()) {
          <button type="button" [disabled]="list.loadingMore()" (click)="list.more()">Pokaż więcej</button>
        }
      }
    </app-dialog>
  `,
})
export class ContentPicker {
  /** Materials that cannot be chosen, and why. */
  readonly taken = input<readonly string[]>([]);
  readonly takenNote = input('');

  private readonly api = inject(Api);
  private readonly dialog = viewChild.required(Dialog);
  private answer: ((picked: Content | null) => void) | null = null;

  protected readonly opened = signal(false);
  protected readonly query = signal('');
  private readonly settled = debounced(this.query, 300);
  protected readonly list = paged(
    () => ({ opened: this.opened(), q: this.settled.value() || undefined }),
    async ({ opened, q }, cursor, signal) =>
      opened ? ok(this.api.get('/v1/materials/editorial/contents', { params: { query: { q, cursor, limit: 20 } }, signal })) : { items: [] },
  );

  protected title = (content: Content) => titleOf(content.versions);
  protected type = (content: Content) => nameOf(CONTENT_TYPES, content.type).toLowerCase();

  pick(): Promise<Content | null> {
    this.query.set('');
    this.opened.set(true);
    return new Promise(resolve => {
      this.answer = resolve;
      this.dialog().open(() => this.finish(null));
    });
  }

  protected choose(content: Content): void {
    this.finish(content);
    this.dialog().close();
  }

  private finish(picked: Content | null): void {
    this.answer?.(picked);
    this.answer = null;
    this.opened.set(false);
  }
}
