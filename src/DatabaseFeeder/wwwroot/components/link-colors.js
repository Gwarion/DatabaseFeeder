/**
 * Colours linked GUIDs: each referenced parent key gets a pastel hue,
 * shared by every GUID mapped to it and by its relationships in the table editor.
 */
import { LinkHue } from '../core/constants.js';
import { relationshipOf } from '../core/plan.js';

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
