# Widget types

Widget objects use a flat JSON contract. For example, a registered `confirm_order` action can appear on this button in the `widgets` array.

```json
{"type":"button","label":"Confirm order","action":"confirm_order"}
```

| Widget type | Fields used by the renderer |
| --- | --- |
| `button` | `label` and `action` |
| `card` | `label`, `action`, `title`, optional `description` and `imageUrl` |
| `form` | `title`, `action`, `fields`, `actions` |
| `progressbar` | `label`, `action`, numeric `value` and `max` |
| `image`, `imagecollection` | `imageUrl` for a single image or an `images` array for a collection |
| `themeswitcher` | `label`, `action`, `themes` |
| `workflow` | `action` set to `start_workflow`, a `label` and a `steps` array |

## Collect input with a form

Place named field definitions in the form's `fields` array. Common field types include `input`, `textarea`, `dropdown`, `multiselect`, `slider`, `toggle`, `datepicker` and `fileupload`. Supply options as a JSON array for choice fields. Each submitted value is keyed by the field name.

```json
{
  "type": "form", "title": "Feedback", "action": "submit_feedback",
  "fields": [
    {"type":"dropdown","name":"rating","label":"Rating","options":["good","poor"],"required":true},
    {"type":"textarea","name":"comments","label":"Comments","required":false}
  ],
  "actions": [{"type":"submit","label":"Send feedback"},{"type":"cancel","label":"Cancel"}]
}
```

The default generation mode emits complete widget states through `emit_widgets`. The application registers domain action IDs such as `submit_feedback`. [Widget gallery](GALLERY.md) · [Typed handler example](../guides/CUSTOM_ACTION_HANDLERS.md) · [Workflow graph](../guides/DECISION_WORKFLOWS.md)
