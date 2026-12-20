import { TestBed } from '@angular/core/testing';
import { ChipPicker } from './chip-picker';

describe('choice of several positions', () => {
  it('takes a position once its whole name is typed, whatever the case, and offers only the rest', async () => {
    const fixture = TestBed.createComponent(ChipPicker);
    fixture.componentRef.setInput('label', 'Kategorie');
    fixture.componentRef.setInput('options', [{ code: 'sen', name: 'Sen' }, { code: 'stres', name: 'Stres' }]);
    fixture.componentRef.setInput('selected', ['sen']);
    const chosen: string[][] = [];
    fixture.componentInstance.selectedChange.subscribe(codes => chosen.push(codes));
    await fixture.whenStable();

    const page: HTMLElement = fixture.nativeElement;
    expect([...page.querySelectorAll('option')].map(option => option.value)).toEqual(['Stres']);
    const box = page.querySelector('input')!;
    for (const typed of ['str', 'STRES']) {
      box.value = typed;
      box.dispatchEvent(new Event('input'));
    }
    expect(chosen).toEqual([['sen', 'stres']]);
    expect(box.value).toBe('');
  });
});
