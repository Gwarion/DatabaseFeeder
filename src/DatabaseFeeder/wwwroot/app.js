import { request } from './api.js';
import { createPlan, selectedTables, rowCount, buildRequest } from './plan.js';
import { byId, element, option, formatNumber } from './components/controls.js';
import { renderTableList } from './components/table-list.js';
import { renderTableEditor } from './components/table-editor.js';
import { renderRunProgress } from './components/run-progress.js';

let plan = createPlan({ entities: [] });
let active = null;
let busy = false;
let runId = null;

function showError(message = '') {
  byId('error').textContent = message;
  byId('error').hidden = !message;
}

function updateSummary() {
  const tables = selectedTables(plan);
  const counts = tables.map(([id]) => rowCount(plan, id));
  const valid = counts.every(count => count !== null) && tables.every(([, table]) => !table.parent.entity ||
    (table.parent.foreignKey && Number.isSafeInteger(Number(table.parent.childrenPerParent)) && Number(table.parent.childrenPerParent) > 0));
  byId('selected-count').textContent = `${tables.length} / ${plan.entities.length}`;
  byId('run-summary').textContent = tables.length
    ? `${formatNumber(counts.reduce((sum, count) => sum + (count || 0), 0))} rows · ${tables.length} ${tables.length === 1 ? 'table' : 'tables'}${valid ? '' : ' · Check configuration'}`
    : 'No tables selected';
  byId('start').disabled = busy || !tables.length || !byId('database').value || !valid;
}

function renderEditor() {
  const focusedId = byId('configuration').contains(document.activeElement) ? document.activeElement.id : null;
  renderTableEditor(byId('configuration'), plan, active, busy, redraw => {
    if (redraw) renderEditor();
    updateSummary();
  });
  if (focusedId) byId(focusedId)?.focus({ preventScroll: true });
}

function selectTable(id, selected) {
  plan.tables.get(id).selected = selected;
  if (selected) active = id;
  else if (active === id) active = selectedTables(plan)[0]?.[0] ?? null;
  renderTables();
  renderEditor();
  updateSummary();
}

function renderTables() {
  const focusedRow = document.activeElement.closest('.table-item');
  const focusedEntity = focusedRow?.dataset.entity;
  const focusedControl = document.activeElement.tagName.toLowerCase();
  renderTableList(byId('tables'), plan, {
    active, busy, query: byId('table-search').value, selectedOnly: byId('selected-only').checked,
    onSelect: selectTable, onOpen: id => selectTable(id, true)
  });
  if (focusedEntity) {
    const row = [...byId('tables').children].find(item => item.dataset.entity === focusedEntity);
    (row?.querySelector(focusedControl) ?? byId('selected-only')).focus({ preventScroll: true });
  }
}

function setBusy(value) {
  busy = value;
  byId('database').disabled = busy || byId('database').options.length < 2;
  byId('refresh').disabled = busy;
  byId('cancel').hidden = !busy;
  byId('cancel').disabled = false;
  renderTables();
  renderEditor();
  updateSummary();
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
  } finally {
    byId('refresh').disabled = false;
    updateSummary();
  }
}

async function pollRun() {
  if (!runId) return;
  try {
    const run = await request(`runs/${encodeURIComponent(runId)}`);
    showError();
    if (renderRunProgress(run)) {
      runId = null;
      setBusy(false);
      return;
    }
  } catch (error) {
    showError(`${error.message} Retrying progress connection; the run may still be active.`);
  }
  window.setTimeout(pollRun, 1000);
}

byId('table-search').addEventListener('input', renderTables);
byId('selected-only').addEventListener('change', renderTables);
byId('database').addEventListener('change', updateSummary);
byId('refresh').addEventListener('click', () => { showError(); loadDatabases(); });
byId('start').addEventListener('click', async () => {
  showError();
  try {
    const payload = buildRequest(plan, byId('database').value);
    setBusy(true);
    const run = await request('runs', payload);
    runId = run.id;
    renderRunProgress(run);
    pollRun();
  } catch (error) {
    showError(error.message);
    setBusy(false);
  }
});
byId('cancel').addEventListener('click', async () => {
  if (!runId) return;
  byId('cancel').disabled = true;
  try { await request(`runs/${encodeURIComponent(runId)}/cancel`, {}); }
  catch (error) { showError(error.message); byId('cancel').disabled = false; }
});

async function initialize() {
  try {
    plan = createPlan(await request('model'));
    byId('model-status').textContent = 'SQL Server';
    renderTables();
    renderEditor();
    await loadDatabases();
  } catch (error) {
    byId('model-status').textContent = 'Configuration required';
    byId('model-status').className = 'badge failed';
    byId('tables').replaceChildren(element('p', 'Model unavailable', 'empty'));
    byId('database').replaceChildren(option('Configuration required', ''));
    byId('refresh').disabled = true;
    showError(error.message);
  }
}

initialize();
