/**
 * The user's edits to the plan: opening and selecting tables, linking foreign keys, changing or removing links,
 * loading a plan and resetting the schema. Each edit updates the shared state, then redraws the page.
 * configureCount opens whatever sets a table's row count: its own root rows, or its quantity parent's children range.
 */
import { state } from './state.js';
import { RelationshipKind, DEFAULT_CHILDREN_PER_PARENT } from './core/constants.js';
import { createPlan, defaultKind, quantityParent } from './core/plan.js';
import { byId } from './components/controls.js';
import { render, showError, resetGraphView } from './view.js';

export function openTable(id) {
  state.active = id;
  if (state.edge?.entity !== id) state.edge = null;
  render();
}

export function selectTable(id, selected) {
  state.plan.tables.get(id).selected = selected;
  render();
}

export function selectEdge(relationship) {
  state.active = relationship.entity;
  state.edge = relationship;
  render();
}

export function configureCount(id) {
  const parent = quantityParent(state.plan, id);

  if (parent) selectEdge(parent);
  else openTable(id);

  const input = byId(parent ? 'min-children' : 'row-count');
  input.focus();
  input.select();
}

export function changeKind(relationship, kind) {
  if (kind === RelationshipKind.Quantity && hasOtherQuantityParent(relationship)) {
    showError('Only one relationship can control a table\'s quantity. Change the existing one first.');
  } else {
    relationship.kind = kind;
    showError();
  }

  render();
}

function hasOtherQuantityParent(relationship) {
  return state.plan.relationships.some(item =>
    item !== relationship && item.entity === relationship.entity && item.kind === RelationshipKind.Quantity);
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
