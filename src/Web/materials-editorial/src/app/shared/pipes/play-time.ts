import { Pipe, type PipeTransform } from '@angular/core';
import { playTime } from '../labels';

@Pipe({ name: 'playTime' })
export class PlayTime implements PipeTransform {
  transform(seconds: number | null | undefined): string {
    return playTime(seconds);
  }
}
