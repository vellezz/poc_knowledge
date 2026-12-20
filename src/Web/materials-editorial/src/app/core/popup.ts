import { afterNextRender, Component, type ElementRef, inject, Injector, input, output, signal, viewChild } from '@angular/core';

const GAP = 6;

/** A box next to a place on the page. The browser closes it on Escape and on a click outside. */
@Component({
  selector: 'app-popup',
  template: `
    <div #box popover [class]="'popup ' + look()" role="group" [attr.aria-label]="label()" (beforetoggle)="toggled($any($event).newState === 'open')" (keydown.arrowdown)="step($event, 1)" (keydown.arrowup)="step($event, -1)">
      <ng-content />
    </div>
  `,
})
export class Popup {
  readonly label = input.required<string>();
  readonly look = input('');
  readonly closed = output<void>();

  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private readonly injector = inject(Injector);
  readonly shown = signal(false);

  /** Opens under the place, or over it when there is no room below. */
  open(place: DOMRect, takeFocus = false): void {
    const box = this.box().nativeElement;
    if (!this.shown()) box.showPopover();
    afterNextRender(
      () => {
        const { offsetHeight: height, offsetWidth: width } = box;
        const over = place.bottom + height + GAP > innerHeight && place.top > height;
        const top = over ? place.top - height - GAP : Math.min(place.bottom + GAP, Math.max(GAP, innerHeight - height - GAP));
        box.style.left = `${Math.max(GAP, Math.min(place.left, innerWidth - width - 2 * GAP))}px`;
        box.style.top = `${top}px`;
        if (takeFocus) box.querySelector<HTMLElement>('button:enabled')?.focus({ preventScroll: true });
      },
      { injector: this.injector },
    );
  }

  close(): void {
    if (this.shown()) this.box().nativeElement.hidePopover();
  }

  protected toggled(open: boolean): void {
    this.shown.set(open);
    if (!open) this.closed.emit();
  }

  protected step(event: Event, by: number): void {
    const buttons = [...this.box().nativeElement.querySelectorAll<HTMLElement>('button:enabled')];
    const at = buttons.indexOf(event.target as HTMLElement);
    if (at < 0) return;
    event.preventDefault();
    buttons[(at + by + buttons.length) % buttons.length].focus();
  }
}
