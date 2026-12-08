import { get, post } from './api.js';
import { ApiPath, POLL_INTERVAL_MS, RunMode } from './constants.js';
import { byId } from './components/controls.js';
import { renderRunProgress } from './components/run-progress.js';

/** getRequest(mode) builds the run request; Generate and Empty share the same progress ring and Cancel button. */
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
