import { RelationshipKind, RelationshipLabel, CardLayout } from '../constants.js';
import { findEntity, isActive, isGuid } from '../plan.js';

const svgNamespace = 'http://www.w3.org/2000/svg';
const activatesOnKey = event => event.key === 'Enter' || event.key === ' ';
export const svgElement = tag => document.createElementNS(svgNamespace, tag);
export const curve = (start, end) => {
  const bend = Math.max(CardLayout.MinimumCurveBend, Math.abs(end.x - start.x) / 2);
  return `M ${start.x} ${start.y} C ${start.x - bend} ${start.y}, ${end.x + bend} ${end.y}, ${end.x} ${end.y}`;
};

export function portPoint(canvas, entity, property) {
  const port = [...canvas.querySelectorAll('.port')].find(port => port.dataset.entity === entity && port.dataset.property === property);
  if (!port) return null;
  const bounds = port.getBoundingClientRect();
  const origin = canvas.getBoundingClientRect();
  return { x: bounds.left - origin.left + bounds.width / 2, y: bounds.top - origin.top + bounds.height / 2 };
}

export function renderConnections(svg, canvas, plan, focused, onSelect) {
  svg.replaceChildren();
  for (const edge of plan.relationships) {
    const parent = findEntity(plan, edge.parentEntity);
    const key = parent.properties.find(property => property.primaryKey && isGuid(property));
    const start = portPoint(canvas, edge.entity, edge.foreignKey);
    const end = portPoint(canvas, edge.parentEntity, key.name);
    if (!start || !end) continue;
    const active = isActive(plan, edge);
    const quantity = edge.kind === RelationshipKind.Quantity;
    const path = svgElement('path');
    path.setAttribute('d', curve(start, end));
    path.setAttribute('class', `connection${active ? ' enabled' : ''}${quantity ? ' quantity' : ' reference'}${focused === edge ? ' focused' : ''}`);
    path.setAttribute('tabindex', '0');
    path.setAttribute('role', 'button');
    path.setAttribute('aria-label', `${edge.entity.split('.').at(-1)}.${edge.foreignKey} to ${parent.table}`);
    path.addEventListener('click', () => onSelect(edge));
    path.addEventListener('keydown', event => { if (activatesOnKey(event)) { event.preventDefault(); onSelect(edge); } });
    const title = svgElement('title');
    title.textContent = `${edge.foreignKey} → ${parent.table} · ${quantity ? `${edge.minChildren}–${edge.maxChildren} per parent` : RelationshipLabel[edge.kind]}${active ? '' : ' · inactive'}`;
    path.append(title);
    svg.append(path);
  }
}
