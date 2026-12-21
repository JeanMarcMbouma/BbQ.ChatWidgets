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
  preview?: WorkflowPreview | null;
}

/** An available action and the field required only for that choice. */
export interface WorkflowStepChoice {
  action: string;
  label: string;
  /** This action needs a trusted human approval channel. */
  requiresApproval?: boolean;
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

/** Reachable future steps, with no live actions or user answers. */
export interface WorkflowPreview {
  nodes: WorkflowPreviewNode[];
  outcomes: {
    destination: number;
    pathCount: string;
    shortest: number[];
    fewestInputs: number[];
  }[];
}

export interface WorkflowPreviewNode {
  content: string;
  hint?: string | null;
  choices: { label: string; next: number; inputLabel?: string | null }[];
}

/** Follow local choice ordinals. No interaction with the live workflow or network. */
export function traceWorkflowRoute(preview: WorkflowPreview, path: readonly number[]) {
  const { nodes } = preview;
  if (
    !Array.isArray(nodes) ||
    !nodes.length ||
    nodes.length > 32 ||
    !Array.isArray(path) ||
    path.length >= nodes.length
  ) {
    throw new RangeError('Invalid workflow preview or path length.');
  }
  let index = 0;
  const steps = [];
  for (const ordinal of path) {
    const node = nodes[index];
    const choice = node.choices[ordinal];
    if (
      !Number.isInteger(ordinal) ||
      !choice ||
      !Number.isInteger(choice.next) ||
      choice.next <= index ||
      choice.next >= nodes.length
    ) {
      throw new RangeError('Invalid workflow preview choice.');
    }
    steps.push({ node, choice });
    index = choice.next;
  }
  return {
    steps,
    index,
    current: nodes[index],
    inputs: steps.filter((step) => step.choice.inputLabel).length,
  };
}
