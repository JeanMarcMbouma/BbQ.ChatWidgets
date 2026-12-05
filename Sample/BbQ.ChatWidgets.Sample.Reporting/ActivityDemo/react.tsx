import React, { useState } from "react";
import { createRoot } from "react-dom/client";
import { ReportingWorkspace, ReportingClient } from "@bbq-chat/widgets-react";

const client = new ReportingClient({ fetch: (url, options) => {
  const headers = new Headers(options?.headers);
  headers.set("X-Demo-Account", "demo");
  return fetch(url, { ...options, headers });
} });

function Orders() {
  const [enabled, setEnabled] = useState(true);
  const [selection, setSelection] = useState("");
  return <><label><input type="checkbox" checked={enabled} onChange={e => setEnabled(e.target.checked)} /> Live order activity</label>
    <ReportingWorkspace client={client} initialPresetId="local-orders" activityInterval={enabled ? 2000 : undefined}
      onReportingAction={({ payload }) => {
        if (payload.kind === "activate" && "rowKey" in payload) setSelection("Order " + payload.rowKey);
        if (payload.kind === "select" && payload.row) setSelection("Status " + payload.row.label);
      }} />
    {selection && <output aria-label="Selected result">{selection}</output>}</>;
}
createRoot(document.getElementById("orders")!).render(<Orders />);
