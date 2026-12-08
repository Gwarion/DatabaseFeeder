/** The searchable table list: a checkbox to select each table and a button to open it. */
import { element } from './controls.js';

export function renderTableList(container, plan, { active, query, selectedOnly, onSelect, onOpen }) {
  const search = query.trim().toLowerCase();

  const passesSelectionFilter = entity => !selectedOnly || plan.tables.get(entity.id).selected;
  const matchesSearch = entity => `${entity.schema}.${entity.table} ${entity.name}`.toLowerCase().includes(search);

  const entities = plan.entities.filter(entity => passesSelectionFilter(entity) && matchesSearch(entity));
  const rows = entities.map(entity => createTableRow(entity, plan.tables.get(entity.id).selected, active === entity.id, onSelect, onOpen));

  container.replaceChildren(...rows);
  if (!entities.length) container.append(element('p', 'No matching tables.', 'empty'));
}

function createTableRow(entity, selected, isActive, onSelect, onOpen) {
  const name = `${entity.schema}.${entity.table}`;

  const checkbox = element('input');
  Object.assign(checkbox, { type: 'checkbox', checked: selected });
  checkbox.setAttribute('aria-label', `Include ${name}`);
  checkbox.addEventListener('change', () => onSelect(entity.id, checkbox.checked));

  const button = element('button', undefined, 'table-select');
  button.type = 'button';
  button.title = name;
  button.setAttribute('aria-pressed', String(isActive));
  button.setAttribute('aria-label', `Configure ${name}`);
  button.append(element('span', entity.table, 'table-name'), element('span', entity.schema, 'table-schema'));
  button.addEventListener('click', () => onOpen(entity.id));

  const row = element('div', undefined, `table-item${isActive ? ' active' : ''}${selected ? ' selected' : ''}`);
  row.dataset.entity = entity.id;
  row.append(checkbox, button);

  return row;
}
