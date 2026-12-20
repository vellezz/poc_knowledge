import { dragged, largest } from './crop-box';

describe('the box of a crop', () => {
  it('starts as the largest one of the proportions, in the middle', () => {
    expect(largest(null)).toEqual({ x: 0, y: 0, w: 1, h: 1 });
    expect(largest(0.5)).toEqual({ x: 0.25, y: 0, w: 0.5, h: 1 });
    expect(largest(2)).toEqual({ x: 0, y: 0.25, w: 1, h: 0.5 });
  });

  it('does not leave the picture when it is moved', () => {
    expect(dragged({ x: 0.5, y: 0.5, w: 0.4, h: 0.4 }, 'move', 0.5, -0.9, null)).toEqual({ x: 0.6, y: 0, w: 0.4, h: 0.4 });
  });

  it('keeps its proportions when a corner is dragged', () => {
    const box = dragged({ x: 0, y: 0.5, w: 0.2, h: 0.2 }, 'se', 0.6, 0, 1);
    expect(box.w).toBeCloseTo(0.5);
    expect(box.h).toBeCloseTo(0.5);
    const other = dragged({ x: 0.5, y: 0.2, w: 0.5, h: 0.5 }, 'nw', -0.5, 0, 2);
    expect(other.x + other.w).toBeCloseTo(1);
    expect(other.y + other.h).toBeCloseTo(0.7);
    expect(other.w / other.h).toBeCloseTo(2);
  });

  it('does not get smaller than can be caught', () => {
    expect(dragged({ x: 0, y: 0, w: 0.5, h: 0.5 }, 'se', -1, -1, null)).toEqual({ x: 0, y: 0, w: 0.05, h: 0.05 });
  });
});
