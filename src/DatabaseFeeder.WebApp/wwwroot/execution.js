import { request } from './api.js';
import { byId } from './components/controls.js';
import { renderRunProgress } from './components/run-progress.js';

export function bindExecution(getRequest, setBusy, showError) {
  let runId = null;
  async function pollRun() {
    if (!runId) return;
    try {
      const run = await request(`runs/${encodeURIComponent(runId)}`);
      showError();
      if (renderRunProgress(run)) { runId = null; setBusy(false); return; }
    } catch (error) {
      showError(`${error.message} Retrying progress connection; the run may still be active.`);
    }
    window.setTimeout(pollRun, 1000);
  }
  byId('start').addEventListener('click', async () => {
    showError();
    try {
      const payload = getRequest();
      setBusy(true);
      const run = await request('runs', payload);
      runId = run.id;
      renderRunProgress(run);
      pollRun();
    } catch (error) { showError(error.message); setBusy(false); }
  });
  byId('cancel').addEventListener('click', async () => {
    if (!runId) return;
    byId('cancel').disabled = true;
    try { await request(`runs/${encodeURIComponent(runId)}/cancel`, {}); }
    catch (error) { showError(error.message); byId('cancel').disabled = false; }
  });
}
