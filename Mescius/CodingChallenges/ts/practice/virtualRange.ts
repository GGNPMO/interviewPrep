/**
 * CHALLENGE 10 (practice): grid row virtualisation. Tests: ../virtualRange.test.ts
 * Read START-HERE.md, "Challenge 10", before you start.
 *
 * Run the tests against THIS file:
 *   Git Bash:    PRACTICE=1 node --experimental-strip-types --test ts/virtualRange.test.ts
 *   PowerShell:  $env:PRACTICE=1; node --experimental-strip-types --test ts/virtualRange.test.ts; Remove-Item Env:PRACTICE
 */

export interface VisibleRange {
  start: number;       // first row to render (inclusive)
  end: number;         // last row to render (exclusive)
  offsetTop: number;   // pixel position of row `start`
  totalHeight: number; // height of all rows together
}

/**
 * Stores the height of every row and answers two questions quickly:
 *   offsetOf(row): how many pixels are above this row?
 *   rowAt(y):      which row is at pixel y?
 *
 * Start simple: a plain array of heights and loops (O(n)). Make the tests pass.
 * Then improve it with a Fenwick tree (O(log n)); see START-HERE.md.
 */
export class RowHeightIndex {
  constructor(count: number, defaultHeight: number) {
    // TODO: throw RangeError for a negative count or a height <= 0
    void count; void defaultHeight;
  }

  get count(): number {
    throw new Error("Challenge 10: count");
  }

  setHeight(row: number, height: number): void {
    void row; void height;
    throw new Error("Challenge 10: setHeight");
  }

  getHeight(row: number): number {
    void row;
    throw new Error("Challenge 10: getHeight");
  }

  /** Sum of the heights of rows 0 .. row-1. */
  offsetOf(row: number): number {
    void row;
    throw new Error("Challenge 10: offsetOf");
  }

  get totalHeight(): number {
    throw new Error("Challenge 10: totalHeight");
  }

  /** The row that contains pixel y. Clamp: y <= 0 -> 0, y past the end -> last row. Skip zero-height rows. */
  rowAt(y: number): number {
    void y;
    throw new Error("Challenge 10: rowAt");
  }
}

/** Which rows to draw for the current scroll position, plus `overscan` extra rows above and below. */
export function getVisibleRange(
  index: RowHeightIndex,
  scrollTop: number,
  viewportHeight: number,
  overscan = 3,
): VisibleRange {
  void index; void scrollTop; void viewportHeight; void overscan;
  throw new Error("Challenge 10: getVisibleRange");
}

/**
 * Wait until calls stop for `waitMs`, then call fn once with the LAST arguments.
 * The returned function also has flush() (call now) and cancel() (forget the pending call).
 */
export function debounce<A extends unknown[]>(fn: (...args: A) => void, waitMs: number) {
  void fn; void waitMs;
  const debounced = (...args: A): void => {
    void args;
    throw new Error("Challenge 10: debounce");
  };
  return Object.assign(debounced, {
    flush(): void { throw new Error("Challenge 10: flush"); },
    cancel(): void { throw new Error("Challenge 10: cancel"); },
  });
}
