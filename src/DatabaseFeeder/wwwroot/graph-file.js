import { createPlan } from './plan.js';
import { GRAPH_DOWNLOAD_NAME } from './constants.js';

/** The saved form of a plan: what Save graph sends to the server and Export graph downloads. */
export function toGraphFile(plan) {
  return {
    tables: [...plan.tables].map(([entity, table]) => ({ entity, ...table })),
    relationships: plan.relationships
  };
}

/** Restores a saved graph onto the current model. Tables that no longer exist in the model are ignored. */
export function fromGraphFile(data, model) {
  const plan = createPlan(model);
  const exists = entity => plan.tables.has(entity);

  for (const { entity, selected, rowCount, position } of data.tables.filter(table => exists(table.entity))) {
    plan.tables.set(entity, { selected, rowCount, position });
  }

  plan.relationships = data.relationships.filter(edge => exists(edge.entity) && exists(edge.parentEntity));
  return plan;
}

export function downloadGraph(plan) {
  const json = JSON.stringify(toGraphFile(plan), null, 2);
  const url = URL.createObjectURL(new Blob([json], { type: 'application/json' }));

  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = GRAPH_DOWNLOAD_NAME;
  anchor.click();

  setTimeout(() => URL.revokeObjectURL(url));
}
