import type { ChatTurn } from './ChatTurn';

/** Server-owned snapshot of one active or completed workflow. */
export interface WorkflowStepState {
  id: string;
  title: string;
  stepNumber: number;
  content: string;
  hint?: string | null;
  choices: WorkflowStepChoice[];
  error?: string | null;
  rendererKey?: string | null;
  stepKey?: string | null;
  presentation?: unknown;
}

/** An available action and the field required only for that choice. */
export interface WorkflowStepChoice {
  action: string;
  label: string;
  inputLabel?: string | null;
}

/** Apply server updates without adding redundant copies of earlier steps. */
export function mergeWorkflowSteps(
  current: WorkflowStepState[],
  updates: WorkflowStepState[]
): WorkflowStepState[] {
  const steps = new Map(current.map((step) => [step.id, step]));
  for (const step of updates) steps.set(step.id, step);
  return [...steps.values()];
}

/** Submit one choice and return the server's updated step. */
export async function submitWorkflowChoice(
  threadId: string,
  action: string,
  payload: Record<string, string>,
  signal?: AbortSignal,
  endpoint = '/api/chat/action'
): Promise<ChatTurn> {
  const response = await fetch(endpoint, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ threadId, action, payload }),
    signal,
  });
  if (!response.ok) throw new Error(`HTTP ${response.status}`);
  return response.json();
}
