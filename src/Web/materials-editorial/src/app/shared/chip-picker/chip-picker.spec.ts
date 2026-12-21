import { TestBed } from '@angular/core/testing';
import { ChipPicker } from './chip-picker';

describe('choice of several positions', () => {
  it('opens the list of the rest on a click, narrows it while typing without Polish letters, and takes a position by a click or Enter', async () => {
    const fixture = TestBed.createComponent(ChipPicker);
    fixture.componentRef.setInput('label', 'Kategorie');
    fixture.componentRef.setInput('options', [{ code: 'sen', name: 'Sen' }, { code: 'stres', name: 'Stres' }, { code: 'zoladek', name: 'Żołądek' }]);
    fixture.componentRef.setInput('value', ['sen']);
    const chosen: string[][] = [];
    fixture.componentInstance.value.subscribe(codes => chosen.push(codes));
    await fixture.whenStable();

    const page: HTMLElement = fixture.nativeElement;
    const names = () => [...page.querySelectorAll('[role=option]')].map(option => option.textContent!.trim());
    const box = page.querySelector('input')!;
    expect(names()).toEqual([]);

    box.dispatchEvent(new Event('focus'));
    await fixture.whenStable();
    expect(names()).toEqual(['Stres', 'Żołądek']);

    box.value = 'zol';
    box.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    expect(names()).toEqual(['Żołądek']);
    box.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await fixture.whenStable();
    expect(box.value).toBe('');
    expect(names()).toEqual(['Stres']);

    page.querySelector('[role=option]')!.dispatchEvent(new MouseEvent('mousedown'));
    await fixture.whenStable();
    expect(chosen).toEqual([['sen', 'zoladek'], ['sen', 'zoladek', 'stres']]);
  });
});
