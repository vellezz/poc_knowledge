import { Injectable, signal } from '@angular/core';

export type Device = 'pc' | 'tablet' | 'phone';

/** What the editors of a material and of a course remember about the screen as long as the panel is open. */
@Injectable({ providedIn: 'root' })
export class Layout {
  /** The settings on the right. */
  readonly settings = signal(true);
  /** How wide the settings and a library beside the document are, in pixels; zero leaves it to the screen. */
  readonly sideWidth = signal(0);
  readonly shelfWidth = signal(0);
  /** The device of the last preview. */
  readonly device = signal<Device>('pc');
  /** The preview takes the whole window, without the navigation. */
  readonly previewing = signal(false);
}
