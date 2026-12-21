import { ButtonDirective } from 'primeng/button';
import { afterRenderEffect, ChangeDetectionStrategy, Component, ElementRef, inject, viewChild } from '@angular/core';
import { Ask } from '../../core/ask';

/** A question that waits for an answer over everything else, also over a window that is already open. */
@Component({
  selector: 'app-question',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective],
  templateUrl: './question-dialog.html',
  styleUrl: './question-dialog.scss',
})
export class QuestionDialog {
  protected readonly ask = inject(Ask);
  private readonly box = viewChild<ElementRef<HTMLDialogElement>>('box');
  protected readonly line = viewChild<ElementRef<HTMLInputElement>>('line');
  protected readonly comment = viewChild<ElementRef<HTMLTextAreaElement>>('comment');

  constructor() {
    // The browser keeps the focus inside, gives it back afterwards and closes on Escape; it puts the focus on the field, or on "Anuluj".
    afterRenderEffect(() => {
      const box = this.box()?.nativeElement;
      if (box && !box.open) box.showModal();
    });
  }
}
