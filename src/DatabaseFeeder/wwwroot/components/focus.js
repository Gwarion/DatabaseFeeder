/** Remembers the focused control before a re-render and focuses its replacement afterwards. */
export function captureFocus() {
  const active = document.activeElement;

  const id = active?.id;
  const label = active?.getAttribute('aria-label');
  const tag = active?.tagName;

  return () => {
    const replacement = id
      ? document.getElementById(id)
      : label
        ? [...document.querySelectorAll('[aria-label]')].find(element => element.tagName === tag && element.getAttribute('aria-label') === label)
        : null;

    if (replacement && !replacement.disabled) replacement.focus({ preventScroll: true });
  };
}
