import { element, formatNumber } from './controls.js';
import { guidProperties, rowBounds } from '../plan.js';

export function createEntityCard(entity, table, active, busy, onSelect, onOpen, plan) {
  const card = element('article', undefined, `entity-card${table.selected ? ' selected' : ''}${active ? ' active' : ''}`);
  card.dataset.entity = entity.id;
  card.style.left = `${table.position.x}px`;
  card.style.top = `${table.position.y}px`;
  const heading = element('div', undefined, 'card-heading');
  heading.dataset.dragHandle = '';
  const check = element('input');
  Object.assign(check, { type: 'checkbox', checked: table.selected, disabled: busy });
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
    Object.assign(port, { type: 'button', disabled: busy || (!property.primaryKey && property.generated) });
    port.dataset.entity = entity.id;
    port.dataset.property = property.name;
    port.dataset.primary = String(property.primaryKey);
    port.setAttribute('aria-label', `${entity.table}.${property.name} ${property.primaryKey ? 'primary key' : 'relationship'}`);
    port.title = property.primaryKey ? 'GUID primary key' : 'Drag to a parent GUID primary key, or configure in the inspector';
    const name = element('span', property.column, 'property-name');
    name.title = property.name;
    row.append(property.primaryKey ? name : port, property.primaryKey ? port : name);
    if (!property.primaryKey && !property.generated) {
      const edge = plan.relationships.find(edge => edge.entity === entity.id && edge.foreignKey === property.name);
      if (!edge || !plan.tables.get(edge.parentEntity)?.selected) row.append(element('small', 'Random GUID', 'guid-state'));
    }
    card.append(row);
  }
  const count = element('div', undefined, 'card-count');
  count.dataset.count = entity.id;
  card.append(count);
  return card;
}

export function updateCardCounts(canvas, plan) {
  for (const node of canvas.querySelectorAll('[data-count]')) {
    const id = node.dataset.count;
    if (!plan.tables.get(id).selected) { node.textContent = 'Not selected'; continue; }
    try {
      const bounds = rowBounds(plan, id);
      node.textContent = `${formatNumber(bounds.min)}${bounds.min === bounds.max ? '' : `–${formatNumber(bounds.max)}`} rows`;
    } catch { node.textContent = 'Check relationship'; }
  }
}
