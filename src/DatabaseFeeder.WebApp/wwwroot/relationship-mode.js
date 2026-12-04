export const referenceMode = edge => edge.referenceMode ?? 'ancestor';
export const relationshipMode = edge => edge.controlsQuantity ? 'quantity' : referenceMode(edge);
export const relationshipLabel = edge => edge.controlsQuantity ? 'Quantity' : referenceMode(edge) === 'random' ? 'Random parent' : 'Ancestor';

export function isQuantityAncestor(plan, entity, target) {
  const visited = new Set([entity]);
  let current = entity;
  while (true) {
    const parent = plan.relationships.find(edge => edge.entity === current && edge.controlsQuantity)?.parentEntity;
    if (!parent || visited.has(parent)) return false;
    if (parent === target) return true;
    visited.add(parent);
    current = parent;
  }
}
