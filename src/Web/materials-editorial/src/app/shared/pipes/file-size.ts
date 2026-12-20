import { Pipe, type PipeTransform } from '@angular/core';
import { fileSize } from '../labels';

/** The size of a file in the unit that reads best. */
@Pipe({ name: 'fileSize' })
export class FileSize implements PipeTransform {
  transform(value: number | null | undefined): string {
    return fileSize(value);
  }
}
