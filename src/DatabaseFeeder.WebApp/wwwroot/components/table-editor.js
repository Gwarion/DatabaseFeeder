import { relationshipLabel } from '../relationship-mode.js';
import { element, field, option, positiveInteger, formatNumber } from './controls.js';
import { guidProperties, quantityParent, rowBounds } from '../plan.js';
import { renderRelationshipEditor } from './relationship-editor.js';

export function renderTableEditor(container, plan, active, edge, busy, callbacks) {
  container.replaceChildren();
  const entity = plan.entities.find(entity => entity.id === active);
  if (!entity) { container.append(element('p', 'Choose a table to configure rows and relationships.', 'empty')); return; }
  const table = plan.tables.get(active);
  const title = element('div', undefined, 'editor-heading');
  title.append(element('h2', entity.table), element('span', entity.schema, 'muted'));
  container.append(title);
  const parent = quantityParent(plan, active);
  const count = positiveInteger('row-count', table.rowCount);
  count.disabled = busy || !!parent;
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
    const parentEntity = plan.entities.find(candidate => candidate.id === relationship.parentEntity);
    const button = element('button', undefined, `relationship-item secondary${edge === relationship ? ' active' : ''}`);
    button.type = 'button';
    const enabled = table.selected && plan.tables.get(relationship.parentEntity).selected;
    button.append(element('span', `${relationship.foreignKey} → ${parentEntity.table}`),
      element('small', `${relationshipLabel(relationship)}${enabled ? '' : ' · inactive'}`));
    button.addEventListener('click', () => callbacks.onEdge(relationship));
    list.append(button);
  }
  container.append(list);
  if (edge && edges.includes(edge)) renderRelationshipEditor(container, plan, edge, busy, callbacks);
  const writable = guidProperties(entity).filter(property => !property.primaryKey && !property.generated);
  if (writable.length) renderNewRelationship(container, plan, entity, writable, busy, callbacks.onConnect);
  else container.append(element('p', 'No writable GUID references.', 'muted'));
  updateTablePreview(plan, active);
}

function renderNewRelationship(container, plan, entity, properties, busy, onConnect) {
  const form = element('form', undefined, 'connection-form');
  const foreignKey = element('select');
  foreignKey.id = 'foreign-key';
  foreignKey.disabled = busy;
  foreignKey.append(...properties.map(property => option(property.name, property.name)));
  const parent = element('select');
  parent.id = 'parent-entity';
  parent.disabled = busy;
  const refreshParents = () => {
    const suggested = new Set(plan.suggestions.filter(edge => edge.entity === entity.id && edge.foreignKey === foreignKey.value).map(edge => edge.parentEntity));
    const candidates = plan.entities.filter(candidate => candidate.id !== entity.id && candidate.properties.some(property => property.primaryKey && property.type === 'Guid'))
      .sort((a, b) => Number(suggested.has(b.id)) - Number(suggested.has(a.id)) || a.table.localeCompare(b.table));
    parent.replaceChildren(option('Choose parent', ''), ...candidates.map(candidate => option(`${candidate.schema}.${candidate.table}${suggested.has(candidate.id) ? ' · suggested' : ''}`, candidate.id)));
  };
  foreignKey.addEventListener('change', refreshParents);
  refreshParents();
  const add = element('button', 'Connect', 'secondary');
  add.type = 'submit'; add.disabled = busy;
  form.append(field('GUID property', foreignKey), field('Parent table', parent), add);
  form.addEventListener('submit', event => { event.preventDefault(); if (parent.value) onConnect(entity.id, foreignKey.value, parent.value); });
  container.append(form);
}

export function updateTablePreview(plan, active) {
  const node = document.getElementById('table-preview');
  if (!node || !active) return;
  if (!plan.tables.get(active).selected) { node.textContent = 'Not selected for generation'; return; }
  try {
    const bounds = rowBounds(plan, active);
    node.textContent = `${formatNumber(bounds.min)}${bounds.min === bounds.max ? '' : `–${formatNumber(bounds.max)}`} rows`;
  } catch (error) { node.textContent = error.message; }
}
