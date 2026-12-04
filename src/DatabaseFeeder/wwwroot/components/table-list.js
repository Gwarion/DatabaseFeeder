import { element } from './controls.js';

export function renderTableList(container, plan, { active, query, selectedOnly, onSelect, onOpen }) {
  const search = query.trim().toLowerCase();
  const passesSelectionFilter = entity => !selectedOnly || plan.tables.get(entity.id).selected;
  const matchesSearch = entity => `${entity.schema}.${entity.table} ${entity.name}`.toLowerCase().includes(search);
  const entities = plan.entities.filter(entity => passesSelectionFilter(entity) && matchesSearch(entity));
  const rows = entities.map(entity => {
    const selected = plan.tables.get(entity.id).selected;
    const row = element('div', undefined, `table-item${active === entity.id ? ' active' : ''}${selected ? ' selected' : ''}`);
    row.dataset.entity = entity.id;
    const checkbox = element('input');
    Object.assign(checkbox, { type: 'checkbox', checked: selected });
    checkbox.setAttribute('aria-label', `Include ${entity.schema}.${entity.table}`);
    checkbox.addEventListener('change', () => onSelect(entity.id, checkbox.checked));
    const button = element('button', undefined, 'table-select');
    button.type = 'button';
    button.setAttribute('aria-pressed', String(active === entity.id));
    button.setAttribute('aria-label', `Configure ${entity.schema}.${entity.table}`);
    button.title = `${entity.schema}.${entity.table}`;
    button.append(element('span', entity.table, 'table-name'), element('span', entity.schema, 'table-schema'));
    button.addEventListener('click', () => onOpen(entity.id));
    row.append(checkbox, button);
    return row;
  });
  container.replaceChildren(...rows);
  if (!entities.length) container.append(element('p', 'No matching tables.', 'empty'));
}
