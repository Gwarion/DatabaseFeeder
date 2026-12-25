/**
 * Entry point: loads the EF model, the saved graph and the database list, then wires the page's buttons.
 * Save graph stores the plan on the server, where it loads on the next start; Import and Export use graph files.
 */
import { state } from './state.js';
import { get, put } from './core/api.js';
import { ApiPath, GRAPH_DOWNLOAD_NAME, SAVED_FEEDBACK_MS, Zoom } from './core/constants.js';
import { createPlan, buildRequest } from './core/plan.js';
import { toGraphFile, fromGraphFile } from './core/graph-file.js';
import { byId, option, bindConfirmButton } from './components/controls.js';
import { bindExecution } from './execution.js';
import { initView, renderTables, updateSummary, showError } from './view.js';
import * as actions from './actions.js';

const graph = initView(actions);

function setRunning(running) {
  state.running = running;

  byId('cancel').hidden = !running;
  byId('cancel').disabled = false;

  updateSummary();
}

async function loadDatabases() {
  const select = byId('database');
  const previous = select.value || state.model.defaultDatabase;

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
  const button = byId('save');
  button.disabled = true;

  try {
    await put(ApiPath.Graph, toGraphFile(state.plan));
    showError();
    flashSaved(button);
  } catch (error) {
    showError(error.message);
  } finally {
    button.disabled = false;
  }
}

// short "Saved" feedback on the button, then back to its label
function flashSaved(button) {
  const label = button.dataset.label ??= button.textContent;

  button.textContent = 'Saved ✓';
  button.classList.add('saved');

  clearTimeout(button.savedTimer);
  button.savedTimer = setTimeout(() => {
    button.textContent = label;
    button.classList.remove('saved');
  }, SAVED_FEEDBACK_MS);
}

async function importGraph(event) {
  try {
    const data = JSON.parse(await event.target.files[0].text());
    actions.loadPlan(fromGraphFile(data, state.model));
    showError();
  } catch (error) {
    showError(error.message);
  } finally {
    event.target.value = '';
  }
}

function exportGraph() {
  const json = JSON.stringify(toGraphFile(state.plan), null, 2);
  const url = URL.createObjectURL(new Blob([json], { type: 'application/json' }));

  const anchor = document.createElement('a');
  anchor.href = url;
  anchor.download = GRAPH_DOWNLOAD_NAME;
  anchor.click();

  setTimeout(() => URL.revokeObjectURL(url));
}

byId('table-search').addEventListener('input', renderTables);
byId('selected-only').addEventListener('change', renderTables);

byId('database').addEventListener('change', updateSummary);
byId('refresh').addEventListener('click', () => {
  showError();
  loadDatabases();
});

byId('save').addEventListener('click', saveGraph);
byId('export').addEventListener('click', exportGraph);
byId('import').addEventListener('click', () => byId('graph-file').click());
byId('graph-file').addEventListener('change', importGraph);

byId('zoom-in').addEventListener('click', () => graph.zoomBy(Zoom.Step));
byId('zoom-out').addEventListener('click', () => graph.zoomBy(-Zoom.Step));
byId('zoom-level').addEventListener('click', () => graph.resetView());
bindConfirmButton(byId('reset'), 'Click again to reset', actions.resetSchema);
bindConfirmButton(byId('remove-links'), 'Click again to remove', actions.removeAllRelationships);

bindExecution(mode => buildRequest(state.plan, byId('database').value, byId('empty-first').checked, mode), setRunning, showError);

async function initialize() {
  try {
    state.model = await get(ApiPath.Model);
    const saved = await get(ApiPath.Graph);

    actions.loadPlan(saved ? fromGraphFile(saved, state.model) : createPlan(state.model));

    byId('model-status').textContent = 'SQL Server';
    for (const id of ['save', 'export', 'import', 'reset', 'remove-links']) byId(id).disabled = false;

    await loadDatabases();
  } catch (error) {
    byId('model-status').textContent = 'Configuration required';
    byId('model-status').className = 'badge failed';
    showError(error.message);
  }
}

initialize();
