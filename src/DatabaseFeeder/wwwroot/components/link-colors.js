/**
 * Colours linked GUIDs: each referenced parent key gets a pastel hue,
 * shared by every GUID mapped to it and by its relationships in the table editor.
 */
import { LinkHue } from '../core/constants.js';
import { relationshipOf } from '../core/plan.js';

export function linkHues(plan) {
  const parents = [...new Set(plan.relationships.map(edge => edge.parentEntity))];

  const hues = [];
  for (let step = 0; hues.length < parents.length; step++) {
    const hue = (LinkHue.Start + step * LinkHue.Step) % 360;
    if (!isReddish(hue)) hues.push(hue);
  }

  return new Map(parents.map((parent, index) => [parent, hues[index]]));
}

// red reads as an error : those hues are skipped
const isReddish = hue => hue >= LinkHue.RedFrom || hue < LinkHue.RedTo;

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
