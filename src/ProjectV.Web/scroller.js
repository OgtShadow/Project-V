// A scroll bar over the padding of the tiles, for a page that scrolls as a whole. The one of the browser would take place beside the tiles and make them narrower.
import { element } from './elements.js';

/** @param page has the class scrolls and lies in an element with a position */
export function scroller(page) {
  const thumb = element('div', { class: 'thumb', 'aria-hidden': true }); // the page itself scrolls with the keyboard and the wheel
  page.after(thumb);

  function place() {
    const { clientHeight: seen, scrollHeight: all, scrollTop, offsetTop } = page;
    thumb.hidden = all <= seen + 1; // a part of a pixel is not worth scrolling
    if (thumb.hidden) return;
    thumb.style.height = `${100 * seen / all * seen / page.parentElement.clientHeight}%`;
    thumb.style.top = `${offsetTop}px`;
    thumb.style.translate = `0 ${(seen - thumb.offsetHeight) * scrollTop / (all - seen)}px`;
  }
  page.addEventListener('scroll', place);
  const sizes = new ResizeObserver(place);
  for (const part of [page, ...page.children]) sizes.observe(part);

  let caught;
  thumb.addEventListener('pointerdown', event => {
    thumb.setPointerCapture(event.pointerId);
    caught = { y: event.clientY, top: page.scrollTop };
  });
  thumb.addEventListener('pointermove', event => {
    if (!thumb.hasPointerCapture(event.pointerId)) return;
    page.scrollTop = caught.top + (event.clientY - caught.y) * (page.scrollHeight - page.clientHeight) / (page.clientHeight - thumb.offsetHeight);
  });
  thumb.addEventListener('wheel', event => page.scrollBy(0, event.deltaY), { passive: true });
}
