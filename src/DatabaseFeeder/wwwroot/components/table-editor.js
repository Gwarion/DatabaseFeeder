/**
 * The panel for the open table: root row count, its relationships (coloured like their GUIDs on the graph),
 * the selected relationship's editor, and a form to link a new foreign key.
 */
import { RelationshipLabel } from '../core/constants.js';
import { element, field, option, integerInput, formatBounds } from './controls.js';
import { guidProperties, quantityParent, rowBounds, findEntity, isActive, isWritableForeignKey, isGuid } from '../core/plan.js';
import { linkHues, paintLink } from './link-colors.js';
import { renderRelationshipEditor } from './relationship-editor.js';

export function renderTableEditor(container, plan, active, edge, callbacks) {
  container.replaceChildren();

  const entity = findEntity(plan, active);
  if (!entity) {
    container.append(element('p', 'Choose a table to configure rows and relationships.', 'empty'));
    return;
  }

  const title = element('div', undefined, 'editor-heading');
  title.append(element('h2', entity.table), element('span', entity.schema, 'muted'));
  container.append(title);

  renderRowCount(container, plan, active, callbacks.onChange);

  const edges = plan.relationships.filter(relationship => relationship.entity === active);
  container.append(element('h3', 'Relationships', 'section-heading'));
  container.append(renderRelationshipList(plan, edges, edge, callbacks.onEdge));

  if (edge && edges.includes(edge)) renderRelationshipEditor(container, plan, edge, callbacks);

  const writable = guidProperties(entity).filter(isWritableForeignKey);
  if (writable.length) renderNewRelationship(container, plan, entity, writable, callbacks.onConnect);
  else container.append(element('p', 'No writable GUID references.', 'muted'));

  updateTablePreview(plan, active);
}

function renderRowCount(container, plan, active, onChange) {
  const table = plan.tables.get(active);
  const parent = quantityParent(plan, active);

  const count = integerInput('row-count', table.rowCount, 1);
  count.disabled = !!parent;
  count.addEventListener('input', () => {
    table.rowCount = Number(count.value);
    onChange();
  });

  const preview = element('p', undefined, 'muted row-preview');
  preview.id = 'table-preview';

  container.append(field(parent ? 'Root rows (quantity controlled)' : 'Root rows', count), preview);
}

function renderRelationshipList(plan, edges, selected, onEdge) {
  const hues = linkHues(plan);
  const list = element('div', undefined, 'relationship-list');

  for (const relationship of edges) {
    const parentEntity = findEntity(plan, relationship.parentEntity);
    const state = isActive(plan, relationship) ? '' : ' · inactive';

    const button = element('button', undefined, `relationship-item secondary${selected === relationship ? ' active' : ''}`);
    button.type = 'button';
    paintLink(button, hues.get(relationship.parentEntity));

    button.append(
      element('span', `${relationship.foreignKey} → ${parentEntity.table}`),
      element('small', `${RelationshipLabel[relationship.kind]}${state}`));
    button.addEventListener('click', () => onEdge(relationship));

    list.append(button);
  }

  return list;
}

function renderNewRelationship(container, plan, entity, properties, onConnect) {
  const foreignKey = element('select');
  foreignKey.id = 'foreign-key';
  foreignKey.append(...properties.map(property => option(property.name, property.name)));

  const hasGuidKey = candidate => candidate.properties.some(property => property.primaryKey && isGuid(property));
  const candidates = plan.entities
    .filter(candidate => candidate.id !== entity.id && hasGuidKey(candidate))
    .sort((a, b) => a.table.localeCompare(b.table));

  const parent = element('select');
  parent.id = 'parent-entity';
  parent.replaceChildren(
    option('Choose parent', ''),
    ...candidates.map(candidate => option(`${candidate.schema}.${candidate.table}`, candidate.id)));

  const add = element('button', 'Connect', 'secondary');
  add.type = 'submit';

  const form = element('form', undefined, 'connection-form');
  form.append(field('GUID property', foreignKey), field('Parent table', parent), add);
  form.addEventListener('submit', event => {
    event.preventDefault();
    if (parent.value) onConnect(entity.id, foreignKey.value, parent.value);
  });

  container.append(form);
}

export function updateTablePreview(plan, active) {
  const node = document.getElementById('table-preview');
  if (!node || !active) return;

  node.textContent = plan.tables.get(active).selected
    ? `${formatBounds(rowBounds(plan, active))} rows`
    : 'Not selected for generation';
}
