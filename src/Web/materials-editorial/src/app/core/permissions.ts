import { inject, Injectable } from '@angular/core';
import { TokenBridge } from './token-bridge';

export const SCOPES = {
  write: 'materials.content.write',
  review: 'materials.content.review',
  publish: 'materials.content.publish',
  delete: 'materials.content.delete',
  dictionaries: 'materials.dictionaries.write',
  mediaWrite: 'media.write',
  mediaDelete: 'media.delete',
} as const;

/** What the user may do, read from the token. It only decides what to show: the service checks every request itself. */
@Injectable({ providedIn: 'root' })
export class Permissions {
  private readonly bridge = inject(TokenBridge);

  /** A token that cannot be read hides nothing; the service will refuse what is not allowed. */
  can(permission: keyof typeof SCOPES): boolean {
    return this.bridge.scopes()?.has(SCOPES[permission]) ?? true;
  }
}
