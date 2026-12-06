import React, { useState } from "react";
import { createRoot } from "react-dom/client";
import { ReportingWorkspace, ReportingClient } from "@bbq-chat/widgets-react";

const client = new ReportingClient({ fetch: (url, options) => {
  const headers = new Headers(options?.headers);
  headers.set("X-Demo-Account", "demo");
  return fetch(url, { ...options, headers });
} });

const display = new URLSearchParams(location.search).get("display");
const embedded = new URLSearchParams(location.search).has("fulfillment");
if (embedded) document.body.classList.add("fulfillment");
function Orders() {
  const [enabled, setEnabled] = useState(true);
  const [selection, setSelection] = useState("");
  const [activity, setActivity] = useState(display === "operator");
  const [diagnostics, setDiagnostics] = useState(false);
  const [controls, setControls] = useState(display !== "wallboard");
  return <>{embedded ? <><header className="ops-header"><strong>Northline Operations</strong><span>Distribution / Fulfillment</span></header>
    <h1 className="ops-title">Dispatch desk</h1>
    <details className="ops-options" hidden={display === "wallboard"}><summary>Display settings</summary>
      <label><input type="checkbox" checked={activity} onChange={e => setActivity(e.target.checked)} /> Show activity</label>
      <label><input type="checkbox" checked={diagnostics} onChange={e => setDiagnostics(e.target.checked)} /> Show diagnostics</label>
      <label><input type="checkbox" checked={controls} onChange={e => setControls(e.target.checked)} /> Interactive controls</label>
      <label><input type="checkbox" checked={enabled} onChange={e => setEnabled(e.target.checked)} /> Live refresh</label>
    </details></> : <label><input type="checkbox" checked={enabled} onChange={e => setEnabled(e.target.checked)} /> Live order activity</label>}
    <ReportingWorkspace client={client} initialPresetId={embedded ? "fulfillment" : "local-orders"} showActivity={!embedded || activity} showDiagnostics={diagnostics} showControls={controls} liveRefresh={enabled} activityInterval={enabled || (embedded && activity) ? 2000 : undefined}
      onReportingAction={({ payload }) => {
        if (payload.kind === "activate" && "rowKey" in payload) setSelection("Order " + payload.rowKey);
        if (payload.kind === "select" && payload.row) setSelection("Status " + payload.row.label);
      }} />
    {selection && <output aria-label="Selected result">{selection}</output>}</>;
}
createRoot(document.getElementById("orders")!).render(<Orders />);
