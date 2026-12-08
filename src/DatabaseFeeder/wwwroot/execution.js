/**
 * Generate, Empty and Cancel: starts a run with the request built for that mode,
 * then polls the server and shows its progress until it finishes.
 */
import { get, post } from './core/api.js';
import { ApiPath, POLL_INTERVAL_MS, RunMode } from './core/constants.js';
import { byId } from './components/controls.js';
import { renderRunProgress } from './components/run-progress.js';

export function bindExecution(getRequest, setRunning, showError) {
  async function pollRun() {
    try {
      const run = await get(ApiPath.Run);
      showError();

      if (renderRunProgress(run)) {
        setRunning(false);
        return;
      }
    } catch (error) {
      showError(`${error.message} Retrying; the run may still be active.`);
    }

    window.setTimeout(pollRun, POLL_INTERVAL_MS);
  }

  async function startRun(mode) {
    showError();

    try {
      setRunning(true);

      renderRunProgress(await post(ApiPath.Run, getRequest(mode)));
      pollRun();
    } catch (error) {
      showError(error.message);
      setRunning(false);
    }
  }

  byId('start').addEventListener('click', () => startRun(RunMode.Generate));

  byId('empty').addEventListener('click', () => startRun(RunMode.Empty));

  byId('cancel').addEventListener('click', async () => {
    byId('cancel').disabled = true;

    try {
      await post(ApiPath.CancelRun);
    } catch (error) {
      showError(error.message);
      byId('cancel').disabled = false;
    }
  });
}
