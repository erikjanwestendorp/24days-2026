/**
 * Polls the live refresh endpoint (GET /api/fleet/vehicles) while the tab is visible, and reports new data.
 * - Every `intervalInMs` (default 60 s), only when the page is visible.
 * - When the tab becomes visible again after a while, it fetches right away.
 * - Errors are logged and the next poll simply tries again.
 * - 401/403 (the member's session ended, or the account lost access): polling stops and `onAccessLost` is called.
 */
import { parseFleetData, type FleetData } from '../fleet-data.ts';

interface LiveRefreshOptions {
  endpoint: string;
  onData: (data: FleetData) => void;
  onAccessLost?: () => void;
  intervalInMs?: number;
  timeoutInMs?: number;
}

export function startLiveRefresh({ endpoint, onData, onAccessLost, intervalInMs = 60_000, timeoutInMs = 15_000 }: LiveRefreshOptions): () => void {
  let timer: number | undefined;
  let lastFetch = Date.now(); // the page itself was just rendered with fresh data
  let busy = false;
  let stopped = false;

  const stop = () => {
    stopped = true;
    window.clearInterval(timer);
    document.removeEventListener('visibilitychange', onVisibilityChange);
  };

  const poll = async () => {
    if (stopped || busy || document.visibilityState !== 'visible') {
      return;
    }

    busy = true;
    lastFetch = Date.now();
    try {
      const response = await fetch(endpoint, {
        headers: { Accept: 'application/json' },
        credentials: 'same-origin',
        signal: AbortSignal.timeout(timeoutInMs),
      });
      if (response.status === 401 || response.status === 403) {
        stop();
        onAccessLost?.();
        return;
      }
      if (!response.ok) {
        throw new Error(`HTTP ${response.status}`);
      }

      const data = parseFleetData(await response.text());
      if (data) {
        onData(data);
      }
    } catch (error) {
      console.warn('[Fleet] Live refresh failed; trying again on the next poll', error);
    } finally {
      busy = false;
    }
  };

  const schedule = () => {
    window.clearInterval(timer);
    timer = window.setInterval(poll, intervalInMs);
  };

  const onVisibilityChange = () => {
    if (document.visibilityState === 'visible' && Date.now() - lastFetch >= intervalInMs) {
      void poll();
      schedule();
    }
  };

  document.addEventListener('visibilitychange', onVisibilityChange);
  schedule();

  return stop;
}
