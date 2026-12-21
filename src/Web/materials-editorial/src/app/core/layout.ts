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
  /** How big the sheet being written on is shown, in percent, as in a word processor. */
  readonly zoom = signal(100);
  /** How wide the sheet was at its usual size; shown bigger or smaller it keeps that width, whatever room is left for it. */
  readonly sheetWidth = signal(0);
  /** Whether the settings or the remarks were chosen beside a version, by the version; another version starts with its own. */
  readonly sideTab = signal<{ version: string; tab: 'settings' | 'remarks' } | null>(null);
  /** The device of the last preview. */
  readonly device = signal<Device>('pc');
  /** The preview takes the whole window, without the navigation. */
  readonly previewing = signal(false);
}
