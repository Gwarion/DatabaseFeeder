import { isQuantityAncestor } from './relationship-mode.js';
import { request } from './api.js';
import { createPlan, selectedTables, rowBounds, buildRequest, validateRelationships, validateActiveRelationships } from './plan.js';
import { parseGraph, downloadGraph } from './graph-file.js';
import { bindExecution } from './execution.js';
import { byId, option, formatNumber } from './components/controls.js';
import { renderTableList } from './components/table-list.js';
import { renderTableEditor, updateTablePreview } from './components/table-editor.js';
import { createGraph } from './components/graph.js';
import { captureFocus } from './components/focus.js';

let model = { entities: [] }, plan = createPlan(model);
let active = null, edge = null, busy = false;
const graph = createGraph(byId('graph'), { onSelect: selectTable, onOpen: openTable, onConnect: connect, onEdge: selectEdge });
const showError = (message = '') => { byId('error').textContent = message; byId('error').hidden = !message; };

function updateSummary() {
  const tables = selectedTables(plan);
  let validationError = '';
  try {
    validateRelationships(plan);
    validateActiveRelationships(plan);
    const total = tables.reduce((sum, [id]) => {
      const bounds = rowBounds(plan, id);
      return { min: sum.min + bounds.min, max: sum.max + bounds.max };
    }, { min: 0, max: 0 });
    if (!Number.isSafeInteger(total.max)) throw new Error('The total row count is too large.');
    byId('run-summary').textContent = tables.length
      ? `${formatNumber(total.min)}${total.min === total.max ? '' : `–${formatNumber(total.max)}`} rows · ${tables.length} tables`
      : 'No tables selected';
  } catch (error) { validationError = error.message; byId('run-summary').textContent = 'Check the generation plan'; }
  byId('selected-count').textContent = `${tables.length} / ${plan.entities.length}`;
  const reason = busy ? 'Generation is running.' : !tables.length ? 'Select tables to generate.'
    : !byId('database').value ? 'Select a target database.' : validationError;
  byId('start').disabled = !!reason;
  byId('start-reason').textContent = reason;
  byId('start-reason').hidden = !reason;
  graph.refresh();
  updateTablePreview(plan, active);
}

function renderTables() {
  renderTableList(byId('tables'), plan, { active, busy, query: byId('table-search').value,
    selectedOnly: byId('selected-only').checked, onSelect: selectTable,
    onOpen: id => { openTable(id); graph.focus(id); } });
}
function renderEditor() {
  renderTableEditor(byId('configuration'), plan, active, edge, busy, {
    onChange: updateSummary, onEdge: selectEdge, onConnect: connect,
    onRemove: relationship => { plan.relationships = plan.relationships.filter(item => item !== relationship); edge = null; render(); },
    onMode: (relationship, quantity) => {
      if (quantity && plan.relationships.some(item => item !== relationship && item.entity === relationship.entity && item.controlsQuantity)) {
        showError('Only one relationship can control a table\'s quantity. Change the existing quantity relationship to a reference first.');
      } else {
        relationship.controlsQuantity = quantity;
        relationship.referenceMode = mode === 'random' ? 'random' : 'ancestor';
        showError();
      }
      render();
    }
  });
}
function render() {
  const restoreFocus = captureFocus();
  renderTables(); renderEditor();
  graph.render(plan, { active, edge, busy });
  updateSummary();
  restoreFocus();
}
function openTable(id) { active = id; if (edge?.entity !== id) edge = null; render(); }
function selectTable(id, selected) { plan.tables.get(id).selected = selected; render(); }
function selectEdge(relationship) { active = relationship.entity; edge = relationship; render(); }
function connect(entity, foreignKey, parentEntity) {
  const existing = plan.relationships.find(item => item.entity === entity && item.foreignKey === foreignKey);
  const relationship = { entity, foreignKey, parentEntity,
    controlsQuantity: existing?.controlsQuantity ?? !plan.relationships.some(item => item.entity === entity && item.controlsQuantity),
    referenceMode: existing?.parentEntity === parentEntity ? existing.referenceMode ?? 'ancestor'
      : isQuantityAncestor(plan, entity, parentEntity) ? 'ancestor' : 'random',
    minChildren: existing?.minChildren ?? 3, maxChildren: existing?.maxChildren ?? 3 };
  if (relationship.controlsQuantity) relationship.referenceMode = 'ancestor';
  const candidate = { ...plan, relationships: [...plan.relationships.filter(item => item !== existing), relationship] };
  try { validateRelationships(candidate); }
  catch (error) { showError(error.message); return; }
  plan.relationships = candidate.relationships;
  active = entity; edge = relationship; showError(); render();
}
function setBusy(value) {
  busy = value;
  byId('database').disabled = busy || byId('database').options.length < 2;
  byId('refresh').disabled = busy;
  byId('import').disabled = busy;
  byId('cancel').hidden = !busy;
  byId('cancel').disabled = false;
  render();
}
async function loadDatabases() {
  byId('refresh').disabled = true;
  byId('database').disabled = true;
  const previous = byId('database').value;
  try {
    const databases = await request('databases');
    byId('database').replaceChildren(option('Select database', ''), ...databases.map(database => option(database, database)));
    if (databases.includes(previous)) byId('database').value = previous;
    if (!databases.length) showError('No accessible databases found.');
    byId('database').disabled = !databases.length;
  } catch (error) {
    byId('database').replaceChildren(option('Connection unavailable', ''));
    showError(error.message);
  } finally { byId('refresh').disabled = false; updateSummary(); }
}

byId('table-search').addEventListener('input', renderTables);
byId('selected-only').addEventListener('change', renderTables);
byId('database').addEventListener('change', updateSummary);
byId('refresh').addEventListener('click', () => { showError(); loadDatabases(); });
byId('export').addEventListener('click', () => {
  try { downloadGraph(plan); showError(); }
  catch (error) { showError(error.message); }
});
byId('import').addEventListener('click', () => byId('graph-file').click());
byId('graph-file').addEventListener('change', async event => {
  const file = event.target.files[0];
  if (!file || busy) return;
  try {
    if (file.size > 5 * 1024 * 1024) throw new Error('Graph files must be smaller than 5 MB.');
    const imported = parseGraph(await file.text(), model);
    if (busy) return;
    plan = imported; active = null; edge = null; showError(); render(); graph.resetView();
  } catch (error) { showError(error.message); }
  finally { event.target.value = ''; }
});
bindExecution(() => buildRequest(plan, byId('database').value), setBusy, showError);

async function initialize() {
  try {
    model = await request('model'); plan = createPlan(model);
    byId('model-status').textContent = 'SQL Server';
    byId('export').disabled = false; byId('import').disabled = false;
    render(); await loadDatabases();
  } catch (error) {
    byId('model-status').textContent = 'Configuration required';
    byId('model-status').className = 'badge failed';
    byId('refresh').disabled = true; showError(error.message);
  }
}
initialize();

