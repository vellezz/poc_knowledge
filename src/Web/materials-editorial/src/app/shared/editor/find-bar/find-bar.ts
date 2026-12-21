import { ButtonDirective } from 'primeng/button';
import { afterNextRender, ChangeDetectionStrategy, Component, computed, effect, type ElementRef, input, output, signal, viewChild } from '@angular/core';
import { form, FormField } from '@angular/forms/signals';
import type { Editor } from '@tiptap/core';
import { findNext, findPrev, getMatchHighlights, replaceAll, replaceNext, SearchQuery, setSearchState } from 'prosemirror-search';

/** Finding and replacing in the text. */
@Component({
  selector: 'app-find-bar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'find', role: 'search', '(keydown.escape)': '$event.stopPropagation(); closed.emit()' },
  imports: [ButtonDirective, FormField],
  templateUrl: './find-bar.html',
  styleUrl: './find-bar.scss',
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
  protected readonly fields = { query: form(this.query), other: form(this.other) };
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
    afterNextRender(() => this.field().nativeElement.focus());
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
