import { ChangeDetectionStrategy, Component, computed, inject, input, resource } from '@angular/core';
import { Icon, type IconName } from '../../../shared/icon/icon';
import { MEDIA_KINDS, MEDIA_STATES, nameOf } from '../../../shared/labels';
import { PlayTime } from '../../../shared/pipes/play-time';
import { MediaPreviews } from '../media-previews';

@Component({
  selector: 'app-media-thumb',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [Icon, PlayTime],
  host: { '[attr.data-kind]': 'kind()' },
  templateUrl: './media-thumb.html',
  styleUrl: './media-thumb.scss',
})
export class MediaThumb {
  readonly code = input.required<string>();
  readonly kind = input.required<string>();
  readonly status = input('ready');
  /** The name of the file; a file to download shows its extension. */
  readonly name = input('');
  /** How long a recording plays, in seconds. */
  readonly duration = input<number | null>();
  /** The file lies in the bin. */
  readonly binned = input(false);
  private readonly previews = inject(MediaPreviews);

  protected readonly preview = resource({
    params: () => (this.kind() === 'image' && this.status() === 'ready' ? { code: this.code(), binned: this.binned(), version: this.previews.versionOf(this.code()) } : undefined),
    loader: ({ params }) => this.previews.get(params.code, 'image', params.binned),
  });
  protected readonly icon = computed<IconName>(() => (this.status() !== 'ready' ? 'clock' : (({ audio: 'audio', video: 'video', image: 'image' }) as Record<string, IconName>)[this.kind()] ?? 'attachment'));
  protected readonly text = computed(() => (this.status() === 'ready' ? nameOf(MEDIA_KINDS, this.kind()) : nameOf(MEDIA_STATES, this.status())));
  protected readonly extension = computed(() => {
    const name = this.name();
    const dot = name.lastIndexOf('.');
    return this.kind() === 'attachment' && this.status() === 'ready' && dot > 0 ? name.slice(dot + 1, dot + 6).toUpperCase() : '';
  });
}
