# Lay out a form

An optional FormWidget `layout` places the existing fields. When you omit it, the renderer keeps the original form. The fields and the submit/cancel footer still define the form behaviour.

| Block | Purpose |
| --- | --- |
| `inline` | Show a field beside its independent action, stacking on narrow cards. |
| `stack` | Put the independent action below its field at every size. |
| `keyValue` | Align display-only key and value rows in one shared grid. On narrow cards each value follows its own key. |

See the [shared invoice fixture](../../test-fixtures/invoice-form-layout.json) and the React sample playground's **Look up an invoice** example. The fixture renders in React, Angular, Blazor and vanilla JavaScript.

## Validation and rendering

- Reference every existing field exactly once; do not duplicate, hide, or invent fields. Use ordered blocks to express reading order. No absolute positioning, custom CSS, or pixel measurements are part of the contract.
- Use `primary`, `supporting`, or `detail` as optional emphasis metadata. It never changes tab order, logic, permissions, or content visibility.
- Keep subtitle, context, IDs, and amounts as text where exact formatting matters. For example use `"01"`, not the number `1`.
- Field actions are available for ordinary `input` fields, not passwords or files. A field action is a normal registered application action whose client payload contains **only** the named field's current value. It never submits the form. The server-side handler must still validate the input and authorize every request; a widget layout is not an access-control mechanism.
- Keep non-optional layout-driven actions out of payloads to older clients that do not render the layout. If a client fails to resolve the layout, it keeps the original fields and omits the side action rather than guessing.
- The widget catalogue exposes the schema to `emit_widgets`; strict providers may require null for unused optional properties.

## Give agents a recipe instead of a full layout

Start with one named recipe in your host, for example `invoice.lookup`. Tell the agent when to select it and what arguments are required. The host maps that identifier to a fixed form factory with the layout above. Resolve any real invoice record only after authorization, and use the application's verified values for the label/value rows. Do not let the agent supply customer names or invoice status as facts.

For an already-known user intent, call the same factory directly without an LLM. Use the normal strict widget emission path for open-ended composition instead of sending the full set of recipe examples in every prompt.
