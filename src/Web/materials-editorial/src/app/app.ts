import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Layout } from './core/layout';
import { TokenBridge } from './core/token-bridge';
import { Icon } from './shared/icon/icon';
import { PanelProblems } from './layout/panel-problems/panel-problems';
import { QuickJump } from './layout/quick-jump/quick-jump';
import { QuestionDialog } from './shared/question-dialog/question-dialog';
import { UploadPanel } from './features/media/upload-panel/upload-panel';
import { UploadQueue } from './features/media/upload-queue';

@Component({
  selector: 'app-root',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, QuestionDialog, UploadPanel, QuickJump, PanelProblems, Icon],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  protected readonly bridge = inject(TokenBridge);
  protected readonly layout = inject(Layout);
  protected readonly uploads = inject(UploadQueue).uploads;
}
