/**
 * Small DOM helpers shared by the page: element and form field creation, number formatting,
 * and buttons that need a second click within a few seconds to confirm.
 */
import { CONFIRM_MS } from '../core/constants.js';

export const byId = id => document.getElementById(id);

export function bindConfirmButton(button, armedLabel, onConfirm) {
  const label = button.textContent;
  let disarmTimer;

  const disarm = () => {
    clearTimeout(disarmTimer);
    button.textContent = label;
    button.classList.remove('armed');
    delete button.dataset.armed;
  };

  button.addEventListener('click', () => {
    if (button.dataset.armed) {
      disarm();
      onConfirm();
      return;
    }

    button.dataset.armed = 'true';
    button.classList.add('armed');
    button.textContent = armedLabel;
    disarmTimer = setTimeout(disarm, CONFIRM_MS);
  });

  return disarm;
}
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
