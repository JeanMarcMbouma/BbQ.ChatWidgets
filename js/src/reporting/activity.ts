import { ReportingWidget } from '../models/ChatWidget';

export interface ReportingActivity {
  id: string;
  dataset: string;
  recordId: string;
  timestamp: string;
  label: string;
}
export interface ReportingActivityBatch { cursor: string; reset: boolean; events: ReportingActivity[] }
export type ActivityStatus = 'Connecting' | 'Live' | 'Disconnected' | 'Recovered';

export function reportingActivityTimeline(events: ReportingActivity[]): ReportingWidget {
  return new ReportingWidget('Order activity', 'order-activity', 'timeline', {
    rows: events.map(event => ({ label: event.label, date: event.timestamp, eventId: event.id, recordId: event.recordId })),
  });
}

/** One outstanding poll and refresh per subscription. A slow refresh applies backpressure to replay. */
export function watchReportingActivity(
  read: (cursor: string | undefined, signal: AbortSignal) => Promise<ReportingActivityBatch>,
  show: (events: ReportingActivity[], status: ActivityStatus) => void,
  invalidate: (datasets: ReadonlySet<string> | null, signal: AbortSignal) => Promise<boolean>,
  interval = 2000,
): () => void {
  const owner = new AbortController();
  const period = Number.isFinite(interval) ? Math.max(250, interval) : 2000;
  let events: ReportingActivity[] = [];
  let cursor: string | undefined;
  let failures = 0;
  let dirty = new Set<string>();
  let reset = true;
  let timer: ReturnType<typeof setTimeout>;
  async function poll() {
    let delay = period;
    try {
      const batch = await read(cursor, owner.signal);
      if (owner.signal.aborted) return;
      if (batch.reset) { events = []; reset = true; }
      const merged = new Map(events.map(event => [event.id, event]));
      for (const event of batch.events) {
        merged.set(event.id, event);
        if (dirty.size < 100) dirty.add(event.dataset);
        else reset = true;
      }
      if (batch.events.length || batch.reset) events = [...merged.values()].slice(-100);
      cursor = batch.cursor;
      show(events, failures ? 'Recovered' : 'Live');
      failures = 0;
      if ((reset || dirty.size) && await invalidate(reset ? null : dirty, owner.signal)) {
        reset = false;
        dirty = new Set();
      }
    } catch (error) {
      if (owner.signal.aborted) return;
      const status = (error as { status?: number }).status;
      if (status === 401 || status === 403 || status === 400) {
        events = []; cursor = undefined; dirty.clear(); reset = true;
      }
      show(events, 'Disconnected');
      failures++;
      delay = Math.min(30000, period * 2 ** Math.min(failures, 5)) * (0.8 + Math.random() * 0.2);
    } finally {
      if (!owner.signal.aborted) timer = setTimeout(() => void poll(), delay);
    }
  }
  show([], 'Connecting');
  void poll();
  return () => { owner.abort(); clearTimeout(timer); };
}
