import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, ElementRef, input, viewChild } from '@angular/core';
import { Icon } from '../icon/icon';

@Component({
  selector: 'app-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective, Icon],
  templateUrl: './dialog.html',
})
export class Dialog {
  readonly title = input.required<string>();
  private readonly element = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private whenClosed: (() => void) | null = null;

  open(whenClosed?: () => void): void {
    this.whenClosed = whenClosed ?? null;
    this.element().nativeElement.showModal();
  }

  close(): void {
    this.element().nativeElement.close();
  }

  /** A press on the dimmed screen beside the drawer closes it, like Escape does. */
  protected outside(event: MouseEvent): void {
    if (event.target === this.element().nativeElement && event.offsetX < 0) this.close();
  }

  protected closed(): void {
    this.whenClosed?.();
    this.whenClosed = null;
  }
}
