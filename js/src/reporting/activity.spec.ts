import { afterEach, describe, expect, it, vi } from 'vitest';
import { watchReportingActivity, type ReportingActivityBatch } from './activity';

const event = (id: string, dataset = 'orders') => ({ id, dataset, recordId: id, timestamp: '2026-12-05T12:00:00Z', label: id });
const batch = (cursor: string, ids: string[], reset = false): ReportingActivityBatch =>
  ({ cursor, reset, events: ids.map(id => event(id)) });

describe('scoped activity polling', () => {
  afterEach(() => vi.useRealTimers());
  it('coalesces a burst behind a pending refresh and deduplicates replay and reset windows', async () => {
    vi.useFakeTimers();
    const read = vi.fn().mockResolvedValueOnce(batch('c1', ['1']))
      .mockResolvedValueOnce(batch('c2', ['1', '2', '3'])).mockResolvedValueOnce(batch('c3', ['8'], true));
    let release!: (ok: boolean) => void;
    const invalidate = vi.fn().mockImplementationOnce(() => new Promise(resolve => { release = resolve; })).mockResolvedValue(true);
    const show = vi.fn();
    const stop = watchReportingActivity(read, show, invalidate);
    await vi.advanceTimersByTimeAsync(10000);
    expect(read).toHaveBeenCalledTimes(1);
    release(true);
    await vi.advanceTimersByTimeAsync(2000);
    expect(read.mock.calls[1][0]).toBe('c1');
    expect(show.mock.lastCall?.[0].map((e: { id: string }) => e.id)).toEqual(['1', '2', '3']);
    expect(invalidate.mock.calls[1][0]).toEqual(new Set(['orders']));
    await vi.advanceTimersByTimeAsync(2000);
    expect(show.mock.lastCall?.[0].map((e: { id: string }) => e.id)).toEqual(['8']);
    expect(invalidate.mock.calls[2][0]).toBeNull();
    stop();
  });

  it('retries the same cursor after disconnect and suppresses a late completion after disposal', async () => {
    vi.useFakeTimers();
    let complete!: (result: ReportingActivityBatch) => void;
    const read = vi.fn().mockResolvedValueOnce(batch('saved', [])).mockRejectedValueOnce(new Error('offline'))
      .mockImplementationOnce(() => new Promise(resolve => { complete = resolve; }));
    const show = vi.fn();
    const stop = watchReportingActivity(read, show, async () => true);
    await vi.advanceTimersByTimeAsync(2000);
    expect(show.mock.lastCall?.[1]).toBe('Disconnected');
    await vi.advanceTimersByTimeAsync(4000);
    expect(read.mock.calls[2][0]).toBe('saved');
    stop();
    expect(read.mock.calls[2][1].aborted).toBe(true);
    complete(batch('late', ['10']));
    await vi.advanceTimersByTimeAsync(10000);
    expect(show.mock.lastCall?.[1]).toBe('Disconnected');
    expect(read).toHaveBeenCalledTimes(3);
  });
});
