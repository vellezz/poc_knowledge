import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Layout } from './core/layout';
import { TokenBridge } from './core/token-bridge';
import { Icon } from './core/icon';
import { QuickJump } from './core/quick-jump';
import { QuestionDialog } from './core/ui';
import { UploadPanel } from './media/upload-panel';
import { UploadQueue } from './media/upload-queue';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, QuestionDialog, UploadPanel, QuickJump, Icon],
  template: `
    <header class="top" [hidden]="layout.previewing()">
      <strong>Redakcja</strong>
      <nav aria-label="Redakcja">
        <a routerLink="/materials" routerLinkActive="current" ariaCurrentWhenActive="page">Materiały</a>
        <a routerLink="/courses" routerLinkActive="current" ariaCurrentWhenActive="page">Kursy</a>
        <a routerLink="/media" routerLinkActive="current" ariaCurrentWhenActive="page">Media</a>
        <a routerLink="/dictionaries" routerLinkActive="current" ariaCurrentWhenActive="page">Słowniki</a>
      </nav>
      <button type="button" class="seek" aria-label="Szukaj w panelu" title="Szukaj w materiałach, kursach i mediach" (click)="jump.open()"><app-icon name="find" />Szukaj<kbd>/</kbd></button>
    </header>
    @switch (bridge.state()) {
      @case ('no-host') {
        <p class="notice" role="alert">Panel działa wewnątrz aplikacji głównej. Otwórz go z jej menu.</p>
      }
      @case ('no-answer') {
        <p class="notice" role="alert">Aplikacja główna nie przekazała danych logowania. Odśwież stronę albo zaloguj się ponownie.</p>
      }
    }
    @if (bridge.state() !== 'no-host') {
      <router-outlet />
    }
    @defer (when uploads().length) {
      @if (uploads().length) {
        <app-upload-panel />
      }
    }
    <app-quick-jump #jump />
    <app-question />
  `,
})
export class App {
  protected readonly bridge = inject(TokenBridge);
  protected readonly layout = inject(Layout);
  protected readonly uploads = inject(UploadQueue).uploads;
}
