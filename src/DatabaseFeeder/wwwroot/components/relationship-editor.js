/** Edits the selected relationship: its kind, the children range of a quantity link, and removing it. */
import { RelationshipKind, RelationshipText } from '../core/constants.js';
import { inactiveReason } from '../core/plan.js';
import { element, field, option, integerInput } from './controls.js';

const RangeFields = [
  { key: 'minChildren', caption: 'Minimum', id: 'min-children' },
  { key: 'maxChildren', caption: 'Maximum', id: 'max-children' }
];

export function renderRelationshipEditor(container, plan, edge, callbacks) {
  const reason = inactiveReason(plan, edge);
  const editor = element('div', undefined, `relationship-editor${reason ? ' inactive' : ''}`);

  const kind = element('select');
  kind.id = 'relationship-kind';
  kind.append(...Object.values(RelationshipKind).map(value => option(RelationshipText[value].label, value)));
  kind.value = edge.kind;
  kind.addEventListener('change', () => callbacks.onKind(edge, kind.value));
  editor.append(field('Link type', kind));

  editor.append(element('p', RelationshipText[edge.kind].description, 'muted'));
  if (edge.kind === RelationshipKind.Quantity) editor.append(renderRange(edge, callbacks.onChange));

  if (reason) editor.append(element('p', reason, 'inactive-reason'));

  const remove = element('button', 'Remove relationship', 'secondary danger');
  remove.type = 'button';
  remove.addEventListener('click', () => callbacks.onRemove(edge));
  editor.append(remove);

  container.append(editor);
}

function renderRange(edge, onChange) {
  const range = element('div', undefined, 'range-fields');

  for (const { key, caption, id } of RangeFields) {
    const input = integerInput(id, edge[key], 0);
    input.addEventListener('input', () => {
      edge[key] = Number(input.value);
      onChange();
    });

    range.append(field(caption, input));
  }

  return range;
}
