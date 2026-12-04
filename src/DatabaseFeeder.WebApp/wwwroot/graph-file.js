import { createPlan, validateRelationships, rowBounds } from './plan.js';

export function serializeGraph(plan) {
  return JSON.stringify({
    version: 1,
    tables: [...plan.tables].map(([entity, table]) => ({ entity, ...table })),
    relationships: plan.relationships
  }, null, 2);
}

export function parseGraph(text, model) {
  let data;
  try { data = JSON.parse(text); }
  catch { throw new Error('The graph file is not valid JSON.'); }
  if (!data || data.version !== 1 || !Array.isArray(data.tables) || !Array.isArray(data.relationships)) {
    throw new Error('Expected a version 1 graph with tables and relationships.');
  }
  const plan = createPlan(model);
  const seen = new Set();
  for (const table of data.tables) {
    if (!table || !plan.tables.has(table.entity)) throw new Error(`Unknown table: ${table?.entity ?? '(missing)'}.`);
    if (seen.has(table.entity)) throw new Error(`Duplicate table: ${table.entity}.`);
    seen.add(table.entity);
    if (typeof table.selected !== 'boolean' || !Number.isSafeInteger(table.rowCount) || table.rowCount < 1 ||
        !Number.isFinite(table.position?.x) || !Number.isFinite(table.position?.y) ||
        table.position.x < 0 || table.position.y < 0 || table.position.x > 100000 || table.position.y > 100000) {
      throw new Error(`Invalid selection, row count or position for ${table.entity}.`);
    }
    plan.tables.set(table.entity, {
      selected: table.selected, rowCount: table.rowCount,
      position: { x: table.position.x, y: table.position.y }
    });
  }
  plan.relationships = data.relationships.map(edge => {
    if (!edge || typeof edge.entity !== 'string' || typeof edge.foreignKey !== 'string' || typeof edge.parentEntity !== 'string') {
      throw new Error('Each relationship needs a child table, GUID property and parent table.');
    }
    return { entity: edge.entity, foreignKey: edge.foreignKey, parentEntity: edge.parentEntity,
      controlsQuantity: edge.controlsQuantity, referenceMode: edge.referenceMode ?? 'ancestor', minChildren: edge.minChildren, maxChildren: edge.maxChildren };
  });
  validateRelationships(plan);
  for (const [id, table] of plan.tables) if (table.selected) rowBounds(plan, id);
  return plan;
}

export function downloadGraph(plan) {
  const json = serializeGraph(plan);
  parseGraph(json, { entities: plan.entities, relationships: plan.suggestions });
  const url = URL.createObjectURL(new Blob([json], { type: 'application/json' }));
  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = 'database-feeder.graph.json';
  anchor.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
