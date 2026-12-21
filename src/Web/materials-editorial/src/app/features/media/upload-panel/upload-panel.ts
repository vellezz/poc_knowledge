import { ButtonDirective } from 'primeng/button';
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { fileSize } from '../../../shared/labels';
import { type Upload, UploadQueue } from '../upload-queue';

/** What is being added, in the corner of every screen. */
@Component({
  selector: 'app-upload-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ButtonDirective],
  host: { class: 'uploads', role: 'region', 'aria-label': 'Wgrywanie plików', '(window:beforeunload)': 'warn($event)' },
  templateUrl: './upload-panel.html',
  styleUrl: './upload-panel.scss',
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
