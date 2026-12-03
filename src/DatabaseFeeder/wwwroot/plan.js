export function createPlan(model) {
  return {
    entities: model.entities,
    relationships: model.relationships || [],
    tables: new Map(model.entities.map(entity => [entity.id, {
      selected: false, rowCount: 1000,
      parent: { entity: '', foreignKey: '', childrenPerParent: 3 }
    }]))
  };
}

export const selectedTables = plan => [...plan.tables].filter(([, table]) => table.selected);

export function rowCount(plan, id, ancestors = new Set()) {
  if (ancestors.has(id)) return null;
  ancestors.add(id);
  const table = plan.tables.get(id);
  if (!table?.selected) return null;
  const count = table.parent.entity
    ? rowCount(plan, table.parent.entity, ancestors) * Number(table.parent.childrenPerParent)
    : Number(table.rowCount);
  return Number.isSafeInteger(count) && count > 0 ? count : null;
}

export function buildRequest(plan, database) {
  const tables = selectedTables(plan).map(([entity, table]) => {
    const count = rowCount(plan, entity);
    if (count === null) throw new Error('Use positive whole row counts and select parents without circular relationships.');
    const parent = table.parent.entity ? { ...table.parent, childrenPerParent: Number(table.parent.childrenPerParent) } : null;
    if (parent && (!parent.foreignKey || !Number.isSafeInteger(parent.childrenPerParent) || parent.childrenPerParent < 1)) {
      throw new Error('Choose a foreign key and positive whole children count for each parent mapping.');
    }
    return { entity, rowCount: count, parent };
  });
  return { database, tables };
}
