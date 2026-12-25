/**
 * The plan being edited, with no DOM: selected tables and their row counts, card positions and relationships.
 * Also computes each table's row bounds, picks a new link's default kind, and builds the run request.
 */
import { RelationshipKind, RelationshipLabel, RunMode, CardLayout, DEFAULT_ROW_COUNT, GUID_TYPE } from './constants.js';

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

/** Same rule as RelationshipRequest.AppliesTo in the backend : keep both in sync. */
export function isActive(plan, edge) {
  const parentSelected = plan.tables.get(edge.parentEntity).selected;
  const parentReady = edge.kind === RelationshipKind.Existing ? !parentSelected : parentSelected;

  return plan.tables.get(edge.entity).selected && parentReady;
}
/** Why a link is ignored by the run, or undefined when it applies. */
export function inactiveReason(plan, edge) {
  if (isActive(plan, edge)) return undefined;
  if (!plan.tables.get(edge.entity).selected) return 'Inactive: this table is not selected.';
  if (edge.kind === RelationshipKind.Existing) return 'Inactive: the parent table is selected, so its rows are generated. Unselect it to use its existing rows.';
  return 'Inactive: select the parent table too. Until then, this column gets a random GUID.';
}

/** How a link picks its parent row, shared by the relationship list and the graph tooltip. */
export const relationshipDetail = edge => edge.kind === RelationshipKind.Quantity
  ? `Generated parent · ${edge.minChildren}–${edge.maxChildren} children per row`
  : RelationshipLabel[edge.kind];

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

/** The other link that already sets this table's row count, if any : a table has only one. */
export const otherQuantityLink = (plan, edge) => plan.relationships.find(item =>
  item !== edge && item.entity === edge.entity && item.kind === RelationshipKind.Quantity);

/**
 * Tables above this one through Quantity links, nearest first, whether selected or not.
 * Ancestor can only point to one of them.
 */
export function quantityChain(plan, edge) {
  const chain = [];
  const seen = new Set([edge.entity]);

  for (let link = otherQuantityLink(plan, edge); link && !seen.has(link.parentEntity); link = otherQuantityLink(plan, { entity: link.parentEntity })) {
    chain.push(link.parentEntity);
    seen.add(link.parentEntity);
  }

  return chain;
}

/**
 * The other link of this table that leads up to this link's parent, so Ancestor can follow it
 * Desks.UserId → Users follows Desks.ComputerId → Computers when Computers is generated per Users row
 * The current Quantity link wins, then the first link found
 */
export function ancestorPath(plan, edge) {
  const candidates = plan.relationships
    .filter(link => link !== edge && link.entity === edge.entity && link.kind !== RelationshipKind.Existing && link.parentEntity !== edge.parentEntity)
    .sort((a, b) => (b.kind === RelationshipKind.Quantity) - (a.kind === RelationshipKind.Quantity));

  return candidates.find(link =>
    [link.parentEntity, ...quantityChain(plan, { entity: link.parentEntity })].includes(edge.parentEntity));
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
