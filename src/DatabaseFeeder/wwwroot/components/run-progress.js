import { FinishedRunStatuses } from '../constants.js';
import { byId, formatNumber } from './controls.js';

const PERCENT = 100;
const capitalize = text => text[0].toUpperCase() + text.slice(1);

/** Shows the run's progress and returns true once the run has finished. */
export function renderRunProgress(run) {
  byId('progress-area').hidden = false;
  byId('run-status').textContent = capitalize(run.status);
  byId('run-status').className = `badge ${run.status}`;
  byId('progress-label').textContent = `${formatNumber(run.rowsInserted)} / ${formatNumber(run.totalRows)} rows`;
  byId('progress').value = run.totalRows ? Math.min(PERCENT, run.rowsInserted / run.totalRows * PERCENT) : 0;
  byId('run-error').textContent = run.error ?? '';
  byId('run-error').hidden = !run.error;
  return FinishedRunStatuses.includes(run.status);
}
