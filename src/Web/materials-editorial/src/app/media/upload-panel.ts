import { Component, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { fileSize } from '../core/labels';
import { type Upload, UploadQueue } from './upload-queue';

/** What is being added, in the corner of every screen. */
@Component({
  selector: 'app-upload-panel',
  host: { class: 'uploads', role: 'region', 'aria-label': 'Wgrywanie plików', '(window:beforeunload)': 'warn($event)' },
  template: `
    <div class="row between">
      <b role="status">{{ queue.left() ? 'Wgrywanie plików: ' + queue.left() : 'Wgrywanie zakończone' }}</b>
      @if (!queue.left()) {
        <button type="button" class="quiet" (click)="queue.clear()">Zamknij</button>
      }
    </div>
    <ul>
      @for (upload of queue.uploads(); track upload.id) {
        <li>
          <div class="row">
            <span class="grow"><b>{{ upload.file.name }}</b><span class="small" [class.warn]="upload.state === 'refused'">{{ textOf(upload) }}</span></span>
            @switch (upload.state) {
              @case ('done') {
                <button type="button" [attr.aria-label]="'Pokaż: ' + upload.file.name" (click)="show(upload.code)">Pokaż</button>
              }
              @case ('same') {
                <button type="button" (click)="queue.drop(upload.id); show(upload.code)">Pokaż go</button>
                <button type="button" (click)="queue.addAnyway(upload.id)">Dodaj mimo to</button>
              }
              @case ('refused') {}
              @default {
                <button type="button" [attr.aria-label]="'Przerwij: ' + upload.file.name" (click)="queue.drop(upload.id)">Przerwij</button>
              }
            }
          </div>
          @if (upload.state === 'going') {
            <progress max="100" [attr.value]="upload.percent" [attr.aria-label]="upload.file.name"></progress>
          }
        </li>
      }
    </ul>
    @if (!queue.left() && images().length) {
      <button type="button" class="primary" (click)="describe()">Opisz dodane obrazy ({{ images().length }})</button>
    }
  `,
})
export class UploadPanel {
  protected readonly queue = inject(UploadQueue);
  private readonly router = inject(Router);
  protected readonly images = computed(() => this.queue.uploads().filter(({ state, kind }) => state === 'done' && kind === 'image').map(({ code }) => code));

  protected textOf({ state, why, file, percent }: Upload): string {
    switch (state) {
      case 'waiting':
        return `${fileSize(file.size)}, czeka`;
      case 'going':
        return fileSize(file.size) + (percent === null ? '' : `, ${percent}%`);
      case 'done':
        return 'Dodano';
      case 'same':
        return 'Taki plik już tu jest.';
      case 'refused':
        return why;
    }
  }

  protected show(file: string): void {
    void this.router.navigate(['/media'], { queryParams: { file } });
  }

  protected describe(): void {
    const describe = this.images().join(',');
    this.queue.clear();
    void this.router.navigate(['/media'], { queryParams: { describe } });
  }

  protected warn(event: Event): void {
    if (this.queue.left()) event.preventDefault();
  }
}
