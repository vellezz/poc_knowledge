import { Injectable, signal } from '@angular/core';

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
