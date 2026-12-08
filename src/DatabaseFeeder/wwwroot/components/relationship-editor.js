/** Edits the selected relationship: its kind, the children range of a quantity link, and removing it. */
import { RelationshipKind, RelationshipLabel } from '../core/constants.js';
import { isActive } from '../core/plan.js';
import { element, field, option, integerInput } from './controls.js';

const KindDescription = {
  [RelationshipKind.Ancestor]: 'Uses the same ancestor as the quantity parent. Preserves matching ownership.',
  [RelationshipKind.Random]: 'Chooses a row generated for this parent in this run. Does not change the child count.'
};

const RangeFields = [
  { key: 'minChildren', caption: 'Minimum', id: 'min-children' },
  { key: 'maxChildren', caption: 'Maximum', id: 'max-children' }
];

export function renderRelationshipEditor(container, plan, edge, callbacks) {
  const editor = element('div', undefined, 'relationship-editor');

  const kind = element('select');
  kind.id = 'relationship-kind';
  kind.append(...Object.values(RelationshipKind).map(value => option(RelationshipLabel[value], value)));
  kind.value = edge.kind;
  kind.addEventListener('change', () => callbacks.onKind(edge, kind.value));
  editor.append(field('Assignment', kind));

  if (edge.kind === RelationshipKind.Quantity) editor.append(renderRange(edge, callbacks.onChange));
  else editor.append(element('p', KindDescription[edge.kind], 'muted'));

  if (!isActive(plan, edge)) {
    editor.append(element('p', 'Inactive: both tables must be selected. This property is randomized otherwise.', 'muted'));
  }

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
