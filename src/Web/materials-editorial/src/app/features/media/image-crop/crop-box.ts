/** The part of a picture that stays, in fractions of its width and height. */
export interface CropBox {
  x: number;
  y: number;
  w: number;
  h: number;
}

export type Grip = 'move' | 'nw' | 'se';

const LEAST = 0.05;
const clamp = (value: number, from: number, to: number) => Math.min(Math.max(value, from), to);

/** The largest box of the proportions in the middle of the picture; the whole picture without proportions. */
export function largest(ratio: number | null): CropBox {
  if (!ratio) return { x: 0, y: 0, w: 1, h: 1 };
  const w = Math.min(1, ratio);
  const h = w / ratio;
  return { x: (1 - w) / 2, y: (1 - h) / 2, w, h };
}

/**
 * The box after it was dragged by a grip. The box never leaves the picture.
 * `ratio` is the width of the box to its height, both in fractions of the picture; null leaves them free.
 */
export function dragged(from: CropBox, grip: Grip, dx: number, dy: number, ratio: number | null): CropBox {
  if (grip === 'move') return { ...from, x: clamp(from.x + dx, 0, 1 - from.w), y: clamp(from.y + dy, 0, 1 - from.h) };

  if (grip === 'se') {
    let w = clamp(from.w + dx, LEAST, 1 - from.x);
    let h = clamp(from.h + dy, LEAST, 1 - from.y);
    if (ratio) {
      h = w / ratio;
      if (from.y + h > 1) {
        h = 1 - from.y;
        w = h * ratio;
      }
    }
    return { x: from.x, y: from.y, w, h };
  }

  const right = from.x + from.w;
  const bottom = from.y + from.h;
  let w = right - clamp(from.x + dx, 0, right - LEAST);
  let h = bottom - clamp(from.y + dy, 0, bottom - LEAST);
  if (ratio) {
    h = w / ratio;
    if (h > bottom) {
      h = bottom;
      w = h * ratio;
    }
  }
  return { x: right - w, y: bottom - h, w, h };
}
