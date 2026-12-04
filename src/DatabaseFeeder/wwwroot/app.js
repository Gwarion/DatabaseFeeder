import { get, put } from './api.js';
import { ApiPath, RelationshipKind, DEFAULT_CHILDREN_PER_PARENT } from './constants.js';
import { createPlan, selectedTables, rowBounds, buildRequest, defaultKind } from './plan.js';
import { toGraphFile, fromGraphFile, downloadGraph } from './graph-file.js';
import { bindExecution } from './execution.js';
import { byId, option, formatBounds } from './components/controls.js';
import { renderTableList } from './components/table-list.js';
import { renderTableEditor, updateTablePreview } from './components/table-editor.js';
import { createGraph } from './components/graph.js';
import { captureFocus } from './components/focus.js';

let model = { entities: [] }, plan = createPlan(model);
let active = null, edge = null, running = false;
const graph = createGraph(byId('graph'), { onSelect: selectTable, onOpen: openTable, onConnect: connectForeignKey, onEdge: selectEdge });
const showError = (message = '') => { byId('error').textContent = message; byId('error').hidden = !message; };

function totalBounds(tables) {
  return tables.map(([id]) => rowBounds(plan, id))
    .reduce((sum, bounds) => ({ min: sum.min + bounds.min, max: sum.max + bounds.max }), { min: 0, max: 0 });
}

function startBlockedReason(tables) {
  if (running) return 'Generation is running.';
  if (!tables.length) return 'Select tables to generate.';
  if (!byId('database').value) return 'Select a target database.';
  return '';
}

function updateSummary() {
  const tables = selectedTables(plan);
  const reason = startBlockedReason(tables);
  byId('run-summary').textContent = tables.length ? `${formatBounds(totalBounds(tables))} rows · ${tables.length} tables` : 'No tables selected';
  byId('selected-count').textContent = `${tables.length} / ${plan.entities.length}`;
  byId('start').disabled = !!reason;
  byId('start-reason').textContent = reason;
  byId('start-reason').hidden = !reason;
  graph.refresh();
  updateTablePreview(plan, active);
}

function renderTables() {
  renderTableList(byId('tables'), plan, { active, query: byId('table-search').value,
    selectedOnly: byId('selected-only').checked, onSelect: selectTable,
    onOpen: id => { openTable(id); graph.focus(id); } });
}

function renderEditor() {
  renderTableEditor(byId('configuration'), plan, active, edge, {
    onChange: updateSummary, onEdge: selectEdge, onConnect: connectForeignKey,
    onRemove: relationship => { plan.relationships = plan.relationships.filter(item => item !== relationship); edge = null; render(); },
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

function hasOtherQuantityParent(relationship) {
  return plan.relationships.some(item => item !== relationship && item.entity === relationship.entity && item.kind === RelationshipKind.Quantity);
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

function openTable(id) { active = id; if (edge?.entity !== id) edge = null; render(); }
function selectTable(id, selected) { plan.tables.get(id).selected = selected; render(); }
function selectEdge(relationship) { active = relationship.entity; edge = relationship; render(); }

function connectForeignKey(entity, foreignKey, parentEntity) {
  const others = plan.relationships.filter(item => !(item.entity === entity && item.foreignKey === foreignKey));
  const relationship = { entity, foreignKey, parentEntity, kind: defaultKind({ ...plan, relationships: others }, entity, parentEntity),
    minChildren: DEFAULT_CHILDREN_PER_PARENT, maxChildren: DEFAULT_CHILDREN_PER_PARENT };
  plan.relationships = [...others, relationship];
  active = entity; edge = relationship; showError(); render();
}

/** While a run is active only Generate and Cancel change: the server already has its own copy of the request. */
function setRunning(value) {
  running = value;
  byId('cancel').hidden = !running;
  byId('cancel').disabled = false;
  updateSummary();
}

async function loadDatabases() {
  const previous = byId('database').value || model.defaultDatabase;
  try {
    const databases = await get(ApiPath.Databases);
    byId('database').replaceChildren(option('Select database', ''), ...databases.map(database => option(database, database)));
    if (databases.includes(previous)) byId('database').value = previous;
    byId('database').disabled = false;
  } catch (error) {
    byId('database').replaceChildren(option('Connection unavailable', ''));
    showError(error.message);
  } finally { byId('refresh').disabled = false; updateSummary(); }
}

async function saveGraph() {
  try {
    await put(ApiPath.Graph, toGraphFile(plan));
    showError();
  } catch (error) { showError(error.message); }
}

function loadPlan(imported) { plan = imported; active = null; edge = null; render(); graph.resetView(); }

byId('table-search').addEventListener('input', renderTables);
byId('selected-only').addEventListener('change', renderTables);
byId('database').addEventListener('change', updateSummary);
byId('refresh').addEventListener('click', () => { showError(); loadDatabases(); });
byId('save').addEventListener('click', saveGraph);
byId('export').addEventListener('click', () => downloadGraph(plan));
byId('import').addEventListener('click', () => byId('graph-file').click());
byId('graph-file').addEventListener('change', async event => {
  try { loadPlan(fromGraphFile(JSON.parse(await event.target.files[0].text()), model)); showError(); }
  catch (error) { showError(error.message); }
  finally { event.target.value = ''; }
});
bindExecution(() => buildRequest(plan, byId('database').value, byId('empty-first').checked), setRunning, showError);

async function initialize() {
  try {
    model = await get(ApiPath.Model);
    const saved = await get(ApiPath.Graph);
    loadPlan(saved ? fromGraphFile(saved, model) : createPlan(model));
    byId('model-status').textContent = 'SQL Server';
    for (const id of ['save', 'export', 'import']) byId(id).disabled = false;
    await loadDatabases();
  } catch (error) {
    byId('model-status').textContent = 'Configuration required';
    byId('model-status').className = 'badge failed';
    showError(error.message);
  }
}

initialize();
