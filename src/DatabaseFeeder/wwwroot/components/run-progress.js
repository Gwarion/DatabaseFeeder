import { FinishedRunStatuses, RunMode, RunPhase, RunStatus } from '../constants.js';
import { byId, formatNumber } from './controls.js';

const PERCENT = 100;
const capitalize = text => text[0].toUpperCase() + text.slice(1);

/**
 * Shows the run's progress ring and returns true once the run has finished.
 * The ring follows the current phase: rows deleted while emptying, then rows inserted while generating.
 */
export function renderRunProgress(run) {
  const finished = FinishedRunStatuses.includes(run.status);
  const deleting = run.phase === RunPhase.Deleting;
  const done = deleting ? run.rowsDeleted : run.rowsInserted;
  const total = deleting ? run.rowsToDelete : run.totalRows;
  const percent = total
    ? Math.min(PERCENT, Math.round(done / total * PERCENT))
    : run.status === RunStatus.Completed ? PERCENT : 0;

  const area = byId('progress-area');
  area.hidden = false;
  area.className = `run-progress ${run.status}${deleting && !finished ? ' deleting' : ''}`;

  const ring = byId('progress');
  ring.style.setProperty('--progress', percent);
  ring.setAttribute('aria-valuenow', String(percent));
  ring.setAttribute('aria-label', deleting ? 'Rows deleted' : 'Rows inserted');
  byId('progress-percent').textContent = `${percent}%`;

  byId('run-status').textContent = statusText(run, deleting, finished);
  byId('progress-label').textContent = progressText(run, deleting, done, total);

  byId('run-error').textContent = run.error ?? '';
  byId('run-error').hidden = !run.error;

  return finished;
}

function statusText(run, deleting, finished) {
  if (finished || run.status === RunStatus.Queued) return capitalize(run.status);
  if (deleting) return 'Emptying tables';
  return 'Generating';
}

function progressText(run, deleting, done, total) {
  if (!deleting) return `${formatNumber(done)} / ${formatNumber(total)} rows inserted`;

  const table = run.currentTable ? `${run.currentTable} · ` : '';
  const next = run.mode === RunMode.Generate && run.status === RunStatus.Running ? ' · then generate' : '';
  return `${table}${formatNumber(done)} / ${formatNumber(total)} rows deleted${next}`;
}
