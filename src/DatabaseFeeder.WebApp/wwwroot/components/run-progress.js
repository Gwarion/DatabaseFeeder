import { byId, formatNumber } from './controls.js';

export function renderRunProgress(run) {
  const status = run.status.toLowerCase();
  byId('progress-area').hidden = false;
  byId('run-status').textContent = status[0].toUpperCase() + status.slice(1);
  byId('run-status').className = `badge ${status}`;
  byId('progress-label').textContent = `${formatNumber(run.rowsInserted)} / ${formatNumber(run.totalRows)} rows`;
  byId('progress').value = run.totalRows ? Math.min(100, run.rowsInserted / run.totalRows * 100) : 0;
  byId('run-error').textContent = run.error || '';
  byId('run-error').hidden = !run.error;
  return ['completed', 'cancelled', 'failed'].includes(status);
}
