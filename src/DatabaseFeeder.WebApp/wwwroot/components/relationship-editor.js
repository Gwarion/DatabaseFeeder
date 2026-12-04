import { relationshipMode, referenceMode } from '../relationship-mode.js';
import { element, field, option, positiveInteger } from './controls.js';

export function renderRelationshipEditor(container, plan, edge, busy, callbacks) {
  const editor = element('div', undefined, 'relationship-editor');
  const mode = element('select');
  mode.id = 'relationship-mode'; mode.disabled = busy;
  mode.append(option('Children per parent', 'quantity'), option('Ancestor reference', 'ancestor'), option('Random generated parent', 'random'));
  mode.value = relationshipMode(edge);
  mode.addEventListener('change', () => callbacks.onMode(edge, mode.value));
  editor.append(field('Assignment', mode));
  if (edge.controlsQuantity) {
    const range = element('div', undefined, 'range-fields');
    for (const [key, caption, id] of [['minChildren', 'Minimum', 'min-children'], ['maxChildren', 'Maximum', 'max-children']]) {
      const input = positiveInteger(id, edge[key]);
      input.min = '0'; input.max = '2147483647'; input.disabled = busy;
      input.addEventListener('input', () => { edge[key] = Number(input.value); callbacks.onChange(); });
      range.append(field(caption, input));
    }
    editor.append(range);
  } else {
    editor.append(element('p', referenceMode(edge) === 'random'
      ? 'Chooses a row generated for this parent in this run. Does not change the child count.'
      : 'Uses the same ancestor as the quantity parent. Preserves matching ownership.', 'muted'));
  }
  if (!plan.tables.get(edge.entity).selected || !plan.tables.get(edge.parentEntity).selected) {
    editor.append(element('p', 'Inactive: both tables must be selected. This property is randomized otherwise.', 'muted'));
  }
  const remove = element('button', 'Remove relationship', 'secondary danger');
  remove.type = 'button'; remove.disabled = busy;
  remove.addEventListener('click', () => callbacks.onRemove(edge));
  editor.append(remove);
  container.append(editor);
}
