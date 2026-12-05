// Development-only loopback service for the application-owned HTTP handler recipe.
import { createServer } from 'node:http';
const orders = [
  { tenant: 'north', user: 'demo', day: '2026-11-14', status: 'Open' },
  { tenant: 'north', user: 'colleague', day: '2026-11-14', status: 'Picking' },
  { tenant: 'south', user: 'demo', day: '2026-11-14', status: 'Closed' },
];
createServer(async (req, res) => {
  if (req.method !== 'POST' || req.url !== '/local/order-counts') {
    res.writeHead(404).end();
    return;
  }
  try {
    let body = '';
    for await (const chunk of req) {
      body += chunk;
      if (body.length > 2048) throw new Error('Request too large');
    }
    const { tenant, user, from, to, status, limit } = JSON.parse(body);
    if (!Number.isInteger(limit) || limit < 1 || limit > 101) throw new Error('Invalid limit');
    const counts = new Map();
    for (const order of orders) {
      if (order.tenant === tenant && order.user === user && order.day >= from && order.day <= to &&
          (status == null || status === order.status)) {
        counts.set(order.status, (counts.get(order.status) ?? 0) + 1);
      }
    }
    const rows = [...counts].sort(([a], [b]) => a.localeCompare(b)).slice(0, limit)
      .map(([label, value]) => ({ label, value }));
    res.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify(rows));
  } catch {
    res.writeHead(400).end();
  }
}).listen(5191, '127.0.0.1');
