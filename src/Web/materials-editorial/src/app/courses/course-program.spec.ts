import { TestBed } from '@angular/core/testing';
import { Ask } from '../core/ui';
import { fakeApi } from '../fake-api.fixture';
import { CourseProgram, lessonState, type Module } from './course-program';

const lesson = (contentId: string, state = 'published') => ({ contentId, type: 'article', versions: [{ language: 'pl', versionNo: 1, state, title: contentId }] });

describe('program of a course', () => {
  afterEach(() => vi.unstubAllGlobals());

  async function open(modules: Module[]) {
    fakeApi({});
    const fixture = TestBed.createComponent(CourseProgram);
    fixture.componentRef.setInput('modules', modules);
    await fixture.whenStable();
    const press = async (label: string, index: number) => {
      [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>(`button[aria-label="${label}"]`)][index].click();
      await fixture.whenStable();
    };
    const order = () => fixture.componentInstance.modules().map(module => module.lessons.map(one => one.contentId).join(''));
    return { press, order };
  }

  it('moves a lesson inside a module and over its edge', async () => {
    const { press, order } = await open([{ title: 'M1', lessons: [lesson('a'), lesson('b')] }, { title: 'M2', lessons: [lesson('c')] }]);
    await press('Przesuń lekcję w dół', 0);
    expect(order()).toEqual(['ba', 'c']);
    await press('Przesuń lekcję w dół', 1);
    expect(order()).toEqual(['b', 'ac']);
    await press('Przesuń lekcję w górę', 1);
    expect(order()).toEqual(['ba', 'c']);
  });

  it('asks before a module with lessons disappears, not before an empty one', async () => {
    const { press, order } = await open([{ title: 'M1', lessons: [lesson('a')] }, { title: 'M2', lessons: [] }]);
    await press('Usuń moduł', 1);
    expect(order()).toEqual(['a']);
    await press('Usuń moduł', 0);
    expect(order()).toEqual(['a']);
    TestBed.inject(Ask).close('');
    await new Promise(resolve => setTimeout(resolve));
    expect(order()).toEqual([]);
  });

  it('counts a published version of a lesson before a newer draft', () => {
    const both = { contentId: 'a', type: 'article', versions: [{ language: 'pl', versionNo: 1, state: 'published', title: '' }, { language: 'pl', versionNo: 2, state: 'draft', title: '' }] };
    expect(lessonState(both, 'pl')).toBe('published');
    expect(lessonState(both, 'en')).toBeUndefined();
    expect(lessonState(lesson('b', 'draft'), 'pl')).toBe('draft');
  });
});
