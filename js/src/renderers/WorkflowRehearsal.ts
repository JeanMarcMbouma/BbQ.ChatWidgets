import {
  traceWorkflowRoute,
  type WorkflowPreview,
  type WorkflowStepState,
} from '../models/WorkflowStepState';

export const rehearsalStyles = `
  .rehearsal { overflow-wrap:anywhere; line-height:1.45; }
  section:has(.preview-toggle) { padding:clamp(.9rem,3vw,1.55rem); }
  section:has(.preview-toggle) header { justify-content:space-between; padding-bottom:.85rem;
    border-bottom:1px solid var(--color-border-light,#a5aaa8); }
  section:has(.preview-toggle) h2 { font-size:1.15rem; overflow-wrap:anywhere; }
  section:has(.preview-toggle) label:has(input[type=radio]) { padding:.65rem .5rem;
    border-radius:.45rem; border:1px solid var(--color-border-light,#a5aaa8); cursor:pointer; }
  section:has(.preview-toggle) input { accent-color:var(--color-accent,#28634c); }
  .rehearsal article small { margin-top:.2rem; }
  .rehearsal article p { font-weight:600; }
  .rehearsal article ol { border-inline-start:2px solid var(--color-border-light,#a5aaa8); padding-inline-start:1.8rem; }
  .rehearsal article { background:color-mix(in srgb,currentColor 2%,transparent); }
  .rehearsal .fork:not(:empty) { margin-top:.95rem; }
  .rehearsal .fork button { background:var(--color-bg-secondary, transparent); }
  .rehearsal .fork button:hover { border-color:var(--color-accent,#28634c); }
  .rehearsal .actions button:first-child { background:var(--color-accent,#28634c);
    border-color:transparent; color:var(--color-button-text,white); }
  .rehearsal h3:focus { outline:none; }
  .rehearsal :focus-visible, .preview-toggle:focus-visible { outline:2px solid currentColor; outline-offset:2px; }
  .rehearsal details { margin-top:.8rem; border-top:1px solid var(--color-border-light,#a5aaa8); }
  .rehearsal button, .preview-toggle { min-height: 2.75rem; max-width:100%; overflow-wrap:anywhere;
    border-color:var(--color-border-light, #a5aaa8); text-align:start; }
  .preview-toggle { font-weight:600; margin-top:.65rem; }
  .rehearsal :is(button,summary):hover, .preview-toggle:hover { background:color-mix(in srgb, currentColor 7%, transparent); }
  .rehearsal h3 { font-size:1rem; margin:.5rem 0; }
  .rehearsal .routes { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,14rem),1fr)); gap:.75rem; }
  .rehearsal article { border:1px solid var(--color-border-light,#a5aaa8); padding:.85rem; border-radius:.65rem; min-width:0; }
  .rehearsal article:last-child { border-top:3px solid var(--color-accent,#28634c); }
  .rehearsal article:first-child:not(:last-child) { border-top:3px solid #aa7bcc; }
  .rehearsal small { display:block; font-size:.84em; }
  .rehearsal ol { margin:.75rem 0; padding-inline-start:1.35rem; }
  .rehearsal li { padding:.25rem; }
  .rehearsal li::marker { font-weight:600; }
  .rehearsal summary { cursor:pointer; padding:.75rem 0; font-weight:600; }
  .rehearsal .outcome { padding:.75rem 0; border-top:1px solid var(--color-border-light,#a5aaa8); }
  .rehearsal .outcome button { margin:.4rem .4rem 0 0; }
  .rehearsal .fork { display:grid; gap:.5rem; }
  .rehearsal .fork button { font-weight:600; }
  .rehearsal .fork small { font-weight:400; }
`;

// Ignore a mismatched or malformed optional preview. Never replace working live controls with it.
function matches(step: WorkflowStepState, preview: WorkflowPreview) {
  try {
    const { nodes, outcomes } = preview;
    if (!Array.isArray(nodes) || nodes.length < 2 || nodes.length > 32) return false;
    const root = nodes[0];
    if (
      !step.choices.length ||
      root.content !== step.content ||
      (root.hint ?? null) !== (step.hint ?? null) ||
      root.choices.length > 8 ||
      root.choices.length !== step.choices.length ||
      !root.choices.every(
        (c, i) =>
          c.label === step.choices[i].label &&
          (c.inputLabel ?? null) === (step.choices[i].inputLabel ?? null)
      )
    )
      return false;
    if (!Array.isArray(outcomes) || !outcomes.length || outcomes.length >= nodes.length)
      return false;
    const terminals = new Set<number>();
    for (const [i, node] of nodes.entries()) {
      if (
        typeof node.content !== 'string' ||
        (node.hint != null && typeof node.hint !== 'string') ||
        !Array.isArray(node.choices) ||
        node.choices.length > 8
      )
        return false;
      if (!node.choices.length) terminals.add(i);
      for (const c of node.choices) {
        if (
          typeof c.label !== 'string' ||
          (c.inputLabel != null && typeof c.inputLabel !== 'string') ||
          !Number.isInteger(c.next) ||
          c.next <= i ||
          c.next >= nodes.length
        )
          return false;
      }
    }
    return (
      outcomes.every(
        (o) =>
          terminals.delete(o.destination) &&
          /^[1-9]\d*$/.test(o.pathCount) &&
          [o.shortest, o.fewestInputs].every(
            (path) => traceWorkflowRoute(preview, path).index === o.destination
          )
      ) && !terminals.size
    );
  } catch {
    return false;
  }
}

/** Deliberately receives no submit callback. The live form stays mounted while hidden. */
export function attachRehearsal(
  panel: HTMLElement,
  live: HTMLElement,
  step: WorkflowStepState,
  start = false
) {
  const preview = step.preview;
  if (!preview || !matches(step, preview)) return;
  const { nodes, outcomes } = preview;
  const doc = panel.ownerDocument;
  function make<K extends keyof HTMLElementTagNameMap>(tag: K, text?: string) {
    const el = doc.createElement(tag);
    if (text) el.textContent = text;
    return el;
  }
  function button(label: string, run: () => void) {
    const el = make('button', label);
    el.type = 'button';
    el.addEventListener('click', run);
    return el;
  }
  const count = (n: number | string, word: string) => `${n} ${word}${String(n) === '1' ? '' : 's'}`;
  const trace = (path: number[]) => traceWorkflowRoute(preview, path);
  type Route = ReturnType<typeof trace>;
  const area = make('div');
  area.className = 'rehearsal';
  area.hidden = true;
  let pinned: Route | undefined;
  const label = 'Rehearse choices · ' + count(preview.outcomes.length, 'outcome');
  const toggle = button(label, toggleMode);
  function toggleMode() {
    area.hidden = !area.hidden;
    live.hidden = !area.hidden;
    toggle.setAttribute('aria-expanded', String(!area.hidden));
    toggle.textContent = area.hidden ? label : 'Return to live step';
    if (!area.hidden) show([]);
    else {
      pinned = undefined;
      area.replaceChildren();
      toggle.focus();
    }
  }
  toggle.className = 'preview-toggle';
  toggle.setAttribute('aria-expanded', 'false');
  panel.append(toggle, area);
  if (start && !step.error) toggleMode();

  function card(route: Route, title: string) {
    const article = make('article');
    article.append(
      make('strong', title),
      make(
        'small',
        count(route.steps.length, 'choice') + ' · ' + count(route.inputs, 'required answer')
      )
    );
    const list = make('ol');
    for (const { node, choice } of route.steps) {
      const item = make('li');
      item.append(make('small', node.content), make('strong', choice.label));
      if (node.hint) item.append(make('small', node.hint));
      if (choice.inputLabel) item.append(make('small', 'Requires ' + choice.inputLabel));
      list.append(item);
    }
    if (route.steps.length) article.append(list);
    article.append(make('p', route.current.content));
    if (route.current.hint) article.append(make('small', route.current.hint));
    return article;
  }

  function difference(delta: number, unit: string) {
    return delta === 0 ? '' : count(Math.abs(delta), (delta > 0 ? 'more ' : 'fewer ') + unit);
  }

  function show(path: number[]) {
    const route = trace(path);
    const done = !route.current.choices.length;
    const heading = make('h3', done ? 'Rehearsal · Possible outcome' : 'Rehearsal · Try a choice');
    heading.tabIndex = -1;
    const routes = make('div');
    routes.className = 'routes';
    if (pinned) routes.append(card(pinned, 'Pinned route'));
    const current = card(route, pinned ? 'Comparison' : 'Current route');
    routes.append(current);
    const fork = make('div');
    fork.className = 'fork';
    route.current.choices.forEach((c, i) => {
      const next = button(c.label, () => show([...path, i]));
      if (c.inputLabel) next.append(make('small', 'Requires ' + c.inputLabel));
      fork.append(next);
    });
    current.append(fork);
    area.replaceChildren(
      heading,
      make('p', 'Preview only. No answers are collected or actions submitted.'),
      routes
    );
    if (pinned && done) {
      area.append(
        make(
          'p',
          pinned.index === route.index
            ? 'Both routes reach the same outcome.'
            : 'These routes reach different outcomes.'
        )
      );
      const changes = [
        difference(route.steps.length - pinned.steps.length, 'choice'),
        difference(route.inputs - pinned.inputs, 'required answer'),
      ].filter(Boolean);
      if (changes.length) area.append(make('strong', changes.join(' · ')));
    }
    const actions = make('div');
    actions.className = 'actions';
    if (done)
      actions.append(
        button(pinned ? 'Replace pin' : 'Pin and compare', () => {
          pinned = route;
          show([]);
        })
      );
    if (path.length) actions.append(button('Back one choice', () => show(path.slice(0, -1))));
    if (path.length > 1) actions.append(button('Start over', () => show([])));
    if (pinned)
      actions.append(
        button('Unpin', () => {
          pinned = undefined;
          show(path);
        })
      );
    area.append(actions);
    const details = make('details');
    details.append(make('summary', 'Find a route by outcome'));
    for (const outcome of outcomes) {
      const row = make('div');
      row.className = 'outcome';
      row.append(
        make('strong', nodes[outcome.destination].content),
        make('small', count(outcome.pathCount, 'route'))
      );
      const shortcut = (name: string, target: number[]) => {
        const result = trace(target);
        row.append(
          button(
            name + ' · ' + count(target.length, 'choice') + ' · ' + count(result.inputs, 'answer'),
            () => show(target)
          )
        );
      };
      shortcut('Shortest', outcome.shortest);
      if (outcome.shortest.length !== outcome.fewestInputs.length)
        shortcut('Fewest inputs', outcome.fewestInputs);
      details.append(row);
    }
    area.append(details);
    heading.focus();
  }
}
