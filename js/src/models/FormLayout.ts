import type { FormField } from './ChatWidget';

export type FormPriority = 'primary' | 'supporting' | 'detail';

export interface FormFieldAction { name: string; label: string }
export interface FormKeyValueRow { label: string; value: string }

/** Ordered, presentation-only placement of existing form fields and text. */
export interface FormLayoutBlock {
  kind: 'inline' | 'stack' | 'keyValue';
  field?: string | null;
  action?: FormFieldAction | null;
  rows?: FormKeyValueRow[] | null;
  priority?: FormPriority | null;
}

export type ResolvedFormLayoutBlock =
  | { kind: 'inline' | 'stack'; field: FormField; action?: FormFieldAction; priority?: FormPriority }
  | { kind: 'keyValue'; rows: FormKeyValueRow[]; priority?: FormPriority };

const isRecord = (x: unknown): x is Record<string, unknown> =>
  typeof x === 'object' && x !== null && !Array.isArray(x);
const nonBlank = (x: unknown): x is string => typeof x === 'string' && x.trim().length > 0;

/** Resolve references once, or show the original fields safely if layout is absent/invalid. */
export function resolveFormLayout(
  fields: readonly FormField[],
  layout: unknown,
  formAction: string | null | undefined,
): ResolvedFormLayoutBlock[] {
  const fallback = (): ResolvedFormLayoutBlock[] => fields.map(field => ({kind: 'stack', field}));
  if (!Array.isArray(layout) || !layout.length || layout.length > 32) return fallback();
  const byName = new Map(fields.map(field => [field.name, field]));
  if (byName.size !== fields.length) return fallback();
  const used = new Set<string>();
  const blocks: ResolvedFormLayoutBlock[] = [];
  for (const block of layout) {
    if (!isRecord(block) || (block.priority != null &&
      block.priority !== 'primary' && block.priority !== 'supporting' && block.priority !== 'detail')) return fallback();
    const priority = block.priority as FormPriority | undefined;
    if (block.kind === 'keyValue') {
      const rows: unknown = block.rows;
      if (block.field != null || block.action != null || !Array.isArray(rows) || !rows.length || rows.length > 16 ||
        !rows.every(row => isRecord(row) && nonBlank(row.label) && typeof row.value === 'string')) return fallback();
      blocks.push({kind: 'keyValue', rows, priority: priority ?? undefined});
      continue;
    }
    if ((block.kind !== 'inline' && block.kind !== 'stack') || !nonBlank(block.field) ||
      block.rows != null || used.has(block.field)) return fallback();
    const field = byName.get(block.field);
    if (!field) return fallback();
    used.add(block.field);
    let action: FormFieldAction | undefined;
    if (block.action != null) {
      const a = block.action;
      if (!isRecord(a) || !nonBlank(a.name) || !nonBlank(a.label) || a.name === formAction ||
        field.type !== 'input' ||
        String(field.inputType ?? '').toLowerCase() === 'password') return fallback();
      action = {name: a.name, label: a.label};
    }
    blocks.push({kind: block.kind, field, action, priority: priority ?? undefined});
  }
  return used.size === fields.length ? blocks : fallback();
}
