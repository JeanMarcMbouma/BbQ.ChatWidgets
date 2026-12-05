import assert from 'node:assert/strict';
import { test } from 'node:test';

const origin = process.env.REPORTING_SAMPLE_URL ?? 'http://127.0.0.1:5107';
const query = { dataset: 'orders', metric: 'count', groupBy: 'status', from: '2026-11-01', to: '2026-11-30' };
const page = { query: { ...query, groupBy: 'order' }, offset: 0, limit: 10, sortField: 'label' };
const options = { dataset: 'orders', input: 'status', from: query.from, to: query.to };

async function post(path, body, account = 'demo', status = 200) {
  const response = await fetch(origin + path, { method: 'POST',
    headers: { 'X-Demo-Account': account, 'Content-Type': 'application/json' }, body: JSON.stringify(body) });
  assert.equal(response.status, status, path);
  return response.json();
}
const api = (path, ...args) => post('/api/reporting/' + path, ...args);
const count = rows => rows.reduce((sum, row) => sum + row.value, 0);

test('live queries isolate users and tenants, bound queries and refresh the complete scoped result', async () => {
  const first = await api('page', page);
  const next = await api('page', { ...page, offset: 10 });
  assert.deepEqual((await api('page', page)).rows, first.rows);
  assert.equal(new Set([...first.rows, ...next.rows].map(row => row.key)).size, 20);
  const before = await api('run', query);
  assert.equal(first.total, count(before));
  const others = [];
  for (const [account, label] of [['colleague', 'colleague-north'], ['other', 'demo-south']]) {
    const other = await api('page', page, account);
    const choices = await api('options', options, account);
    assert.deepEqual(choices.map(c => c.value).sort(), ['Open', label]);
    assert.equal((await api('run', query, account)).some(row => row.label === 'demo-north'), false);
    assert.equal((await api('page', { ...page, search: 'demo-north' }, account)).total, 0);
    others.push([account, other.total]);
  }
  await api('run', { ...query, metric: 'unknown' }, 'demo', 400);
  await api('run', { ...query, to: '2030-01-01' }, 'demo', 400);
  await api('page', { ...page, limit: 101 }, 'demo', 400);
  const key = String(await post('/demo/orders', {}));
  const after = await api('page', { ...page, sortField: 'value', descending: true });
  assert.equal(after.rows[0].key, key);
  assert.equal(after.total, first.total + 1);
  assert.equal(count(await api('run', query)), after.total);
  const scoped = await api('page', { ...page, filters: [{ field: 'label', value: 'Open' }], offset: 25 });
  assert.ok(scoped.total > 25 && scoped.rows.every(row => row.row.label === 'Open'));
  for (const [account, total] of others) assert.equal((await api('page', page, account)).total, total);
  assert.deepEqual(await api('run', { ...query, from: '2025-01-01', to: '2025-01-01' }), []);
});
