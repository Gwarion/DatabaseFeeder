/**
 * The plan being edited, with no DOM: selected tables and their row counts, card positions and relationships.
 * Also computes each table's row bounds, picks a new link's default kind, and builds the run request.
 */
import { RelationshipKind, RunMode, CardLayout, DEFAULT_ROW_COUNT, GUID_TYPE } from './constants.js';

export function createPlan(model) {
  return {
    entities: model.entities,
    relationships: [],
    tables: new Map(model.entities.map((entity, index) => [entity.id, {
      selected: false,
      rowCount: DEFAULT_ROW_COUNT,
      position: defaultPosition(index)
    }]))
  };
}

const defaultPosition = index => ({
  x: CardLayout.Margin + (index % CardLayout.Columns) * CardLayout.ColumnWidth,
  y: CardLayout.Margin + Math.floor(index / CardLayout.Columns) * CardLayout.RowHeight
});

export const isGuid = property => property.type === GUID_TYPE;
export const guidProperties = entity => entity.properties.filter(isGuid);
export const isWritableForeignKey = property => isGuid(property) && !property.primaryKey && !property.generated;

export const findEntity = (plan, id) => plan.entities.find(entity => entity.id === id);
export const relationshipOf = (plan, entityId, foreignKey) =>
  plan.relationships.find(edge => edge.entity === entityId && edge.foreignKey === foreignKey);
export const selectedTables = plan => [...plan.tables].filter(([, table]) => table.selected);

export const isActive = (plan, edge) => plan.tables.get(edge.entity).selected && plan.tables.get(edge.parentEntity).selected;
const activeRelationships = plan => plan.relationships.filter(edge => isActive(plan, edge));
export const quantityParent = (plan, id) =>
  activeRelationships(plan).find(edge => edge.entity === id && edge.kind === RelationshipKind.Quantity);

export function rowBounds(plan, id) {
  const table = plan.tables.get(id);
  if (!table.selected) return { min: 0, max: 0 };

  const edge = quantityParent(plan, id);
  if (!edge) return { min: table.rowCount, max: table.rowCount };

  const parent = rowBounds(plan, edge.parentEntity);
  return { min: parent.min * edge.minChildren, max: parent.max * edge.maxChildren };
}

function isQuantityAncestor(plan, entity, ancestor) {
  for (let edge = quantityParent(plan, entity); edge; edge = quantityParent(plan, edge.parentEntity)) {
    if (edge.parentEntity === ancestor) return true;
  }
  return false;
}

export function defaultKind(plan, entity, parentEntity) {
  const hasQuantityParent = plan.relationships.some(edge => edge.entity === entity && edge.kind === RelationshipKind.Quantity);

  if (!hasQuantityParent) return RelationshipKind.Quantity;
  return isQuantityAncestor(plan, entity, parentEntity) ? RelationshipKind.Ancestor : RelationshipKind.Random;
}

export function buildRequest(plan, database, emptyTablesFirst = false, mode = RunMode.Generate) {
  const tables = selectedTables(plan).map(([entity, table]) => ({ entity, rowCount: table.rowCount }));

  return { database, tables, relationships: plan.relationships, emptyTablesFirst, mode };
}
