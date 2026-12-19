import { Component, computed, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { newestOf, type VersionLike } from './labels';
import { StateBadge } from './ui';

type Version = VersionLike & { isStale?: boolean };

/** The state of one language in a list: what readers get, and next to it the newer version somebody works on. */
@Component({
  selector: 'app-language-cell',
  imports: [RouterLink, StateBadge],
  host: { class: 'row wrap' },
  template: `
    @for (version of shown(); track version.id) {
      <a class="plain" [routerLink]="[home(), owner(), version.id]" [attr.aria-label]="title() + ' · ' + language() + ' · wersja ' + version.versionNo">
        <app-state [state]="version.state" [stale]="!!version.isStale" />
      </a>
    } @empty {
      <app-state />
    }
  `,
})
export class LanguageCell {
  readonly home = input.required<string>();
  readonly owner = input.required<string>();
  readonly title = input.required<string>();
  readonly language = input.required<string>();
  readonly versions = input.required<readonly Version[]>();

  protected readonly shown = computed(() => {
    const newest = newestOf(this.versions(), this.language());
    const published = this.versions().find(version => version.language === this.language() && version.state === 'published');
    return [...new Set([published, newest])].filter(version => !!version);
  });
}
