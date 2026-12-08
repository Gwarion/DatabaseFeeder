import { LinkHue } from './constants.js';
import { relationshipOf } from './plan.js';

/** One hue per referenced parent key, shared by that key and every GUID mapped to it. */
export function linkHues(plan) {
  const parents = [...new Set(plan.relationships.map(edge => edge.parentEntity))];

  return new Map(parents.map((parent, index) => [parent, (LinkHue.Start + index * LinkHue.Step) % 360]));
}

export function propertyHue(plan, hues, entityId, property) {
  if (property.primaryKey) return hues.get(entityId);

  const edge = relationshipOf(plan, entityId, property.name);
  return edge ? hues.get(edge.parentEntity) : undefined;
}

export function paintLink(node, hue) {
  if (hue === undefined) return;

  node.classList.add('linked');
  node.style.setProperty('--link-hue', hue);
}
