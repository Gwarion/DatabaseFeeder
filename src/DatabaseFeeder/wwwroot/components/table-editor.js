import { element, field, option, positiveInteger } from './controls.js';
import { rowCount } from '../plan.js';

export function renderTableEditor(container, plan, active, busy, onChange) {
  const entity = plan.entities.find(item => item.id === active);
  container.replaceChildren();
  if (!entity) {
    container.append(element('p', 'Select a table to configure its rows and relationships.', 'empty'));
    return;
  }
  const table = plan.tables.get(active);
  const header = element('div', undefined, 'editor-heading');
  header.append(element('h2', entity.table), element('span', entity.schema, 'muted'));
  const fields = element('div', undefined, 'fields');
  const count = positiveInteger('row-count', table.rowCount);
  count.disabled = busy || !!table.parent.entity;
  if (table.parent.entity) count.value = rowCount(plan, active) ?? '';
  count.addEventListener('input', () => { table.rowCount = count.value; onChange(false); });
  const parent = element('select');
  parent.id = 'parent-entity';
  parent.disabled = busy;
  parent.append(option('None', ''));
  const suggestedParents = new Set(plan.relationships.filter(relation => relation.entity === active).map(relation => relation.parentEntity));
  const rank = item => suggestedParents.has(item.id) ? 0 : plan.tables.get(item.id).selected ? 1 : 2;
  const parents = plan.entities.filter(item => item.id !== active).sort((left, right) =>
    rank(left) - rank(right) || `${left.schema}.${left.table}`.localeCompare(`${right.schema}.${right.table}`));
  for (const other of parents) {
    const suggested = suggestedParents.has(other.id);
    parent.append(option(`${other.schema}.${other.table}${suggested ? ' · suggested' : ''}`, other.id));
  }
  parent.value = table.parent.entity;
  parent.addEventListener('change', () => {
    table.parent.entity = parent.value;
    table.parent.foreignKey = plan.relationships.find(relation => relation.entity === active && relation.parentEntity === parent.value)?.foreignKey || '';
    onChange(true);
  });
  fields.append(field(table.parent.entity ? 'Rows (calculated)' : 'Rows', count), field('Parent table', parent));
  container.append(header, fields);
  if (table.parent.entity) {
    const foreignKey = element('select');
    foreignKey.id = 'foreign-key';
    foreignKey.disabled = busy;
    foreignKey.append(option('Select property', ''));
    for (const property of entity.properties.filter(item => !item.generated && !item.primaryKey && /^Guid$/i.test(item.type))) {
      foreignKey.append(option(property.name, property.name));
    }
    foreignKey.value = table.parent.foreignKey;
    foreignKey.addEventListener('change', () => { table.parent.foreignKey = foreignKey.value; onChange(false); });
    const children = positiveInteger('children-count', table.parent.childrenPerParent);
    children.disabled = busy;
    children.addEventListener('input', () => {
      table.parent.childrenPerParent = children.value;
      count.value = rowCount(plan, active) ?? '';
      onChange(false);
    });
    fields.append(field('Foreign-key property', foreignKey), field('Children per parent', children));
    if (!plan.tables.get(table.parent.entity)?.selected) {
      container.append(element('p', 'Include the parent table in this run.', 'error-text'));
    }
  }
}
