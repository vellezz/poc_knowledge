import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, input, linkedSignal, output, resource, signal } from '@angular/core';
import { form, FormField } from '@angular/forms/signals';
import { Problem } from '../../../shared/problem/problem';
import { type CropBox, dragged, type Grip, largest } from './crop-box';

const PROPORTIONS: [string, string][] = [
  ['', 'Dowolne'],
  ['16:9', '16:9'],
  ['4:3', '4:3'],
  ['1:1', 'Kwadrat'],
  ['3:4', '3:4'],
];
/** What a browser can write; anything else is not cropped here. */
export const CROPPABLE = ['image/jpeg', 'image/png', 'image/webp'];
const STEP = 0.02;

/** A part of a picture chosen with a box; what is left of the picture comes out as a new file. */
@Component({
  selector: 'app-image-crop',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, FormField, Problem],
  templateUrl: './image-crop.html',
  styleUrl: './image-crop.scss',
})
export class ImageCrop {
  readonly url = input.required<string>();
  readonly name = input.required<string>();
  readonly type = input.required<string>();
  readonly busy = input(false);
  readonly cropped = output<File>();
  readonly cancelled = output<void>();

  protected readonly proportions = PROPORTIONS;
  protected readonly proportion = signal('');
  protected readonly fields = { proportion: form(this.proportion) };
  protected readonly error = signal<unknown>(null);

  /** The picture is read as a file, so that a part of it can be written; a picture only shown from another address cannot be. */
  protected readonly picture = resource({
    params: () => this.url(),
    loader: async ({ params: url, abortSignal }) => {
      const answer = await fetch(url, { cache: 'reload', signal: abortSignal }).catch(() => null);
      if (!answer?.ok) throw new Error('Magazyn plików nie pozwolił panelowi odczytać tego obrazu, więc nie da się go tu przyciąć.');
      const bitmap = await createImageBitmap(await answer.blob()).catch(() => null);
      if (!bitmap) throw new Error('Przeglądarka nie umie odczytać tego obrazu, więc nie da się go tu przyciąć.');
      return { bitmap };
    },
  });
  private readonly bitmap = computed(() => (this.picture.hasValue() ? this.picture.value().bitmap : undefined));
  /** The proportions as the width of the box to its height in fractions of the picture. */
  private readonly ratio = computed(() => {
    const bitmap = this.bitmap();
    const [across, down] = this.proportion().split(':').map(Number);
    return bitmap && across && down ? ((across / down) * bitmap.height) / bitmap.width : null;
  });
  protected readonly box = linkedSignal<CropBox>(() => largest(this.ratio()));
  protected readonly size = computed(() => {
    const bitmap = this.bitmap();
    return bitmap ? `${Math.round(this.box().w * bitmap.width)} × ${Math.round(this.box().h * bitmap.height)}` : '';
  });
  protected readonly whole = computed(() => this.box().w > 0.999 && this.box().h > 0.999);

  private drag: { grip: Grip; from: CropBox; x: number; y: number } | null = null;

  protected start(event: PointerEvent, grip: Grip): void {
    event.preventDefault();
    event.stopPropagation();
    (event.currentTarget as HTMLElement).setPointerCapture(event.pointerId);
    this.drag = { grip, from: this.box(), x: event.clientX, y: event.clientY };
  }

  protected move(event: PointerEvent, frame: HTMLElement): void {
    if (!this.drag) return;
    const { width, height } = frame.getBoundingClientRect();
    const { grip, from, x, y } = this.drag;
    this.box.set(dragged(from, grip, (event.clientX - x) / width, (event.clientY - y) / height, this.ratio()));
  }

  protected stop(): void {
    this.drag = null;
  }

  /** Arrows move the box; with Shift they change its size. */
  protected key(event: KeyboardEvent): void {
    const by: Record<string, [number, number]> = { ArrowLeft: [-STEP, 0], ArrowRight: [STEP, 0], ArrowUp: [0, -STEP], ArrowDown: [0, STEP] };
    const step = by[event.key];
    if (!step) return;
    event.preventDefault();
    this.box.update(box => dragged(box, event.shiftKey ? 'se' : 'move', step[0], step[1], this.ratio()));
  }

  protected async save(): Promise<void> {
    const bitmap = this.bitmap();
    if (!bitmap) return;
    this.error.set(null);
    const { x, y, w, h } = this.box();
    const width = Math.max(1, Math.round(w * bitmap.width));
    const height = Math.max(1, Math.round(h * bitmap.height));
    const canvas = Object.assign(document.createElement('canvas'), { width, height });
    canvas.getContext('2d')!.drawImage(bitmap, Math.round(x * bitmap.width), Math.round(y * bitmap.height), width, height, 0, 0, width, height);
    const blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, this.type(), 0.92));
    if (!blob) this.error.set('Nie udało się przyciąć obrazu.');
    else this.cropped.emit(new File([blob], this.name(), { type: this.type() }));
  }
}
