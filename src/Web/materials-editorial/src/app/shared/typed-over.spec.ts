import { linkedSignal, signal } from '@angular/core';
import { typedOver } from './typed-over';

describe('fields typed over what is stored', () => {
  const stored = signal({ place: 'a pl', stored: { alt: 'Okno', caption: '' } });
  const fields = linkedSignal<{ place: string; stored: { alt: string; caption: string } }, { alt: string; caption: string }>({ source: stored, computation: typedOver });

  it('keeps what is being typed when another field is saved or the file is read again', () => {
    fields.set({ alt: 'Okno o świcie', caption: 'Poranek' });

    stored.set({ place: 'a pl', stored: { alt: 'Okno o świcie', caption: '' } }); // the description was saved, the caption is still being typed

    expect(fields()).toEqual({ alt: 'Okno o świcie', caption: 'Poranek' });
  });

  it('takes what someone else stored in a field that was not touched', () => {
    stored.set({ place: 'a pl', stored: { alt: 'Okno wieczorem', caption: '' } });

    expect(fields()).toEqual({ alt: 'Okno wieczorem', caption: 'Poranek' });
  });

  it('starts from what is stored for another file or another language', () => {
    stored.set({ place: 'a en', stored: { alt: 'Window', caption: '' } });

    expect(fields()).toEqual({ alt: 'Window', caption: '' });
  });
});
