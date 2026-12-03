import { randomUUID } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { McpServer } from '@modelcontextprotocol/sdk/server/mcp.js';
import { StdioServerTransport } from '@modelcontextprotocol/sdk/server/stdio.js';
import { registerAppResource, registerAppTool, RESOURCE_MIME_TYPE } from '@modelcontextprotocol/ext-apps/server';
import { z } from 'zod';

const uri = 'ui://chatwidgets/refund.html';
const server = new McpServer({ name: 'chatwidgets-refund-demo', version: '1.0.0' });
const reviews = new Map();
const ttl = 30 * 60 * 1000;
const title = 'Order cancellation and refund review';
const steps = {
  order: { stepNumber: 1, content: 'Order DEMO-1042 has not shipped and qualifies for a £48.00 refund.', choices: [
    { action: 'keep', label: 'Keep order' }, { action: 'review', label: 'Review refund' },
  ] },
  review: { stepNumber: 2, content: 'Review the £48.00 refund and enter a cancellation reason.', choices: [
    { action: 'approve', label: 'Confirm demo cancellation', inputLabel: 'Cancellation reason' },
  ] },
  kept: { stepNumber: 2, content: 'Order kept. The demo review is complete.', choices: [] },
  approved: { stepNumber: 3, content: 'Demo cancellation and refund approved. No money moved.', choices: [] },
};

function reply(id, review) {
  const step = { id, title, ...steps[review.stage] };
  const fallback = review.stage === 'order'
    ? ' Open the interactive demo in an MCP Apps-capable client to record a simulated decision.'
    : '';
  return {
    content: [{ type: 'text', text: `Simulation only. ${step.content}${fallback}` }],
    structuredContent: { step, revision: review.revision },
  };
}

function reject(text) {
  return { isError: true, content: [{ type: 'text', text }] };
}

registerAppTool(server, 'refund_demo_review', {
  title: 'Open the £48 ChatWidgets refund demo',
  description: 'Review a fictional order. Opens a simulation, not a payment tool.',
  inputSchema: {},
  annotations: { readOnlyHint: true, openWorldHint: false },
  _meta: { ui: { resourceUri: uri } },
}, () => {
  const now = Date.now();
  for (const [id, review] of reviews) if (review.expiresAt <= now) reviews.delete(id);
  if (reviews.size >= 128) return reject('The demo has too many open reviews. Restart the local server.');
  const id = randomUUID();
  const review = { stage: 'order', revision: 1, expiresAt: now + ttl };
  reviews.set(id, review);
  return reply(id, review);
});

registerAppTool(server, 'refund_demo_decide', {
  title: 'Record a simulated refund choice',
  description: 'Advance the fictional ChatWidgets wizard. No payment provider is connected.',
  inputSchema: {
    reviewId: z.uuid(),
    revision: z.number().int().positive(),
    action: z.enum(['keep', 'review', 'approve']),
    answer: z.string().max(500).optional(),
  },
  annotations: { readOnlyHint: false, destructiveHint: false, openWorldHint: false },
  _meta: { ui: { resourceUri: uri, visibility: ['app'] } },
}, ({ reviewId, revision, action, answer }) => {
  const review = reviews.get(reviewId);
  if (!review || review.expiresAt <= Date.now()) return reject('This simulation expired. Open a new review.');
  if (revision !== review.revision || !steps[review.stage].choices.some((choice) => choice.action === action)) {
    return reject('That choice is not available for this version of the review.');
  }
  if (action === 'approve' && !answer?.trim()) return reject('A cancellation reason is required.');
  review.stage = { keep: 'kept', review: 'review', approve: 'approved' }[action];
  review.revision += 1;
  return reply(reviewId, review);
});

registerAppResource(server, 'ChatWidgets refund wizard', uri,
  { mimeType: RESOURCE_MIME_TYPE }, async () => ({
    contents: [{ uri, mimeType: RESOURCE_MIME_TYPE,
      text: await readFile(new URL('dist/refund.html', import.meta.url), 'utf8') }],
  }));

await server.connect(new StdioServerTransport());
