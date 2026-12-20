import { Component, computed, ElementRef, inject, Injectable, input, output, signal, viewChild } from '@angular/core';
import { ApiError, messageFrom } from './api-error';
import { Icon } from './icon';

/** An error with the details the service gave. */
@Component({
  selector: 'app-problem',
  template: `
    @if (error()) {
      <div class="problem" role="alert">
        <strong>{{ text() }}</strong>
        @if (items().length) {
          <ul>
            @for (item of items(); track $index) {
              <li>
                {{ item.message ?? item.code }}
                @if (locatable() && item.line; as line) {
                  <button type="button" class="link" (click)="locate.emit(line)">Pokaż miejsce</button>
                }
              </li>
            }
          </ul>
        }
        <ng-content />
      </div>
    }
  `,
})
export class Problem {
  readonly error = input<unknown>();
  /** Whether the screen can show the place of an error in the text. */
  readonly locatable = input(false);
  readonly locate = output<number>();
  protected readonly text = computed(() => (typeof this.error() === 'string' ? (this.error() as string) : messageFrom(this.error())));
  protected readonly items = computed(() => {
    const error = this.error();
    return error instanceof ApiError ? error.items : [];
  });
}

interface Question {
  title: string;
  text?: string;
  action: string;
  danger?: boolean;
  comment?: 'optional' | 'required';
  /** One line to fill in instead of a comment. */
  field?: { label: string; value: string };
}

/** Questions to the user. `window.confirm` does not work in a frame of another origin. */
@Injectable({ providedIn: 'root' })
export class Ask {
  readonly question = signal<Question | null>(null);
  private answer: ((comment: string | null) => void) | null = null;

  /** The comment (empty when not asked for), or null when the user gave up. */
  ask(question: Question): Promise<string | null> {
    this.close(null);
    this.question.set(question);
    return new Promise(resolve => {
      this.answer = resolve;
    });
  }

  /** Whether the user agrees to lose what was not saved. */
  async abandon(): Promise<boolean> {
    return (await this.ask({ title: 'Porzucić niezapisane zmiany?', text: 'Wpisane teksty przepadną.', action: 'Porzuć', danger: true })) !== null;
  }

  close(comment: string | null): void {
    this.question.set(null);
    this.answer?.(comment);
    this.answer = null;
  }
}

@Component({
  selector: 'app-dialog',
  imports: [Icon],
  template: `
    <dialog #dialog [attr.aria-label]="title()" (close)="closed()">
      <header>
        <h2>{{ title() }}</h2>
        <button type="button" class="icon" aria-label="Zamknij" (click)="close()"><app-icon name="close" /></button>
      </header>
      <ng-content />
    </dialog>
  `,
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

  protected closed(): void {
    this.whenClosed?.();
    this.whenClosed = null;
  }
}

@Component({
  selector: 'app-question',
  template: `
    @if (ask.question(); as question) {
      <div class="backdrop" (keydown.escape)="ask.close(null)">
        <form class="question" role="alertdialog" aria-modal="true" [attr.aria-label]="question.title" (submit)="$event.preventDefault(); ask.close((line() ?? comment())?.nativeElement.value.trim() ?? '')">
          <h2>{{ question.title }}</h2>
          @if (question.text) {
            <p>{{ question.text }}</p>
          }
          @if (question.field; as field) {
            <label>{{ field.label }}<input #line required autofocus maxlength="100" [value]="field.value" /></label>
          } @else if (question.comment) {
            <label>{{ question.comment === 'required' ? 'Uwagi' : 'Wiadomość (nieobowiązkowa)' }}<textarea #comment rows="3" maxlength="2000" [required]="question.comment === 'required'"></textarea></label>
          }
          <div class="row end">
            <button type="button" (click)="ask.close(null)">Anuluj</button>
            <button type="submit" class="primary" [class.danger]="question.danger">{{ question.action }}</button>
          </div>
        </form>
      </div>
    }
  `,
})
export class QuestionDialog {
  protected readonly ask = inject(Ask);
  protected readonly line = viewChild<ElementRef<HTMLInputElement>>('line');
  protected readonly comment = viewChild<ElementRef<HTMLTextAreaElement>>('comment');
}
