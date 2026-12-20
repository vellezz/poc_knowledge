import { Component, computed, effect, type ElementRef, input, output, signal, viewChild } from '@angular/core';
import type { Editor } from '@tiptap/core';
import { findNext, findPrev, getMatchHighlights, replaceAll, replaceNext, SearchQuery, setSearchState } from 'prosemirror-search';

/** Finding and replacing in the text. */
@Component({
  selector: 'app-find-bar',
  host: { class: 'find', role: 'search', '(keydown.escape)': '$event.stopPropagation(); closed.emit()' },
  template: `
    <input #find type="search" aria-label="Znajdź w tekście" placeholder="Znajdź" [value]="query()" (input)="query.set(find.value)" (keydown.enter)="go(1)" (keydown.shift.enter)="go(-1)" />
    <span role="status">{{ result() }}</span>
    <button type="button" [disabled]="!count()" (click)="go(-1)">Poprzednie</button>
    <button type="button" [disabled]="!count()" (click)="go(1)">Następne</button>
    <input #replace aria-label="Zamień na" placeholder="Zamień na" [value]="other()" (input)="other.set(replace.value)" />
    <button type="button" [disabled]="!count() || !editable()" (click)="replaceOne()">Zamień</button>
    <button type="button" [disabled]="!count() || !editable()" (click)="replaceEvery()">Zamień wszystkie</button>
    <span class="grow"></span>
    <button type="button" class="quiet" (click)="closed.emit()">Zamknij</button>
  `,
})
export class FindBar {
  readonly editor = input.required<Editor>();
  readonly editable = input(true);
  /** Grows with every change in the editor. */
  readonly changes = input.required<number>();
  readonly closed = output<void>();

  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('find');
  protected readonly query = signal('');
  protected readonly other = signal('');
  private readonly replaced = signal(0);

  private readonly matches = computed(() => {
    this.changes();
    return this.query() ? getMatchHighlights(this.editor().state).find() : [];
  });
  protected readonly count = computed(() => this.matches().length);
  protected readonly result = computed(() => {
    if (!this.query()) return '';
    if (!this.count()) return this.replaced() ? `Zamieniono: ${this.replaced()}` : 'Nie ma';
    const { from, to } = this.editor().state.selection;
    const at = this.matches().findIndex(match => match.from === from && match.to === to);
    return at < 0 ? `Znaleziono: ${this.count()}` : `${at + 1} z ${this.count()}`;
  });

  constructor() {
    // The matches are marked by the editor, an object outside Angular.
    effect(onCleanup => {
      const { view } = this.editor();
      view.dispatch(setSearchState(view.state.tr, new SearchQuery({ search: this.query(), replace: this.other(), literal: true })));
      onCleanup(() => {
        if (!view.isDestroyed) view.dispatch(setSearchState(view.state.tr, new SearchQuery({ search: '' })));
      });
    });
    effect(() => this.field().nativeElement.focus());
  }

  protected go(step: 1 | -1): void {
    this.run(step > 0 ? findNext : findPrev);
  }

  protected replaceOne(): void {
    this.run(replaceNext);
  }

  protected replaceEvery(): void {
    this.replaced.set(this.count());
    this.run(replaceAll);
  }

  private run(command: typeof findNext): void {
    const { view } = this.editor();
    command(view.state, view.dispatch);
    const { node } = view.domAtPos(view.state.selection.from);
    (node instanceof HTMLElement ? node : node.parentElement)?.scrollIntoView?.({ block: 'center' });
  }
}
