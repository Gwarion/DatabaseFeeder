/**
 * Edits the selected relationship: how each row picks its parent row, the children range of a quantity link, and removing it.
 * Every option is a card with a sentence with the real table names, and an option that can't apply says why instead of being pickable.
 */
import { RelationshipKind } from '../core/constants.js';
import { findEntity, inactiveReason, isSelfLink, otherQuantityLink, ancestorPath } from '../core/plan.js';
import { element, integerInput } from './controls.js';

const RangeFields = [
  { key: 'minChildren', placeholder: 'Min', label: 'Minimum', id: 'min-children' },
  { key: 'maxChildren', placeholder: 'Max', label: 'Maximum', id: 'max-children' }
];

export function renderRelationshipEditor(container, plan, edge, callbacks) {
  const reason = inactiveReason(plan, edge);
  const editor = element('div', undefined, `relationship-editor${reason ? ' inactive' : ''}`);

  const picker = element('fieldset', undefined, 'kind-picker');
  // worded from the child side : the editor can be opened from either table
  picker.append(element('legend', `How each ${findEntity(plan, edge.entity).table} row picks its ${findEntity(plan, edge.parentEntity).table}`));

  // a table linked to itself can only pick one of its own rows at random
  const choices = kindChoices(plan, edge).filter(choice => !isSelfLink(edge) || choice.kind === RelationshipKind.Random);

  for (const choice of choices) picker.append(renderChoice(edge, choice, callbacks));

  if (reason) editor.append(element('p', reason, 'inactive-reason'));

  editor.append(picker);

  const remove = element('button', 'Remove relationship', 'secondary danger');
  remove.type = 'button';
  remove.addEventListener('click', () => callbacks.onRemove(edge));
  editor.append(remove);

  container.append(editor);
}

/** The four kinds, worded with this link's tables. */
function kindChoices(plan, edge) {
  const table = id => findEntity(plan, id).table;
  const child = table(edge.entity);
  const parent = table(edge.parentEntity);

  const otherQuantity = otherQuantityLink(plan, edge);
  const path = ancestorPath(plan, edge);
  const via = path && table(path.parentEntity);

  return [
    {
      kind: RelationshipKind.Quantity,
      title: 'A set number per row',
      text: () => edge.kind === RelationshipKind.Quantity
        ? `Each ${parent} gets ${edge.minChildren}–${edge.maxChildren} ${child}`
        : `Each ${parent} gets min–max ${child}`,
      hint: otherQuantity && edge.kind !== RelationshipKind.Quantity && `Replaces ${table(otherQuantity.parentEntity)} as the row count.`
    },
    {
      kind: RelationshipKind.Ancestor,
      title: 'Logical relation',
      text: `Each ${child} gets the same ${parent} as its ${via ?? 'parent'}`,
      hint: path && path.kind !== RelationshipKind.Quantity && `Also generates ${child} per ${via} row.`,
      blocked: !path && `${child} has no other link to a table generated per ${parent} row.`
    },
    {
      kind: RelationshipKind.Random,
      title: 'A random one',
      text: `Each ${child} gets a ${parent} generated this run`
    },
    {
      kind: RelationshipKind.Existing,
      title: 'A random existing one',
      text: `Each ${child} gets an existing random ${parent}`,
      warning: `${parent} rows must exist before the run.`
    }
  ];
}

function renderChoice(edge, { kind, title, text, blocked, hint, warning }, callbacks) {
  const checked = edge.kind === kind;
  // a saved link can already use a kind that no longer applies : keep it checked and show why
  const disabled = !!blocked && !checked;

  const choice = element('label', undefined, `kind-choice${checked ? ' checked' : ''}${disabled ? ' disabled' : ''}`);

  const input = element('input');
  Object.assign(input, { type: 'radio', name: 'relationship-kind', value: kind, checked, disabled });
  input.addEventListener('change', () => callbacks.onKind(edge, kind));

  const body = element('span', undefined, 'kind-body');
  const sentence = element('small', typeof text === 'function' ? text() : text, 'kind-text');
  body.append(element('span', title, 'kind-title'), sentence);

  // the Min / Max range lives in its card : the sentence follows what is typed
  if (checked && kind === RelationshipKind.Quantity) body.append(renderRange(edge, () => {
    sentence.textContent = text();
    callbacks.onChange();
  }));
  if (hint) body.append(element('small', hint, 'kind-hint'));
  if (blocked) body.append(element('small', blocked, 'kind-blocked'));
  if (warning) body.append(element('small', warning, 'kind-warning'));

  choice.append(input, body);
  return choice;
}

function renderRange(edge, onChange) {
  const range = element('div', undefined, 'range-fields');

  for (const { key, placeholder, label, id } of RangeFields) {
    const input = integerInput(id, edge[key], 0);
    input.placeholder = placeholder;
    input.setAttribute('aria-label', label);
    input.addEventListener('input', () => {
      edge[key] = Number(input.value);
      onChange();
    });

    range.append(input);
  }

  return range;
}
