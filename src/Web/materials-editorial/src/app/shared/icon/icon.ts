import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

const PATHS = {
  back: 'M12 4l-6 6 6 6',
  forward: 'M8 4l6 6-6 6',
  close: 'M5 5l10 10M15 5L5 15',
  grip: 'M7 5h.01M13 5h.01M7 10h.01M13 10h.01M7 15h.01M13 15h.01',
  plus: 'M10 4v12M4 10h12',
  minus: 'M4 10h12',
  upload: 'M10 15V4M5 9l5-5 5 5M4 17h12',
  eye: 'M2 10s3-5 8-5 8 5 8 5-3 5-8 5-8-5-8-5zM10 8a2 2 0 1 0 0 4 2 2 0 0 0 0-4',
  undo: 'M7 4L3 8l4 4M3 8h9a4 4 0 0 1 0 8H9',
  redo: 'M13 4l4 4-4 4M17 8H8a4 4 0 0 0 0 8h3',
  find: 'M9 4a5 5 0 1 0 0 10A5 5 0 0 0 9 4zM13 13l4 4',
  keys: 'M2 5h16v10H2zM5 8h.01M9 8h.01M13 8h.01M6 12h8',
  side: 'M3 4h14v12H3zM12 4v12',
  heading1: 'M4 4v12M11 4v12M4 10h7M15 8l2-1v9',
  heading2: 'M4 4v12M11 4v12M4 10h7M14 8h3v3l-3 4h3',
  list: 'M8 5h9M8 10h9M8 15h9M3 5h.01M3 10h.01M3 15h.01',
  numbers: 'M8 5h9M8 10h9M8 15h9M3 4v3M3 13h2l-2 3h2',
  image: 'M3 4h14v12H3zM3 14l4-4 3 3 3-4 4 4',
  gallery: 'M6 3h11v10H6zM3 7v10h11',
  video: 'M3 4h14v12H3zM9 8v4l3-2z',
  audio: 'M4 8v4M8 5v10M12 7v6M16 4v12',
  attachment: 'M6 3h6l3 3v11H6zM12 3v3h3',
  callout: 'M3 5h14v10H3zM6 8h6',
  quote: 'M4 12V8l3-3M11 12V8l3-3',
  stat: 'M5 7l3-3v12M12 4h4v5h-4v7h4',
  takeaways: 'M4 10l4 4 8-9',
  checklist: 'M3 4h4v4H3zM3 12h4v4H3zM11 6h6M11 14h6',
  expandable: 'M4 5h12M4 10h12M7 14l3 3 3-3',
  faq: 'M7 7a3 3 0 1 1 4 3c-1 .5-1 1-1 2M10 15h.01',
  table: 'M3 4h14v12H3zM3 9h14M10 4v12',
  line: 'M3 10h14',
  card: 'M3 5h14v10H3zM6 8h3v4H6zM12 9h3',
  link: 'M8 11a3 3 0 0 0 4 0l3-3a3 3 0 0 0-4-4l-1 1M12 9a3 3 0 0 0-4 0l-3 3a3 3 0 0 0 4 4l1-1',
  circle: 'M10 4a6 6 0 1 0 0 12 6 6 0 0 0 0-12z',
  term: 'M4 4h5a2 2 0 0 1 2 2v10a2 2 0 0 0-2-2H4zM16 4h-3a2 2 0 0 0-2 2v10a2 2 0 0 1 2-2h3z',
  cite: 'M4 5h8M4 10h8M4 15h5M15 4l2-1v6',
  clock: 'M10 3a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM10 6v4l3 2',
  quiz: 'M4 4h12v12H4zM7 10l2 2 4-5',
} as const;

export type IconName = keyof typeof PATHS;

@Component({
  selector: 'app-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { 'aria-hidden': 'true' },
  templateUrl: './icon.html',
  styleUrl: './icon.scss',
})
export class Icon {
  readonly name = input.required<IconName>();
  protected readonly path = computed(() => PATHS[this.name()]);
}
