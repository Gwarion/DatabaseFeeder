/** Edits the selected relationship: its kind, the children range of a quantity link, and removing it. */
import { RelationshipKind, RelationshipLabel } from '../core/constants.js';
import { inactiveReason } from '../core/plan.js';
import { element, field, option, integerInput } from './controls.js';

const KindDescription = {
  [RelationshipKind.Quantity]: 'Each generated parent row gets between Minimum and Maximum rows of this table. This sets the table\'s row count.',
  [RelationshipKind.Ancestor]: 'Points to the row its quantity chain comes from, so ownership stays consistent (Computer.UserId follows Account.UserId).',
  [RelationshipKind.Random]: 'Points to a random row generated for the parent in this run. This table keeps its own row count.',
  [RelationshipKind.Existing]: 'Points to a random row already in the parent table. The parent is read from the database, not generated.'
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
  editor.append(field('Link type', kind));

  editor.append(element('p', KindDescription[edge.kind], 'muted'));
  if (edge.kind === RelationshipKind.Quantity) editor.append(renderRange(edge, callbacks.onChange));

  const reason = inactiveReason(plan, edge);
  if (reason) editor.append(element('p', reason, 'muted'));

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
