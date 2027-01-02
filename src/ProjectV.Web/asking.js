// The question about consent in the quick bar: Win + Alt + V and then Enter agrees to it, once.

/**
 * @param field the field for typing, with its value
 * @param now a clock in milliseconds
 */
export function asking(field, now = () => performance.now()) {
  let question = null, since = 0, draft = '';

  return {
    get question() { return question; },

    /** Null when nothing waits. What the user types now stays. */
    set(next) {
      if (next && next.actionId !== question?.actionId) since = now();
      question = next ?? null;
    },

    /** Called when the bar opens. An unfinished text would be sent by the Enter meant for the question, so it waits until the question is gone. */
    open() {
      if (question) {
        draft = field.value || draft;
        field.value = '';
      } else if (!field.value) {
        field.value = draft;
        draft = '';
      }
    },

    /** Enter in an empty field. It answers only what was visible: a question that came a moment ago has not been read yet.
     * @returns the action that the user agrees to, or null */
    accept() {
      if (!question || field.value.trim() || now() - since < 500) return null;
      const { actionId } = question;
      question = null;
      return actionId;
    },
  };
}

/** Tells a new press of a key from a key that is still held. The browser cannot: the bar hides before Enter goes up,
 * so the next Enter looks to it like the same one, still held. */
export function presses() {
  let down = false;
  return {
    /** @param held the key was already down when the bar opened */
    open(held) { down = held; },
    press() {
      const fresh = !down;
      down = true;
      return fresh;
    },
    release() { down = false; },
  };
}

/** The end tells what Enter does, so it must always fit and only the title is cut. The notification shows the whole question.
 * @param fits tells if the bar has place for the text */
export function describe({ title, button, canUndo }, fits = () => true) {
  const end = `${canUndo ? '' : ' Tego może się nie dać cofnąć.'} Enter: ${button ?? 'Tak, tym razem'}`;
  let text = (title.length > 90 ? title.slice(0, 89) + '…' : title + '.') + end;
  for (let length = Math.min(title.length, 90) - 2; length > 0 && !fits(text); length--)
    text = title.slice(0, length).trimEnd() + '…' + end;
  return text;
}
