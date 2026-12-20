import { Component, computed, inject, input, resource } from '@angular/core';
import { Icon, type IconName } from '../core/icon';
import { MEDIA_KINDS, MEDIA_STATES, nameOf } from '../core/labels';
import { MediaPreviews } from './media-previews';

@Component({
  selector: 'app-media-thumb',
  imports: [Icon],
  template: `
    @if (preview.hasValue() && preview.value(); as media) {
      <img [src]="media.url" alt="" loading="lazy" />
    } @else {
      <app-icon [name]="icon()" />
      <span>{{ text() }}</span>
    }
  `,
})
export class MediaThumb {
  readonly code = input.required<string>();
  readonly kind = input.required<string>();
  readonly status = input('ready');
  private readonly previews = inject(MediaPreviews);

  protected readonly preview = resource({
    params: () => (this.kind() === 'image' && this.status() === 'ready' ? `${this.code()} ${this.previews.versionOf(this.code())}` : undefined),
    loader: ({ params }) => this.previews.get(params.split(' ')[0], 'image'),
  });
  protected readonly icon = computed<IconName>(() => (this.status() !== 'ready' ? 'clock' : (({ audio: 'audio', video: 'video', image: 'image' }) as Record<string, IconName>)[this.kind()] ?? 'attachment'));
  protected readonly text = computed(() => (this.status() === 'ready' ? nameOf(MEDIA_KINDS, this.kind()) : nameOf(MEDIA_STATES, this.status())));
}
