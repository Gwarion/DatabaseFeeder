import { referenceMode } from './relationship-mode.js';

export function createPlan(model) {
  return {
    entities: model.entities, suggestions: model.relationships || [], relationships: [],
    tables: new Map(model.entities.map((entity, index) => [entity.id, {
      selected: false, rowCount: 1000,
      position: { x: 40 + (index % 4) * 280, y: 40 + Math.floor(index / 4) * 300 }
    }]))
  };
}

export const selectedTables = plan => [...plan.tables].filter(([, table]) => table.selected);
export const guidProperties = entity => entity.properties.filter(property => property.type === 'Guid');
export const activeRelationships = plan => plan.relationships.filter(edge =>
  plan.tables.get(edge.entity)?.selected && plan.tables.get(edge.parentEntity)?.selected);
export const quantityParent = (plan, id) => activeRelationships(plan).find(edge => edge.entity === id && edge.controlsQuantity);

export function rowBounds(plan, id, ancestors = new Set()) {
  if (ancestors.has(id)) throw new Error('Quantity relationships contain a cycle.');
  const table = plan.tables.get(id);
  if (!table?.selected) return { min: 0, max: 0 };
  const edge = quantityParent(plan, id);
  if (!edge) {
    if (!Number.isSafeInteger(table.rowCount) || table.rowCount < 1) throw new Error('Root row counts must be positive whole numbers.');
    return { min: table.rowCount, max: table.rowCount };
  }
  validateRange(edge);
  const parent = rowBounds(plan, edge.parentEntity, new Set([...ancestors, id]));
  const bounds = { min: parent.min * edge.minChildren, max: parent.max * edge.maxChildren };
  if (!Number.isSafeInteger(bounds.max)) throw new Error('The requested row count is too large.');
  return bounds;
}

export function validateRange(edge) {
  if (!Number.isSafeInteger(edge.minChildren) || !Number.isSafeInteger(edge.maxChildren) ||
      edge.minChildren < 0 || edge.maxChildren < edge.minChildren || edge.maxChildren > 2147483647) {
    throw new Error('Children per parent must be whole numbers with 0 <= minimum <= maximum <= 2,147,483,647.');
  }
}

export function validateRelationships(plan) {
  const properties = new Set();
  const quantities = new Set();
  for (const edge of plan.relationships) {
    const child = plan.entities.find(entity => entity.id === edge.entity);
    const parent = plan.entities.find(entity => entity.id === edge.parentEntity);
    const property = child?.properties.find(property => property.name === edge.foreignKey);
    if (!parent || !property || property.type !== 'Guid' || property.primaryKey || property.generated || child.id === parent.id ||
        !parent.properties.some(property => property.primaryKey && property.type === 'Guid')) {
      throw new Error('A relationship must connect a writable GUID property to another table\'s GUID primary key.');
    }
    const key = `${edge.entity}\0${edge.foreignKey}`;
    if (properties.has(key)) throw new Error(`Only one relationship is allowed for ${child.table}.${edge.foreignKey}.`);
    properties.add(key);
    if (typeof edge.controlsQuantity !== 'boolean' || !['ancestor', 'random'].includes(referenceMode(edge))) throw new Error('Choose a relationship mode.');
    validateRange(edge);
    if (edge.controlsQuantity) {
      if (quantities.has(edge.entity)) throw new Error(`Only one parent can control the quantity of ${child.table}.`);
      quantities.add(edge.entity);
    }
  }
}

export function buildRequest(plan, database) {
  if (!database) throw new Error('Select a target database.');
  validateRelationships(plan);
  validateActiveRelationships(plan);
  const tables = selectedTables(plan).map(([entity, table]) => {
    rowBounds(plan, entity);
    return { entity, rowCount: table.rowCount };
  });
  if (!tables.length) throw new Error('Select at least one table.');
  return { database, tables, relationships: plan.relationships.map(edge => ({ ...edge, referenceMode: referenceMode(edge) })) };
}

export function validateActiveRelationships(plan) {
  const active = activeRelationships(plan);
  const visited = new Set(), visiting = new Set();
  function visit(id) {
    if (visiting.has(id)) throw new Error('Relationships contain a cycle.');
    if (visited.has(id)) return;
    visiting.add(id);
    for (const edge of active.filter(edge => edge.entity === id)) visit(edge.parentEntity);
    visiting.delete(id); visited.add(id);
  }
  for (const [id] of selectedTables(plan)) visit(id);
  const parents = new Map(active.filter(edge => edge.controlsQuantity).map(edge => [edge.entity, edge.parentEntity]));
  for (const [id] of selectedTables(plan)) {
    const ancestors = new Set([id]);
    let parent = parents.get(id);
    while (parent) {
      if (ancestors.has(parent)) throw new Error('Quantity relationships contain a cycle.');
      ancestors.add(parent);
      parent = parents.get(parent);
    }
    for (const edge of active.filter(edge => edge.entity === id && !edge.controlsQuantity)) {
      if (!ancestors.has(edge.parentEntity)) {
        const table = plan.entities.find(entity => entity.id === id).table;
        throw new Error(`${table}.${edge.foreignKey} must reference an ancestor in its active quantity chain.`);
      }
    }
  }
}
