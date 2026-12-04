import { element } from './controls.js';
import { guidProperties, rowBounds, isWritableForeignKey } from '../plan.js';
import { formatBounds } from './controls.js';

export function createEntityCard({ plan, entity, active, onSelect, onOpen }) {
  const table = plan.tables.get(entity.id);
  const card = element('article', undefined, `entity-card${table.selected ? ' selected' : ''}${active ? ' active' : ''}`);
  card.dataset.entity = entity.id;
  card.style.left = `${table.position.x}px`;
  card.style.top = `${table.position.y}px`;
  const heading = element('div', undefined, 'card-heading');
  heading.dataset.dragHandle = '';
  const check = element('input');
  Object.assign(check, { type: 'checkbox', checked: table.selected });
  check.setAttribute('aria-label', `Generate ${entity.schema}.${entity.table}`);
  check.addEventListener('change', () => onSelect(entity.id, check.checked));
  const title = element('button', entity.table, 'card-title');
  title.type = 'button';
  title.title = `${entity.schema}.${entity.table}`;
  title.setAttribute('aria-label', `Configure graph table ${entity.schema}.${entity.table}`);
  title.addEventListener('click', () => onOpen(entity.id));
  heading.append(check, title, element('span', entity.schema, 'card-schema'));
  card.append(heading);
  for (const property of guidProperties(entity)) {
    const row = element('div', undefined, 'guid-row');
    const port = element('button', property.primaryKey ? '◆' : '○', `port ${property.primaryKey ? 'primary' : 'foreign'}`);
    Object.assign(port, { type: 'button', disabled: isReadOnlyForeignKey(property) });
    port.dataset.entity = entity.id;
    port.dataset.property = property.name;
    port.dataset.primary = String(property.primaryKey);
    port.setAttribute('aria-label', `${entity.table}.${property.name} ${property.primaryKey ? 'primary key' : 'relationship'}`);
    port.title = property.primaryKey ? 'GUID primary key' : 'Drag to a parent GUID primary key, or configure in the inspector';
    const name = element('span', property.column, 'property-name');
    name.title = property.name;
    row.append(property.primaryKey ? name : port, property.primaryKey ? port : name);
    if (isWritableForeignKey(property) && !isMappedToSelectedParent(plan, entity, property)) {
      row.append(element('small', 'Random GUID', 'guid-state'));
    }
    card.append(row);
  }
  const count = element('div', undefined, 'card-count');
  count.dataset.count = entity.id;
  card.append(count);
  return card;
}

function isMappedToSelectedParent(plan, entity, property) {
  const edge = plan.relationships.find(edge => edge.entity === entity.id && edge.foreignKey === property.name);
  return edge && plan.tables.get(edge.parentEntity).selected;
}

export function updateCardCounts(canvas, plan) {
  for (const node of canvas.querySelectorAll('[data-count]')) {
    const id = node.dataset.count;
    node.textContent = plan.tables.get(id).selected ? `${formatBounds(rowBounds(plan, id))} rows` : 'Not selected';
  }
}

const isReadOnlyForeignKey = property => !property.primaryKey && property.generated;
