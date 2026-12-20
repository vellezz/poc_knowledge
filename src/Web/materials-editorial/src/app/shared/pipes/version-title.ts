import { Pipe, type PipeTransform } from '@angular/core';
import { versionName, type VersionLike } from '../labels';

/** The number of a version with its state. */
@Pipe({ name: 'versionTitle' })
export class VersionTitle implements PipeTransform {
  transform(value: VersionLike): string {
    return versionName(value);
  }
}
