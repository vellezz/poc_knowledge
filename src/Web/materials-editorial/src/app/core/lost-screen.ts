import { inject, linkedSignal, Injectable } from '@angular/core';
import { type Navigation, type NavigationError, Router } from '@angular/router';

/** A screen that could not be opened: its part of the panel did not come, or what it leads to could not be read. */
@Injectable({ providedIn: 'root' })
export class LostScreen {
  private readonly router = inject(Router);
  /** Kept until the next screen is asked for. */
  readonly address = linkedSignal<Navigation | null, string | null>({
    source: this.router.currentNavigation,
    computation: (going, before) => (going ? null : (before?.value ?? null)),
  });

  lost({ url }: NavigationError): void {
    this.address.set(url);
  }

  /** The whole panel again: a part that did not come may be a part of a version that is no longer there. */
  again(): void {
    location.hash = this.address() ?? '';
    location.reload();
  }
}
