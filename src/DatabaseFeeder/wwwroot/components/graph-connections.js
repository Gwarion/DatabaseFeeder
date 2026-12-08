import { RelationshipKind, RelationshipLabel, CardLayout } from '../constants.js';
import { findEntity, isActive, isGuid } from '../plan.js';

const svgNamespace = 'http://www.w3.org/2000/svg';
const activatesOnKey = event => event.key === 'Enter' || event.key === ' ';

export const svgElement = tag => document.createElementNS(svgNamespace, tag);

/**
 * Where a GUID row sits on the canvas, in unzoomed canvas units.
 * Offsets ignore the zoom transform, so lines stay correct at any zoom level.
 */
export function rowGeometry(canvas, entity, property) {
  const row = [...canvas.querySelectorAll('.guid-row')]
    .find(row => row.dataset.entity === entity && row.dataset.property === property);
  if (!row) return null;

  const card = row.closest('.entity-card');
  const left = card.offsetLeft;
  const right = left + card.offsetWidth;

  return { card, left, right, center: (left + right) / 2, y: card.offsetTop + row.offsetTop + row.offsetHeight / 2 };
}

/** A free point (the pointer while dragging) shaped like a row geometry. */
export const pointGeometry = ({ x, y }) => ({ card: null, left: x, right: x, center: x, y });

/**
 * Leaves each row from the side facing the other one.
 * Rows of the same table, or of tables stacked above each other, loop out on the right instead.
 */
export function linkPath(from, to) {
  if (overlapHorizontally(from, to)) {
    return curve({ x: from.right, y: from.y }, 1, { x: to.right, y: to.y }, 1);
  }

  const forward = to.center >= from.center;
  const start = { x: forward ? from.right : from.left, y: from.y };
  const end = { x: forward ? to.left : to.right, y: to.y };

  return curve(start, forward ? 1 : -1, end, forward ? -1 : 1);
}

const overlapHorizontally = (from, to) =>
  from.card !== null && to.card !== null && from.left < to.right && to.left < from.right;

function curve(start, startDirection, end, endDirection) {
  const bend = Math.max(CardLayout.MinimumCurveBend, Math.abs(end.x - start.x) / 2);

  const startControl = `${start.x + startDirection * bend} ${start.y}`;
  const endControl = `${end.x + endDirection * bend} ${end.y}`;

  return `M ${start.x} ${start.y} C ${startControl}, ${endControl}, ${end.x} ${end.y}`;
}

export function renderConnections(svg, canvas, plan, focused, onSelect) {
  svg.replaceChildren();

  for (const edge of plan.relationships) {
    const parent = findEntity(plan, edge.parentEntity);
    const key = parent.properties.find(property => property.primaryKey && isGuid(property));

    const from = rowGeometry(canvas, edge.entity, edge.foreignKey);
    const to = rowGeometry(canvas, edge.parentEntity, key.name);
    if (!from || !to) continue;

    svg.append(createConnection(edge, parent, linkPath(from, to), isActive(plan, edge), focused === edge, onSelect));
  }
}

function createConnection(edge, parent, d, active, focused, onSelect) {
  const quantity = edge.kind === RelationshipKind.Quantity;

  const path = svgElement('path');
  path.setAttribute('d', d);
  path.setAttribute('class', `connection${active ? ' enabled' : ''}${quantity ? '' : ' reference'}${focused ? ' focused' : ''}`);
  path.setAttribute('tabindex', '0');
  path.setAttribute('role', 'button');
  path.setAttribute('aria-label', `${edge.entity.split('.').at(-1)}.${edge.foreignKey} to ${parent.table}`);

  path.addEventListener('click', () => onSelect(edge));
  path.addEventListener('keydown', event => {
    if (!activatesOnKey(event)) return;
    event.preventDefault();
    onSelect(edge);
  });

  const detail = quantity ? `${edge.minChildren}–${edge.maxChildren} per parent` : RelationshipLabel[edge.kind];
  const title = svgElement('title');
  title.textContent = `${edge.foreignKey} → ${parent.table} · ${detail}${active ? '' : ' · inactive'}`;
  path.append(title);

  return path;
}
