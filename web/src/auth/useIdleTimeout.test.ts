import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useIdleTimeout } from "./useIdleTimeout";

describe("idle timeout (FR-04)", () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  it("warns at 14 minutes and signs out at 15", () => {
    const onTimeout = vi.fn();
    const { result } = renderHook(() => useIdleTimeout(onTimeout));

    act(() => vi.advanceTimersByTime(14 * 60_000));
    expect(result.current.warning).toBe(true);
    expect(onTimeout).not.toHaveBeenCalled();

    act(() => vi.advanceTimersByTime(60_000));
    expect(onTimeout).toHaveBeenCalledOnce();
  });

  it("activity before the warning restarts the timer", () => {
    const onTimeout = vi.fn();
    renderHook(() => useIdleTimeout(onTimeout));

    act(() => vi.advanceTimersByTime(10 * 60_000));
    act(() => window.dispatchEvent(new Event("keydown")));
    act(() => vi.advanceTimersByTime(10 * 60_000));

    expect(onTimeout).not.toHaveBeenCalled();
  });

  it("'Stay signed in' clears the warning and restarts the timer", () => {
    const onTimeout = vi.fn();
    const { result } = renderHook(() => useIdleTimeout(onTimeout));

    act(() => vi.advanceTimersByTime(14 * 60_000));
    act(() => result.current.stayActive());

    expect(result.current.warning).toBe(false);
    act(() => vi.advanceTimersByTime(2 * 60_000));
    expect(onTimeout).not.toHaveBeenCalled();
  });
});
