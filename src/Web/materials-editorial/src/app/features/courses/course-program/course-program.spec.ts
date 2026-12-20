import { TestBed } from '@angular/core/testing';
import { Ask } from '../../../core/ask';
import { fakeApi } from '../../../testing/fake-api.fixture';
import { CourseProgram } from './course-program';
import { lessonState, type Module, withLesson } from '../course-plan';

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
    const step = async (lesson: string, key: string) => {
      (fixture.nativeElement as HTMLElement).querySelector(`button[aria-label="Przesuń lekcję: ${lesson}"]`)!.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
      await fixture.whenStable();
    };
    const order = () => fixture.componentInstance.modules().map(module => module.lessons.map(one => one.contentId).join(''));
    return { press, step, order };
  }

  it('moves a lesson inside a module and over its edge', async () => {
    const { step, order } = await open([{ title: 'M1', lessons: [lesson('a'), lesson('b')] }, { title: 'M2', lessons: [lesson('c')] }]);
    await step('a', 'ArrowDown');
    expect(order()).toEqual(['ba', 'c']);
    await step('a', 'ArrowDown');
    expect(order()).toEqual(['b', 'ac']);
    await step('a', 'ArrowUp');
    expect(order()).toEqual(['ba', 'c']);
  });

  it('keeps adding lessons to the same module when modules move or disappear', async () => {
    fakeApi({});
    const fixture = TestBed.createComponent(CourseProgram);
    fixture.componentRef.setInput('modules', [{ title: 'M1', lessons: [] }, { title: 'M2', lessons: [] }, { title: 'M3', lessons: [] }]);
    fixture.componentRef.setInput('filling', 1);
    const adding: (number | null)[] = [];
    fixture.componentInstance.adding.subscribe(module => {
      adding.push(module);
      fixture.componentRef.setInput('filling', module);
    });
    await fixture.whenStable();
    const element = fixture.nativeElement as HTMLElement;
    const arrow = async (module: number, key: string) => {
      element.querySelector(`button[aria-label="Przesuń moduł ${module}"]`)!.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true }));
      await fixture.whenStable();
    };
    const drop = async (index: number) => {
      [...element.querySelectorAll<HTMLButtonElement>('button[aria-label="Usuń moduł"]')][index].click();
      await fixture.whenStable();
    };

    await arrow(1, 'ArrowDown'); // M1 goes under M2, which is now the first
    await arrow(1, 'ArrowDown'); // M2 itself goes under M1
    await drop(0); // M1 disappears from above it
    await drop(0); // and then M2 itself

    expect(fixture.componentInstance.modules().map(({ title }) => title)).toEqual(['M3']);
    expect(adding).toEqual([0, 1, 0, null]);
  });

  it('puts a lesson at an exact place and never twice', () => {
    const modules = [{ title: 'M1', lessons: [lesson('a'), lesson('b'), lesson('c')] }, { title: 'M2', lessons: [] }];
    const order = (changed: Module[]) => changed.map(module => module.lessons.map(one => one.contentId).join(''));
    expect(order(withLesson(modules, lesson('x'), { module: 0, lesson: 1 }))).toEqual(['axbc', '']);
    expect(order(withLesson(modules, lesson('a'), { module: 0, lesson: 3 }))).toEqual(['bca', '']);
    expect(order(withLesson(modules, lesson('c'), { module: 0, lesson: 0 }))).toEqual(['cab', '']);
    expect(order(withLesson(modules, lesson('b'), { module: 1, lesson: 0 }))).toEqual(['ac', 'b']);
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
