import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal, viewChild } from '@angular/core';
import type { Editor } from '@tiptap/core';
import { Popup } from '../../popup/popup';
import { Ask } from '../../../core/ask';
import { type BlockAt, blockAt, convertBlock, duplicateBlock, freeName, isText, moveBlock, newPlaceId, placeName, removeBlock, renamePlace, type TextKind } from '../blocks';

const KINDS: { label: string; kind: TextKind; level?: number }[] = [
  { label: 'Tekst', kind: 'paragraph' },
  { label: 'Nagłówek 1', kind: 'heading', level: 2 },
  { label: 'Nagłówek 2', kind: 'heading', level: 3 },
  { label: 'Nagłówek 3', kind: 'heading', level: 4 },
  { label: 'Nagłówek 4', kind: 'heading', level: 5 },
  { label: 'Lista', kind: 'bulletList' },
  { label: 'Lista numerowana', kind: 'orderedList' },
  { label: 'Cytat', kind: 'quote' },
  { label: 'Ramka', kind: 'callout' },
];

/** What can be done with a whole block: the menu of its handle. */
@Component({
  selector: 'app-block-menu',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Popup],
  templateUrl: './block-menu.html',
})
export class BlockMenu {
  readonly editor = input.required<Editor>();
  readonly done = output<void>();

  private readonly ask = inject(Ask);
  private readonly popup = viewChild.required(Popup);
  readonly shown = computed(() => this.popup().shown());

  protected readonly block = signal<BlockAt | null>(null);
  protected readonly last = computed(() => this.block()!.index === this.editor().state.doc.childCount - 1);
  protected readonly place = computed(() => placeName(this.block()?.node.attrs['id']));
  /** Only a heading and an inserted element have an id a link can lead to. */
  protected readonly linkable = computed(() => !!this.block()?.node.attrs['id']);
  protected readonly kinds = computed(() => {
    const node = this.block()?.node;
    if (!node || !isText(node)) return [];
    return KINDS.filter(({ kind, level }) => kind !== node.type.name || (level !== undefined && level !== node.attrs['level']));
  });

  open(index: number, place: DOMRect): void {
    this.block.set(blockAt(this.editor().state.doc, index));
    this.popup().open(place, true);
  }

  close(): void {
    this.popup().close();
  }

  protected move(step: -1 | 1): void {
    this.act(block => moveBlock(this.editor(), block, step));
  }

  protected duplicate(): void {
    this.act(block => duplicateBlock(this.editor(), block));
  }

  protected convert(kind: TextKind, level?: number): void {
    this.act(block => convertBlock(this.editor(), block, kind, level));
  }

  protected remove(): void {
    this.act(block => removeBlock(this.editor(), block));
  }

  protected async name(): Promise<void> {
    const block = this.block()!;
    this.close();
    const own = this.place();
    const { doc } = this.editor().state;
    const name = await this.ask.ask({
      title: 'Kotwica',
      text: 'To nazwa miejsca w tekście. Możesz do niego prowadzić linkiem, na przykład „zobacz niżej”.',
      action: 'Zapisz kotwicę',
      field: { label: 'Nazwa', value: own || freeName(doc, block.node.textContent, '') },
    });
    if (name) renamePlace(this.editor(), block, freeName(doc, name, own));
  }

  protected unname(): void {
    this.act(block => renamePlace(this.editor(), block, newPlaceId()));
  }

  private act(work: (block: BlockAt) => void): void {
    const block = this.block();
    this.close();
    if (block) work(block);
    this.done.emit();
  }
}
