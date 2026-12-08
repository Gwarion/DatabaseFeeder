/**
 * Converts a plan to and from its saved form, used by Save graph and by graph files.
 * Restoring ignores tables and links whose entities no longer exist in the model.
 */
import { createPlan } from './plan.js';

export function toGraphFile(plan) {
  return {
    tables: [...plan.tables].map(([entity, table]) => ({ entity, ...table })),
    relationships: plan.relationships
  };
}

export function fromGraphFile(data, model) {
  const plan = createPlan(model);
  const exists = entity => plan.tables.has(entity);

  for (const { entity, selected, rowCount, position } of data.tables.filter(table => exists(table.entity))) {
    plan.tables.set(entity, { selected, rowCount, position });
  }

  plan.relationships = data.relationships.filter(edge => exists(edge.entity) && exists(edge.parentEntity));
  return plan;
}
