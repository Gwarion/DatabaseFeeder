import { get, put } from './api.js';
import { ApiPath, RelationshipKind, DEFAULT_CHILDREN_PER_PARENT, Zoom } from './constants.js';
import { createPlan, selectedTables, rowBounds, buildRequest, defaultKind, quantityParent } from './plan.js';
import { toGraphFile, fromGraphFile, downloadGraph } from './graph-file.js';
import { bindExecution } from './execution.js';
import { byId, option, formatBounds, bindConfirmButton } from './components/controls.js';
import { renderTableList } from './components/table-list.js';
import { renderTableEditor, updateTablePreview } from './components/table-editor.js';
import { createGraph } from './components/graph.js';
import { captureFocus } from './components/focus.js';

let model = { entities: [] };
let plan = createPlan(model);

let active = null;
let edge = null;
let running = false;

const graph = createGraph(byId('graph'), {
  onSelect: selectTable,
  onOpen: openTable,
  onConnect: connectForeignKey,
  onEdge: selectEdge,
  onCount: configureCount,
  onZoom: showZoom
});

function showError(message = '') {
  byId('error').textContent = message;
  byId('error').hidden = !message;
}

// ── Summary ──────────────────────────────────────────────

function totalBounds(tables) {
  return tables
    .map(([id]) => rowBounds(plan, id))
    .reduce((sum, bounds) => ({ min: sum.min + bounds.min, max: sum.max + bounds.max }), { min: 0, max: 0 });
}

const plural = (count, word) => `${word}${count === 1 ? '' : 's'}`;

function updateSummary() {
  const tables = selectedTables(plan);
  const bounds = totalBounds(tables);
  const canRun = !running && tables.length > 0 && !!byId('database').value;

  byId('run-summary').textContent =
    `${formatBounds(bounds)} ${plural(bounds.max, 'row')} · ${tables.length} ${plural(tables.length, 'table')}`;
  byId('selected-count').textContent = `${tables.length} / ${plan.entities.length}`;

  // Both actions grey out together until there is something to run on.
  for (const action of document.querySelectorAll('.run-action')) action.classList.toggle('inactive', !canRun);
  byId('start').disabled = !canRun;
  byId('empty').disabled = !canRun;
  byId('empty-first').disabled = !canRun;

  graph.refresh();
  updateTablePreview(plan, active);
}

// ── Rendering ────────────────────────────────────────────

function renderTables() {
  renderTableList(byId('tables'), plan, {
    active,
    query: byId('table-search').value,
    selectedOnly: byId('selected-only').checked,
    onSelect: selectTable,
    onOpen: id => {
      openTable(id);
      graph.focus(id);
    }
  });
}

function renderEditor() {
  renderTableEditor(byId('configuration'), plan, active, edge, {
    onChange: updateSummary,
    onEdge: selectEdge,
    onConnect: connectForeignKey,
    onRemove: removeRelationship,
    onKind: changeKind
  });
}

function render() {
  const restoreFocus = captureFocus();

  renderTables();
  renderEditor();
  graph.render(plan, { active, edge });
  updateSummary();

  restoreFocus();
}

function showZoom(zoom) {
  byId('zoom-level').textContent = `${Math.round(zoom * 100)}%`;
  byId('zoom-out').disabled = zoom <= Zoom.Min;
  byId('zoom-in').disabled = zoom >= Zoom.Max;
}

// ── Plan changes ─────────────────────────────────────────

function openTable(id) {
  active = id;
  if (edge?.entity !== id) edge = null;
  render();
}

function selectTable(id, selected) {
  plan.tables.get(id).selected = selected;
  render();
}

function selectEdge(relationship) {
  active = relationship.entity;
  edge = relationship;
  render();
}

/**
 * A table's count comes either from its own root rows or from the children range of its quantity parent:
 * open whichever one controls it.
 */
function configureCount(id) {
  const parent = quantityParent(plan, id);

  if (parent) selectEdge(parent);
  else openTable(id);

  const input = byId(parent ? 'min-children' : 'row-count');
  input.focus();
  input.select();
}

function hasOtherQuantityParent(relationship) {
  return plan.relationships.some(item =>
    item !== relationship && item.entity === relationship.entity && item.kind === RelationshipKind.Quantity);
}

function changeKind(relationship, kind) {
  if (kind === RelationshipKind.Quantity && hasOtherQuantityParent(relationship)) {
    showError('Only one relationship can control a table\'s quantity. Change the existing one first.');
  } else {
    relationship.kind = kind;
    showError();
  }

  render();
}

function connectForeignKey(entity, foreignKey, parentEntity) {
  const others = plan.relationships.filter(item => !(item.entity === entity && item.foreignKey === foreignKey));
  const kind = defaultKind({ ...plan, relationships: others }, entity, parentEntity);

  const relationship = {
    entity,
    foreignKey,
    parentEntity,
    kind,
    minChildren: DEFAULT_CHILDREN_PER_PARENT,
    maxChildren: DEFAULT_CHILDREN_PER_PARENT
  };

  plan.relationships = [...others, relationship];
  active = entity;
  edge = relationship;

  showError();
  render();
}

function removeRelationship(relationship) {
  plan.relationships = plan.relationships.filter(item => item !== relationship);
  edge = null;
  render();
}

function loadPlan(imported) {
  plan = imported;
  active = null;
  edge = null;

  render();
  graph.resetView();
}

/** Clears selections, links and layout. The saved graph on disk is untouched until Save graph. */
function resetSchema() {
  byId('table-search').value = '';
  byId('selected-only').checked = false;
  byId('empty-first').checked = false;

  showError();
  loadPlan(createPlan(model));
}

// ── Execution ────────────────────────────────────────────

/** While a run is active only the run buttons change: the server already has its own copy of the request. */
function setRunning(value) {
  running = value;

  byId('cancel').hidden = !running;
  byId('cancel').disabled = false;

  updateSummary();
}

// ── Server ───────────────────────────────────────────────

async function loadDatabases() {
  const select = byId('database');
  const previous = select.value || model.defaultDatabase;

  try {
    const databases = await get(ApiPath.Databases);

    select.replaceChildren(option('Select database', ''), ...databases.map(database => option(database, database)));
    if (databases.includes(previous)) select.value = previous;
    select.disabled = false;
  } catch (error) {
    select.replaceChildren(option('Connection unavailable', ''));
    showError(error.message);
  } finally {
    byId('refresh').disabled = false;
    updateSummary();
  }
}

async function saveGraph() {
  try {
    await put(ApiPath.Graph, toGraphFile(plan));
    showError();
  } catch (error) {
    showError(error.message);
  }
}

async function importGraph(event) {
  try {
    const data = JSON.parse(await event.target.files[0].text());
    loadPlan(fromGraphFile(data, model));
    showError();
  } catch (error) {
    showError(error.message);
  } finally {
    event.target.value = '';
  }
}

// ── Wiring ───────────────────────────────────────────────

byId('table-search').addEventListener('input', renderTables);
byId('selected-only').addEventListener('change', renderTables);

byId('database').addEventListener('change', updateSummary);
byId('refresh').addEventListener('click', () => {
  showError();
  loadDatabases();
});

byId('save').addEventListener('click', saveGraph);
byId('export').addEventListener('click', () => downloadGraph(plan));
byId('import').addEventListener('click', () => byId('graph-file').click());
byId('graph-file').addEventListener('change', importGraph);

byId('zoom-in').addEventListener('click', () => graph.zoomBy(Zoom.Step));
byId('zoom-out').addEventListener('click', () => graph.zoomBy(-Zoom.Step));
byId('zoom-level').addEventListener('click', () => graph.resetView());
bindConfirmButton(byId('reset'), 'Click again to reset', resetSchema);

bindExecution(mode => buildRequest(plan, byId('database').value, byId('empty-first').checked, mode), setRunning, showError);

async function initialize() {
  try {
    model = await get(ApiPath.Model);
    const saved = await get(ApiPath.Graph);

    loadPlan(saved ? fromGraphFile(saved, model) : createPlan(model));

    byId('model-status').textContent = 'SQL Server';
    for (const id of ['save', 'export', 'import', 'reset']) byId(id).disabled = false;

    await loadDatabases();
  } catch (error) {
    byId('model-status').textContent = 'Configuration required';
    byId('model-status').className = 'badge failed';
    showError(error.message);
  }
}

initialize();
