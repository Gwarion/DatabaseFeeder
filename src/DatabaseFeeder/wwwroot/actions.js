/**
 * The user's edits to the plan: opening and selecting tables, linking foreign keys, changing or removing links,
 * loading a plan and resetting the schema. Each edit updates the shared state, then redraws the page.
 * configureCount opens whatever sets a table's row count: its own root rows, or its quantity parent's children range.
 */
import { state } from './state.js';
import { RelationshipKind, DEFAULT_CHILDREN_PER_PARENT } from './core/constants.js';
import { createPlan, defaultKind, quantityParent, quantityChain, ancestorPath } from './core/plan.js';
import { byId } from './components/controls.js';
import { render, showError, resetGraphView } from './view.js';

// a link shows on both of its tables : child or parent side
const touches = (relationship, id) => relationship.entity === id || relationship.parentEntity === id;

export function openTable(id) {
  state.active = id;
  if (state.edge && !touches(state.edge, id)) state.edge = null;
  render();
}

export function selectTable(id, selected) {
  state.plan.tables.get(id).selected = selected;
  render();
}

export function selectEdge(relationship) {
  // keep the open table when the link touches it, otherwise open its child table
  if (!touches(relationship, state.active)) state.active = relationship.entity;
  state.edge = relationship;
  render();
}

export function configureCount(id) {
  const parent = quantityParent(state.plan, id);

  // the count belongs to this table : open it before selecting its Quantity link
  state.active = id;
  if (parent) selectEdge(parent);
  else openTable(id);

  const input = byId(parent ? 'min-children' : 'row-count');
  input.focus();
  input.select();
}

export function changeKind(relationship, kind) {
  relationship.kind = kind;

  // Quantity : this link takes the row count over from the table's other Quantity link
  if (kind === RelationshipKind.Quantity) setQuantityLink(relationship);

  // Ancestor : the link it follows must set the row count, so it becomes the Quantity link
  const path = kind === RelationshipKind.Ancestor && ancestorPath(state.plan, relationship);
  if (path) setQuantityLink(path);

  // Ancestor links that lost their Quantity chain would fail the run : back to random
  for (const link of state.plan.relationships.filter(item => item.entity === relationship.entity && item.kind === RelationshipKind.Ancestor)) {
    if (!quantityChain(state.plan, link).includes(link.parentEntity)) link.kind = RelationshipKind.Random;
  }

  render();
}

/** Makes this link the table's only Quantity link : the previous one becomes random */
function setQuantityLink(quantityLink) {
  quantityLink.kind = RelationshipKind.Quantity;

  for (const link of state.plan.relationships) {
    if (link !== quantityLink && link.entity === quantityLink.entity && link.kind === RelationshipKind.Quantity) link.kind = RelationshipKind.Random;
  }
}

export function connectForeignKey(entity, foreignKey, parentEntity) {
  const others = state.plan.relationships.filter(item => !(item.entity === entity && item.foreignKey === foreignKey));
  const kind = defaultKind({ ...state.plan, relationships: others }, entity, parentEntity);

  const relationship = {
    entity,
    foreignKey,
    parentEntity,
    kind,
    minChildren: DEFAULT_CHILDREN_PER_PARENT,
    maxChildren: DEFAULT_CHILDREN_PER_PARENT
  };

  state.plan.relationships = [...others, relationship];
  // a new link is meant to be used : select both tables so it is active right away
  // unselecting a table later keeps the link, it just becomes inactive
  state.plan.tables.get(entity).selected = true;
  state.plan.tables.get(parentEntity).selected = true;
  state.active = entity;
  state.edge = relationship;

  showError();
  render();
}

export function removeRelationship(relationship) {
  state.plan.relationships = state.plan.relationships.filter(item => item !== relationship);
  state.edge = null;
  render();
}

/** Removes every link : tables keep their selection, row count and position */
export function removeAllRelationships() {
  state.plan.relationships = [];
  state.edge = null;
  render();
}

export function loadPlan(plan) {
  state.plan = plan;
  state.active = null;
  state.edge = null;

  render();
  resetGraphView();
}

export function resetSchema() {
  byId('table-search').value = '';
  byId('selected-only').checked = false;
  byId('empty-first').checked = false;

  showError();
  loadPlan(createPlan(state.model));
}
