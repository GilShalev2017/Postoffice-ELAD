import { useCallback, useEffect, useRef, useState } from "react";

const ACTIVITY_EVENTS = ["mousemove", "mousedown", "keydown", "scroll", "touchstart"] as const;

/**
 * FR-04 / D10: warns after (timeout - warning) of inactivity and calls onTimeout after timeout.
 * Activity while the warning is showing does not reset the timer; only stayActive() does.
 */
export function useIdleTimeout(onTimeout: () => void, timeoutMs = 15 * 60_000, warningMs = 60_000) {
  const [warning, setWarning] = useState(false);
  const warnTimer = useRef<ReturnType<typeof setTimeout>>(undefined);
  const outTimer = useRef<ReturnType<typeof setTimeout>>(undefined);
  const warningRef = useRef(false);
  const onTimeoutRef = useRef(onTimeout);
  onTimeoutRef.current = onTimeout;

  const reset = useCallback(() => {
    clearTimeout(warnTimer.current);
    clearTimeout(outTimer.current);
    warningRef.current = false;
    setWarning(false);
    warnTimer.current = setTimeout(() => {
      warningRef.current = true;
      setWarning(true);
    }, timeoutMs - warningMs);
    outTimer.current = setTimeout(() => onTimeoutRef.current(), timeoutMs);
  }, [timeoutMs, warningMs]);

  useEffect(() => {
    reset();
    const onActivity = () => {
      if (!warningRef.current) reset();
    };
    ACTIVITY_EVENTS.forEach((e) => window.addEventListener(e, onActivity, { passive: true }));
    return () => {
      ACTIVITY_EVENTS.forEach((e) => window.removeEventListener(e, onActivity));
      clearTimeout(warnTimer.current);
      clearTimeout(outTimer.current);
    };
  }, [reset]);

  return { warning, stayActive: reset };
}
