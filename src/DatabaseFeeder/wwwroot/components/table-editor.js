/**
 * The panel for the open table: root row count, its relationships (coloured like their GUIDs on the graph)
 * and the selected relationship's editor. Relationships are created by dragging GUIDs on the graph.
 */
import { element, field, integerInput, formatBounds } from './controls.js';
import { guidProperties, isGuid, quantityParent, rowBounds, findEntity, isActive, isWritableForeignKey } from '../core/plan.js';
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

  // every link of the table, as child or as parent
  const edges = plan.relationships.filter(relationship => relationship.entity === active || relationship.parentEntity === active);
  container.append(element('h3', 'Relationships', 'section-heading'));
  container.append(renderRelationshipList(plan, active, edges, edge, callbacks.onEdge));

  if (edge && edges.includes(edge)) renderRelationshipEditor(container, plan, edge, callbacks);

  if (!edges.length) {
    const hint = guidProperties(entity).some(isWritableForeignKey)
      ? 'Drag a GUID column onto another table\'s GUID in the graph to link them.'
      : 'This table has no GUID column to link.';
    container.append(element('p', hint, 'muted'));
  }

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

function renderRelationshipList(plan, active, edges, selected, onEdge) {
  const hues = linkHues(plan);
  const list = element('div', undefined, 'relationship-list');

  for (const relationship of edges) {
    const parent = findEntity(plan, relationship.parentEntity);
    const parentKey = parent.properties.find(property => property.primaryKey && isGuid(property))?.name;
    const childTable = findEntity(plan, relationship.entity).table;
    const enabled = isActive(plan, relationship);

    // the open table always comes first : its column, then the linked table's
    const isChildSide = relationship.entity === active;
    const [openTable, linkedTable] = isChildSide ? [childTable, parent.table] : [parent.table, childTable];
    const [openKey, linkedKey] = isChildSide ? [relationship.foreignKey, parentKey] : [parentKey, relationship.foreignKey];

    const button = element('button', undefined, `relationship-item secondary${selected === relationship ? ' active' : ''}${enabled ? '' : ' inactive'}`);
    button.type = 'button';
    paintLink(button, hues.get(relationship.parentEntity));

    button.append(
      element('span', `${openTable} ↔ ${linkedTable}`),
      element('small', `via ${openKey} ↔ ${linkedKey}`));
    button.addEventListener('click', () => onEdge(relationship));

    list.append(button);
  }

  return list;
}

export function updateTablePreview(plan, active) {
  const node = document.getElementById('table-preview');
  if (!node || !active) return;

  node.textContent = plan.tables.get(active).selected
    ? `${formatBounds(rowBounds(plan, active))} rows`
    : 'Not selected for generation';
}
