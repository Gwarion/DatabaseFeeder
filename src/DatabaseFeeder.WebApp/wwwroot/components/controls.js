export const byId = id => document.getElementById(id);
export const formatNumber = value => new Intl.NumberFormat().format(value);
export const formatBounds = ({ min, max }) => min === max ? formatNumber(min) : `${formatNumber(min)}–${formatNumber(max)}`;

export function element(tag, text, className) {
  const node = document.createElement(tag);
  if (text !== undefined) node.textContent = text;
  if (className) node.className = className;
  return node;
}

export function option(label, value) {
  const node = element('option', label);
  node.value = value;
  return node;
}

export function field(label, control) {
  const wrapper = element('div', undefined, 'field');
  const caption = element('label', label);
  caption.htmlFor = control.id;
  wrapper.append(caption, control);
  return wrapper;
}

export function integerInput(id, value, min) {
  const input = element('input');
  Object.assign(input, { id, type: 'number', min: String(min), step: '1', value });
  return input;
}
