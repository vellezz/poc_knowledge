import { ChangeDetectionStrategy, Component, ElementRef, inject, input, viewChild } from '@angular/core';
import { Ask } from '../../core/ask';

@Component({
  selector: 'app-question',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './question-dialog.html',
  styleUrl: './question-dialog.scss',
})
export class QuestionDialog {
  protected readonly ask = inject(Ask);
  protected readonly line = viewChild<ElementRef<HTMLInputElement>>('line');
  protected readonly comment = viewChild<ElementRef<HTMLTextAreaElement>>('comment');
}
