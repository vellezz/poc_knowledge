import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Dictionaries } from '../../core/dictionaries';
import { LostScreen } from '../../core/lost-screen';

/** What stops the whole panel, said above whatever screen is open. */
@Component({
  selector: 'app-panel-problems',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './panel-problems.html',
})
export class PanelProblems {
  protected readonly dictionaries = inject(Dictionaries);
  protected readonly screen = inject(LostScreen);
}
