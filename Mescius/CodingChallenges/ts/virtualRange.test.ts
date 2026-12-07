// Run with: node --experimental-strip-types --test ts/virtualRange.test.ts   (Node 22.6+; Node 23.6+ strips types by default)
// Practice mode (tests YOUR code in ts/practice/): set the environment variable PRACTICE=1. See START-HERE.md.
import { test } from "node:test";
import assert from "node:assert/strict";

const { RowHeightIndex, getVisibleRange, debounce }: typeof import("./virtualRange.ts") =
  await import(process.env.PRACTICE ? "./practice/virtualRange.ts" : "./virtualRange.ts");

test("offsets and totals with uniform heights", () => {
  const idx = new RowHeightIndex(1000, 20);
  assert.equal(idx.totalHeight, 20_000);
  assert.equal(idx.offsetOf(10), 200);
  assert.equal(idx.rowAt(0), 0);
  assert.equal(idx.rowAt(19.9), 0);
  assert.equal(idx.rowAt(20), 1);
  assert.equal(idx.rowAt(1e9), 999);
});

test("height updates are reflected in O(log n) queries", () => {
  const idx = new RowHeightIndex(10, 10);
  idx.setHeight(2, 50); // row 2 now spans 20..70
  assert.equal(idx.offsetOf(3), 70);
  assert.equal(idx.totalHeight, 140);
  assert.equal(idx.rowAt(25), 2);
  assert.equal(idx.rowAt(69), 2);
  assert.equal(idx.rowAt(70), 3);
});

test("zero-height (collapsed) rows are skipped", () => {
  const idx = new RowHeightIndex(5, 10);
  idx.setHeight(1, 0);
  idx.setHeight(2, 0);
  assert.equal(idx.rowAt(10), 3);
});

test("matches a brute-force implementation on random data", () => {
  const n = 500;
  const idx = new RowHeightIndex(n, 24);
  const heights = new Array<number>(n).fill(24);
  let seed = 42;
  const rand = () => ((seed = (seed * 1103515245 + 12345) % 2 ** 31) / 2 ** 31);
  for (let k = 0; k < 300; k++) {
    const row = Math.floor(rand() * n);
    const h = Math.floor(rand() * 80);
    idx.setHeight(row, h);
    heights[row] = h;
  }
  for (let k = 0; k < 300; k++) {
    const y = rand() * idx.totalHeight;
    let acc = 0;
    let expected = 0;
    for (let i = 0; i < n; i++) {
      if (acc + heights[i] > y) { expected = i; break; }
      acc += heights[i];
    }
    assert.equal(idx.rowAt(y), expected, `y=${y}`);
  }
});

test("visible range includes overscan and clamps at the end", () => {
  const idx = new RowHeightIndex(100, 20);
  const r = getVisibleRange(idx, 200, 100, 2); // rows 10..14 visible
  assert.deepEqual(r, { start: 8, end: 17, offsetTop: 160, totalHeight: 2000 });

  const end = getVisibleRange(idx, 999_999, 100, 2); // scrolled past the end
  assert.equal(end.end, 100);
  assert.equal(end.start, 93);
});

test("empty grid", () => {
  assert.deepEqual(getVisibleRange(new RowHeightIndex(0, 20), 0, 500), { start: 0, end: 0, offsetTop: 0, totalHeight: 0 });
});

test("debounce calls once with the latest arguments", async () => {
  const calls: number[] = [];
  const d = debounce((n: number) => calls.push(n), 20);
  d(1); d(2); d(3);
  await new Promise((r) => setTimeout(r, 50));
  assert.deepEqual(calls, [3]);

  d(4);
  d.cancel();
  await new Promise((r) => setTimeout(r, 30));
  assert.deepEqual(calls, [3]);

  d(5);
  d.flush();
  assert.deepEqual(calls, [3, 5]);
});
