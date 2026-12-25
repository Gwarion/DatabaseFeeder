/**
 * Draws the relationship lines between GUID rows, in unzoomed canvas units so they stay right at any zoom.
 * A line leaves each row from the side facing the other; rows above each other loop out on the right.
 */
import { RelationshipKind, CardLayout } from '../core/constants.js';
import { findEntity, isActive, isGuid, relationshipDetail } from '../core/plan.js';
import { linkHues } from './link-colors.js';

const svgNamespace = 'http://www.w3.org/2000/svg';
const activatesOnKey = event => event.key === 'Enter' || event.key === ' ';

export const svgElement = tag => document.createElementNS(svgNamespace, tag);

export function rowGeometry(canvas, entity, property) {
  const row = [...canvas.querySelectorAll('.guid-row')]
    .find(row => row.dataset.entity === entity && row.dataset.property === property);
  if (!row) return null;

  const card = row.closest('.entity-card');
  const left = card.offsetLeft;
  const right = left + card.offsetWidth;

  return { card, left, right, center: (left + right) / 2, y: card.offsetTop + row.offsetTop + row.offsetHeight / 2 };
}

export const pointGeometry = ({ x, y }) => ({ card: null, left: x, right: x, center: x, y });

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
  const hues = linkHues(plan);

  for (const edge of plan.relationships) {
    const parent = findEntity(plan, edge.parentEntity);
    const child = findEntity(plan, edge.entity);
    const key = parent.properties.find(property => property.primaryKey && isGuid(property));

    const from = rowGeometry(canvas, edge.entity, edge.foreignKey);
    const to = key && rowGeometry(canvas, edge.parentEntity, key.name);
    if (!from || !to) continue;

    const path = createConnection(edge, child, parent, linkPath(from, to), isActive(plan, edge), focused === edge, onSelect);
    // same hue as the relationship button and the linked GUID rows
    path.style.setProperty('--link-hue', hues.get(edge.parentEntity));
    svg.append(path);
  }
}

function createConnection(edge, child, parent, d, active, focused, onSelect) {
  const quantity = edge.kind === RelationshipKind.Quantity;

  const path = svgElement('path');
  path.setAttribute('d', d);
  path.setAttribute('class', `connection${active ? ' enabled' : ''}${quantity ? '' : ' reference'}${focused ? ' focused' : ''}`);
  path.setAttribute('tabindex', '0');
  path.setAttribute('role', 'button');
  path.setAttribute('aria-label', `${child.table}.${edge.foreignKey} to ${parent.table}`);

  path.addEventListener('click', () => onSelect(edge));
  path.addEventListener('keydown', event => {
    if (!activatesOnKey(event)) return;
    event.preventDefault();
    onSelect(edge);
  });

  const title = svgElement('title');
  title.textContent = `${edge.foreignKey} → ${parent.table} · ${relationshipDetail(edge)}${active ? '' : ' · inactive'}`;
  path.append(title);

  return path;
}
