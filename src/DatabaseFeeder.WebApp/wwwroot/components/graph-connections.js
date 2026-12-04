import { relationshipLabel } from '../relationship-mode.js';
const svgNamespace = 'http://www.w3.org/2000/svg';
export const svgElement = tag => document.createElementNS(svgNamespace, tag);
export const curve = (start, end) => {
  const bend = Math.max(70, Math.abs(end.x - start.x) / 2);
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
    const parent = plan.entities.find(entity => entity.id === edge.parentEntity);
    const key = parent?.properties.find(property => property.primaryKey && property.type === 'Guid');
    const start = portPoint(canvas, edge.entity, edge.foreignKey);
    const end = key && portPoint(canvas, edge.parentEntity, key.name);
    if (!start || !end) continue;
    const active = plan.tables.get(edge.entity).selected && plan.tables.get(edge.parentEntity).selected;
    const path = svgElement('path');
    path.setAttribute('d', curve(start, end));
    path.setAttribute('class', `connection${active ? ' enabled' : ''}${edge.controlsQuantity ? ' quantity' : ' reference'}${focused === edge ? ' focused' : ''}`);
    path.setAttribute('tabindex', '0');
    path.setAttribute('role', 'button');
    path.setAttribute('aria-label', `${edge.entity.split('.').at(-1)}.${edge.foreignKey} to ${parent.table}`);
    path.addEventListener('click', () => onSelect(edge));
    path.addEventListener('keydown', event => { if (event.key === 'Enter' || event.key === ' ') { event.preventDefault(); onSelect(edge); } });
    const title = svgElement('title');
    title.textContent = `${edge.foreignKey} → ${parent.table} · ${edge.controlsQuantity ? `${edge.minChildren}–${edge.maxChildren} per parent` : relationshipLabel(edge)}${active ? '' : ' · inactive'}`;
    path.append(title);
    svg.append(path);
  }
}
