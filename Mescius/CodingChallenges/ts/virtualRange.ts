/**
 * Challenge 10 (TypeScript): row virtualisation for a data grid with variable row heights.
 *
 * A grid with 1,000,000 rows cannot create 1,000,000 DOM rows. It renders only the rows in the
 * viewport (plus an overscan buffer) and positions them with an offset.
 *
 * Requirements:
 *  - O(log n) lookup of the first visible row for a scroll offset (binary search over prefix sums).
 *  - O(log n) height updates (row auto-fit, expand/collapse) using a Fenwick (binary indexed) tree,
 *    instead of O(n) prefix-sum rebuilds.
 *  - Overscan rows above/below to avoid blank flashes while scrolling.
 */

export interface VisibleRange {
  /** First row index to render (inclusive). */
  start: number;
  /** Last row index to render (exclusive). */
  end: number;
  /** Pixel offset of `start`, used to translate the rendered block. */
  offsetTop: number;
  /** Total scrollable height in pixels. */
  totalHeight: number;
}

export class RowHeightIndex {
  private readonly tree: Float64Array; // Fenwick tree, 1-based
  private readonly heights: Float64Array;

  constructor(count: number, defaultHeight: number) {
    if (!Number.isInteger(count) || count < 0) throw new RangeError("count must be a non-negative integer");
    if (!(defaultHeight > 0)) throw new RangeError("defaultHeight must be positive");
    this.heights = new Float64Array(count).fill(defaultHeight);
    this.tree = new Float64Array(count + 1);
    // O(n) Fenwick build.
    for (let i = 1; i <= count; i++) {
      this.tree[i] += defaultHeight;
      const parent = i + (i & -i);
      if (parent <= count) this.tree[parent] += this.tree[i];
    }
  }

  get count(): number {
    return this.heights.length;
  }

  /** Sets one row's height in O(log n). */
  setHeight(row: number, height: number): void {
    this.checkRow(row);
    if (!(height >= 0)) throw new RangeError("height must be >= 0");
    const delta = height - this.heights[row];
    this.heights[row] = height;
    for (let i = row + 1; i <= this.count; i += i & -i) this.tree[i] += delta;
  }

  getHeight(row: number): number {
    this.checkRow(row);
    return this.heights[row];
  }

  /** Sum of heights of rows [0, row). O(log n). */
  offsetOf(row: number): number {
    if (row < 0 || row > this.count) throw new RangeError(`row ${row} out of range`);
    let sum = 0;
    for (let i = row; i > 0; i -= i & -i) sum += this.tree[i];
    return sum;
  }

  get totalHeight(): number {
    return this.offsetOf(this.count);
  }

  /** Index of the row containing pixel `y` (clamped). O(log n) Fenwick descent. */
  rowAt(y: number): number {
    if (this.count === 0) return 0;
    if (y <= 0) return 0;
    let pos = 0;
    let remaining = y;
    let step = 1;
    while (step * 2 <= this.count) step *= 2;
    for (; step > 0; step >>= 1) {
      const next = pos + step;
      if (next <= this.count && this.tree[next] <= remaining) {
        pos = next;
        remaining -= this.tree[next];
      }
    }
    return Math.min(pos, this.count - 1); // pos rows lie fully above y
  }

  private checkRow(row: number): void {
    if (!Number.isInteger(row) || row < 0 || row >= this.count) throw new RangeError(`row ${row} out of range`);
  }
}

/** Computes which rows to render for the current scroll position. */
export function getVisibleRange(
  index: RowHeightIndex,
  scrollTop: number,
  viewportHeight: number,
  overscan = 3,
): VisibleRange {
  const totalHeight = index.totalHeight;
  if (index.count === 0 || viewportHeight <= 0) return { start: 0, end: 0, offsetTop: 0, totalHeight };

  const top = Math.max(0, Math.min(scrollTop, Math.max(0, totalHeight - viewportHeight)));
  const first = index.rowAt(top);
  const last = index.rowAt(top + viewportHeight - 1e-6); // last pixel inside the viewport

  const start = Math.max(0, first - overscan);
  const end = Math.min(index.count, last + 1 + overscan);
  return { start, end, offsetTop: index.offsetOf(start), totalHeight };
}

/**
 * Trailing-edge debounce with cancel/flush, e.g. to re-measure rows after resize events stop.
 * The latest arguments win.
 */
export function debounce<A extends unknown[]>(fn: (...args: A) => void, waitMs: number) {
  let timer: ReturnType<typeof setTimeout> | undefined;
  let pending: A | undefined;

  const debounced = (...args: A): void => {
    pending = args;
    if (timer !== undefined) clearTimeout(timer);
    timer = setTimeout(flush, waitMs);
  };

  function flush(): void {
    if (timer !== undefined) clearTimeout(timer);
    timer = undefined;
    if (pending) {
      const args = pending;
      pending = undefined;
      fn(...args);
    }
  }

  function cancel(): void {
    if (timer !== undefined) clearTimeout(timer);
    timer = undefined;
    pending = undefined;
  }

  return Object.assign(debounced, { flush, cancel });
}
