import { RelationshipLabel } from '../constants.js';
import { element, field, option, integerInput, formatBounds } from './controls.js';
import { guidProperties, quantityParent, rowBounds, findEntity, isActive, isWritableForeignKey, isGuid } from '../plan.js';
import { renderRelationshipEditor } from './relationship-editor.js';

export function renderTableEditor(container, plan, active, edge, callbacks) {
  container.replaceChildren();
  const entity = findEntity(plan, active);
  if (!entity) { container.append(element('p', 'Choose a table to configure rows and relationships.', 'empty')); return; }
  const table = plan.tables.get(active);
  const title = element('div', undefined, 'editor-heading');
  title.append(element('h2', entity.table), element('span', entity.schema, 'muted'));
  container.append(title);
  const parent = quantityParent(plan, active);
  const count = integerInput('row-count', table.rowCount, 1);
  count.disabled = !!parent;
  count.addEventListener('input', () => { table.rowCount = Number(count.value); callbacks.onChange(); });
  container.append(field(parent ? 'Root rows (quantity controlled)' : 'Root rows', count));
  const bounds = element('p', undefined, 'muted row-preview');
  bounds.id = 'table-preview';
  container.append(bounds);
  const heading = element('h3', 'Relationships', 'section-heading');
  container.append(heading);
  const edges = plan.relationships.filter(relationship => relationship.entity === active);
  const list = element('div', undefined, 'relationship-list');
  for (const relationship of edges) {
    const parentEntity = findEntity(plan, relationship.parentEntity);
    const button = element('button', undefined, `relationship-item secondary${edge === relationship ? ' active' : ''}`);
    button.type = 'button';
    button.append(element('span', `${relationship.foreignKey} → ${parentEntity.table}`),
      element('small', `${RelationshipLabel[relationship.kind]}${isActive(plan, relationship) ? '' : ' · inactive'}`));
    button.addEventListener('click', () => callbacks.onEdge(relationship));
    list.append(button);
  }
  container.append(list);
  if (edge && edges.includes(edge)) renderRelationshipEditor(container, plan, edge, callbacks);
  const writable = guidProperties(entity).filter(isWritableForeignKey);
  if (writable.length) renderNewRelationship(container, plan, entity, writable, callbacks.onConnect);
  else container.append(element('p', 'No writable GUID references.', 'muted'));
  updateTablePreview(plan, active);
}

function renderNewRelationship(container, plan, entity, properties, onConnect) {
  const form = element('form', undefined, 'connection-form');
  const foreignKey = element('select');
  foreignKey.id = 'foreign-key';
  foreignKey.append(...properties.map(property => option(property.name, property.name)));
  const parent = element('select');
  parent.id = 'parent-entity';
  const hasGuidKey = candidate => candidate.properties.some(property => property.primaryKey && isGuid(property));
  const candidates = plan.entities.filter(candidate => candidate.id !== entity.id && hasGuidKey(candidate))
    .sort((a, b) => a.table.localeCompare(b.table));
  parent.replaceChildren(option('Choose parent', ''), ...candidates.map(candidate => option(`${candidate.schema}.${candidate.table}`, candidate.id)));
  const add = element('button', 'Connect', 'secondary');
  add.type = 'submit';
  form.append(field('GUID property', foreignKey), field('Parent table', parent), add);
  form.addEventListener('submit', event => { event.preventDefault(); if (parent.value) onConnect(entity.id, foreignKey.value, parent.value); });
  container.append(form);
}

export function updateTablePreview(plan, active) {
  const node = document.getElementById('table-preview');
  if (!node || !active) return;
  node.textContent = plan.tables.get(active).selected ? `${formatBounds(rowBounds(plan, active))} rows` : 'Not selected for generation';
}
