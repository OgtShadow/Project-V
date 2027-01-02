/** Where the left edge of the bar stands. The place is a part of the screen, so it fits every screen, and near the right edge the bar grows to the left. */
export const leftEdge = (place, screen, width, margin, rest) =>
  Math.max(margin, Math.min((place ?? 1 / 8) * screen + (place == null ? margin : 0), screen - margin - rest - width));

/** A press that moves far enough is a drag, and a shorter one stays a click. Returns a way to end the drag from outside. */
export function dragging(handle, { start, move, end }, enough = 4) {
  let from = null, dragged = false;
  const finish = () => {
    const moved = from && dragged;
    from = null;
    if (moved) end();
  };
  handle.addEventListener('pointerdown', event => {
    if (event.button !== 0) return;
    [from, dragged] = [{ x: event.clientX, y: event.clientY }, false];
    handle.setPointerCapture(event.pointerId); // the pointer may leave the window
  });
  handle.addEventListener('pointermove', event => {
    if (!from) return;
    const x = event.clientX - from.x;
    if (!dragged) {
      if (Math.hypot(x, event.clientY - from.y) < enough) return;
      dragged = true;
      start(from);
    }
    move(x);
  });
  for (const name of ['pointerup', 'pointercancel', 'lostpointercapture']) handle.addEventListener(name, finish);
  // The browser sends a click also after a drag. This handler has to be added before the one that opens something.
  handle.addEventListener('click', event => { if (dragged && event.detail > 0) event.stopImmediatePropagation(); });
  return finish;
}
