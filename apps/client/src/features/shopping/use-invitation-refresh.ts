import { useEffect } from 'react';

const refreshIntervalMs = 1000;
const refreshAttempts = 10;

export function useInvitationRefresh(
  waiting: boolean,
  refresh: () => Promise<void>,
) {
  useEffect(() => {
    if (!waiting) return;
    let active = true;
    let attempts = 0;
    let timeout = window.setTimeout(check, refreshIntervalMs);

    async function check() {
      await refresh();
      attempts += 1;
      if (active && attempts < refreshAttempts) {
        timeout = window.setTimeout(check, refreshIntervalMs);
      }
    }

    return () => {
      active = false;
      window.clearTimeout(timeout);
    };
  }, [refresh, waiting]);
}
