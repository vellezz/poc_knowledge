import { Pipe, type PipeTransform } from '@angular/core';
import { dayOf } from '../labels';

/** A day in words, e.g. 3 grudnia 2026. */
@Pipe({ name: 'longDay' })
export class LongDay implements PipeTransform {
  transform(value: string): string {
    return dayOf(value);
  }
}
