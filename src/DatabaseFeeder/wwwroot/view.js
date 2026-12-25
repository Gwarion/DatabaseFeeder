/**
 * Redraws the page from the shared state: table list, graph, table editor, run summary, error banner and zoom label.
 * initView receives the user actions that the graph, the table list and the table editor call back into.
 */
import { state } from './state.js';
import { Zoom } from './core/constants.js';
import { selectedTables, rowBounds } from './core/plan.js';
import { byId, formatBounds, renderError } from './components/controls.js';
import { renderTableList } from './components/table-list.js';
import { renderTableEditor, updateTablePreview } from './components/table-editor.js';
import { createGraph } from './components/graph.js';
import { captureFocus } from './components/focus.js';

let actions;
let graph;

export function initView(userActions) {
  actions = userActions;

  graph = createGraph(byId('graph'), {
    onSelect: actions.selectTable,
    onOpen: actions.openTable,
    onConnect: actions.connectForeignKey,
    onEdge: actions.selectEdge,
    onCount: actions.configureCount,
    onZoom: showZoom
  });

  return graph;
}

export function render() {
  const restoreFocus = captureFocus();

  renderTables();
  renderEditor();
  graph.render(state.plan, { active: state.active, edge: state.edge });
  updateSummary();

  restoreFocus();
}

export function renderTables() {
  renderTableList(byId('tables'), state.plan, {
    active: state.active,
    query: byId('table-search').value,
    selectedOnly: byId('selected-only').checked,
    onSelect: actions.selectTable,
    onOpen: id => {
      actions.openTable(id);
      graph.focus(id);
    }
  });
}

function renderEditor() {
  renderTableEditor(byId('configuration'), state.plan, state.active, state.edge, {
    onChange: updateSummary,
    onEdge: actions.selectEdge,
    onRemove: actions.removeRelationship,
    onKind: actions.changeKind
  });
}

export function updateSummary() {
  const tables = selectedTables(state.plan);
  const bounds = totalBounds(tables);
  const canRun = !state.running && tables.length > 0 && !!byId('database').value;

  byId('run-summary').textContent =
    `${formatBounds(bounds)} ${plural(bounds.max, 'row')} · ${tables.length} ${plural(tables.length, 'table')}`;
  byId('selected-count').textContent = `${tables.length} / ${state.plan.entities.length}`;

  for (const action of document.querySelectorAll('.run-action')) action.classList.toggle('inactive', !canRun);
  byId('start').disabled = !canRun;
  byId('empty').disabled = !canRun;
  byId('empty-first').disabled = !canRun;

  graph.refresh();
  updateTablePreview(state.plan, state.active);
}

function totalBounds(tables) {
  return tables
    .map(([id]) => rowBounds(state.plan, id))
    .reduce((sum, bounds) => ({ min: sum.min + bounds.min, max: sum.max + bounds.max }), { min: 0, max: 0 });
}

const plural = (count, word) => `${word}${count === 1 ? '' : 's'}`;

export function resetGraphView() {
  graph.resetView();
}

/** Shows the error in the page banner, no error clears it */
export function showError(error) {
  renderError(byId('error'), error?.message, error?.stackTrace);
}

function showZoom(zoom) {
  byId('zoom-level').textContent = `${Math.round(zoom * 100)}%`;
  byId('zoom-out').disabled = zoom <= Zoom.Min;
  byId('zoom-in').disabled = zoom >= Zoom.Max;
}
