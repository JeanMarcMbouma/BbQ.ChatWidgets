# Changelog

All notable changes to BbQ.ChatWidgets will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/), and package versions follow [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- [Portable interactions preview](docs_src/guides/PORTABLE_INTERACTIONS.md) with SQLite-backed decision state, rehearsal, revision checks, idempotent submissions, human and supervisor gates, history and terminal receipts.
- Optional .NET MCP, AG-UI and A2UI adapters, plus a self-contained MCP Apps view and a text CLI in `@bbq-chat/widgets-mcp`. Agent-facing transports can request a decision. Approval stays in the authenticated host.
- A [damaged-shipment sample](Sample/BbQ.ChatWidgets.Sample.Portable/README.md) with stdio, Streamable HTTP, a Blazor reviewer, Python smoke client and cross-host tests. [Agent skills](skills/README.md) cover development, discovery, workflows, reporting and verification.

### Security

- Require System.Text.Json 10.0.16 and update Microsoft.Data.Sqlite to 8.0.34 to address denial-of-service and SQLite memory corruption advisories.
- Update the test project's AngleSharp dependency to 1.5.0 and audit transitive NuGet dependencies during restore.

## [1.4.0] - 2026-12-21

### Added

- Decision Rehearsal for generated workflows. Set `EnableWorkflowPreviews` to expose reachable future steps, compare routes and inspect input requirements in the JavaScript and Blazor wizards. Previews are off by default. The [offline demo](docs_src/guides/DECISION_WORKFLOWS.md#rehearse-a-decision-before-submitting) uses a shared test fixture.
- [Form layouts](docs_src/widgets/FORM_LAYOUT.md) support inline, stacked and key-value blocks in JavaScript, React, Angular and Blazor. A field action can look up a value without submitting the rest of the form.
- The optional [BbQ.ChatWidgets.Reporting.Live](BbQ.ChatWidgets.Reporting.Live/README.md) package routes reporting queries to application-owned datasets scoped to the current tenant and user. The [fulfillment dashboard](Sample/BbQ.ChatWidgets.Sample.Reporting/README.md#embed-the-fulfillment-dashboard-in-an-application) demonstrates automatic refresh and activity replay in Angular, React and Blazor.
- [Structured triage](Sample/OfflineRouting/README.md) can route follow-up messages using host-provided thread context or ask for clarification. Existing classifiers keep their current behavior. Set `RejectUnknownWidgetActions` to reject unregistered actions before their payloads reach the model.
- A [local MCP App](Sample/BbQ.ChatWidgets.Sample.Mcp/README.md) demonstrates a refund approval with a Python caller.

### Changed

- The Angular and React packages now require `@bbq-chat/widgets` 1.4.0 or later within the 1.x release line. Upgrade the core package with either integration.

## [1.3.0] - 2026-12-02

### Added

- Decision workflows can be authored by the host or generated during chat. The server validates each graph, owns step state, and evaluates submitted inputs before advancing through conditional routes and approval gates.
- Render workflow progress in a wizard in regular and streaming chat. Custom renderers can replace a single step or the whole wizard in JavaScript and Blazor. Both use the same choice submission and validation path as the built-in wizard.
- React, Angular, and Blazor samples demonstrate an order cancellation and refund review and a host-authored damaged shipment review with replacement, credit, partial refund, and supervisor approval paths. The [workflow guide](docs_src/guides/DECISION_WORKFLOWS.md) covers local llama.cpp and hosted model configuration.
- Built-in widget and chat contracts use source-generated JSON metadata. Hosts can supply their own metadata for custom widgets and typed action payloads to reduce allocations and support Native AOT serialization paths.

### Changed

- Model-generated workflows now surface as step snapshots in `ChatTurn.workflows`. Custom chat clients can render a single wizard outside the transcript and replace each snapshot by its stable ID as the workflow advances.
- Confirmation choices share one set of controls, and the wizard only asks for input required by the selected choice.
- The Blazor sample loads the wizard's scoped styles, including the refund breakdown and completion receipt.
- The damaged shipment demo uses a typed action handler on the standard chat action endpoint for launch and every wizard choice.
- The Angular and React packages require `@bbq-chat/widgets` 1.3.0 or later within the 1.x release line. Update the core package with either framework integration.
- .NET builds treat warnings as errors, and the JavaScript source follows the repository's Prettier formatting.

### Fixed

- Workflow generation gives local and hosted models a stricter graph schema and targeted repair feedback. `start_workflow` is reserved for workflow definitions, and normal widgets are constrained to registered actions.

## [1.2.2] - 2026-11-23

- Save portable display modes, card placements, tile IDs and card variants. Existing definitions continue to use their automatic grid.
- Author and preview layouts in Angular, including paged grids and optional registered tile renderers. React and Blazor can open and switch modes in saved layouts.
- Plot categorical columns with shared axes and bind chart colors to series or category identity.
- The reporting sample demonstrates two modes, reusable KPI and trend tiles, a local chart switch, and a paged grid.

## [1.2.1] - 2026-11-23

### Added

- Typed reporting filters and display parameters, scoped option lookup and validation, and dataset-specific date limits.
- Report authors can add, label, reorder, and remove shared filters in the Angular, React, and Blazor editors. Saved definitions carry the ordered filter list.
- Reusable Angular reporting controls and public reporting state and selection inputs and outputs. Authored chart or row interactions can apply a shared filter.
- Typed chart bindings for grouped bars and date columns, reference lines, bubble plots, doughnuts, and weighted, pre-aggregated histograms.

### Changed

- The reporting sample opens a single Order comparison dashboard that demonstrates the new visuals, shared filters, display scale, and server paging using fixture data.
- Each NuGet package includes a package-specific README for ASP.NET Core, Blazor, or the local llama.cpp integration.
- The Angular and React packages require `@bbq-chat/widgets` 1.2.1 or later within the 1.x release line.

## [1.2.0] - 2026-11-21

### Added

- Opt-in ASP.NET Core reporting with an authorized catalog, report execution, and saved definitions through host-provided data and storage services.
- Packaged reporting workspaces for Angular, React, and Blazor. Run built-in reports, author dashboards, and reopen saved definitions against the same API.
- Shared reporting widgets for charts, timelines, filters, tables, grids, and metrics. New analytical views include waterfall, Pareto, histogram, and four time-series charts.
- Server-paged grids with search, sorting, filtering, and stable row keys. The Warehouse operations sample demonstrates paging through 2,400 orders.
- Typed host actions for chart and row interactions. Consumers can open a dialog or navigate to a detail page using the selected row or group.
- A TypeScript reporting client and snapshot composer for custom integrations.

### Changed

- The reporting sample now uses the packaged workspace and API. Its host demonstrates a custom details dialog, with fixture data and sample authentication scoped to development.
- The Angular and React packages require `@bbq-chat/widgets` 1.2.0 or later within the 1.x release line. Update the core package with either framework integration.
- Updated JavaScript build and test dependencies and bounded CI artifact retention.

- See the [reporting integration guide](docs_src/widgets/REPORTING.md) for setup and custom action examples.

## [1.1.2] - 2026-10-14

### Changed

- Align the Blazor sample landing page and interactive booking, support, and approval playground with the React and Angular samples, including responsive layout and shared styles.
- Keep playground colors, inputs, buttons, and spacing consistent across saved light, dark, and corporate themes.
- Expose widget generation outcomes and the widget requirement option in live Blazor examples; consume streaming responses as they arrive.
- Support configurable OpenAI-compatible endpoints and local structured responses in the Blazor sample.
- This release updated the NuGet packages. The npm packages remained at 1.1.1.

### Fixed

- Preserve Blazor form values and validation state when a parent rerenders the same widget; reset state when the widget changes.
- Associate input labels with unique control IDs and render chat text safely.
- Load shared landing styles in development and published output, and initialize theme interop after interactive rendering.

## [1.1.0] - 2026-10-12

### Added

- Widget protocol 1.0: canonical versioned schemas, strict `emit_widgets` generation, validation diagnostics, and one bounded repair attempt.
- Server-owned widget instance IDs and revisions with deterministic RFC 6902 patches.
- Bounded SSE delivery with named events, event IDs, reconnect replay, heartbeats, and deterministic resynchronisation.
- A keyed JavaScript reducer and renderer lifecycle hooks that preserve unrelated component state.

### Deprecated

- Embedded `<widget>` markup and snapshot-only SSE remain available as compatibility fallbacks; new integrations should use strict tool emission and protocol 1.0 events.

### Reliability and demo improvements

- New responsive React entry page and local booking/support/approval playground, with JSON inspection and action feedback.
- Lazy-load live examples; correct the React package name, asset publishing, mobile chat input layout, duplicate action dispatch, and chart/stream resource cleanup.
- Repair native ESM/CommonJS exports, shared model identity, and image deserialization; verify installed npm tarballs.
- Scope widget updates to a container, attach root handlers, and replace duplicate listeners with explicit cleanup.
- Escape numeric rendering attributes, validate email fields, and reject unsafe JSON Patch paths and stale snapshots after removal.
- Bound JSON requests, return 400/413 for malformed/oversized bodies, and expose an authorization gate before every library request.
- Serve the sample playground without an AI key; production live APIs need explicit opt-in.
- Update ECharts and align Angular tooling/runtime to patched releases; audit consuming apps in CI.
- Use the SDK-provided Source Link tooling instead of the vulnerable legacy build package.
- Publish the Angular compiled package, include README/license, and stop swallowing release failures. Require supported Node/SDK versions in CI.
- Document production hosting responsibilities and add mobile/desktop playground checks.
- Preserve all concurrent conversation-history appends.
- Preserve SSE delta flags, token whitespace, and widget markup split across model updates.
- Ignore stale widget events after disconnect and reset revision tracking for explicit connections.
- Buffer fragmented Angular streams; cancel cleared/unmounted demo requests and preserve widget-only updates.
- Make Angular custom widget registration repeat-safe and register renderers in the shared registry.
- Support local OpenAI-compatible endpoints in the React and Angular demos, with a repeatable live-model integration check.
- Make installed npm tarball verification portable to Windows.
- Build the optional llama.cpp integration explicitly before packaging it in the NuGet release workflow.

### Validation

- Local live-model integration validation passed all five checks through both demo APIs using Qwen2.5-1.5B-Instruct Q4_K_M and llama.cpp b11429.
- Demo builds retain bundle-size warnings; JavaScript lint retains non-blocking warnings.

## [1.0.0] - 2024-01-01

### Added

#### Core Features
- **Interactive Chat Widgets**: 14 built-in widget types including buttons, forms, cards, inputs, and more
- **Server-Driven UI**: AI/LLM decides which widgets to render based on conversation context
- **Automatic Chat History Summarization**: Efficiently manages long conversations by summarizing older turns
- **Server-Sent Events (SSE)**: Real-time server-pushed widget updates for live data
- **Triage Agent System**: Intelligent routing to specialized agents based on user intent classification
- **Type-Safe Widget Actions**: Strongly-typed handlers for all widget interactions with compile-time safety
- **Extensible Architecture**: Full dependency injection support for swapping components

#### Widget Library
- `ButtonWidget` - Simple clickable action triggers
- `CardWidget` - Rich content display with title, description, and images
- `FormWidget` - Container for collecting user inputs
- `InputWidget` - Single-line text input
- `TextAreaWidget` - Multi-line text input
- `DropdownWidget` - Single-select from options
- `MultiSelectWidget` - Multiple selection from options
- `SliderWidget` - Numeric range selector
- `ToggleWidget` - Boolean on/off switch
- `DatePickerWidget` - Date selection
- `FileUploadWidget` - File selection and upload
- `ProgressBarWidget` - Visual progress indicator
- `ThemeSwitcherWidget` - UI theme selection
- `ImageWidget` - Single image display
- `ImageCollectionWidget` - Multiple image gallery

#### Framework Support
- **.NET 8+**: Full ASP.NET Core integration with services and endpoints
- **JavaScript/TypeScript**: Framework-agnostic client library with type definitions
- **Angular**: Native Angular components and services with reactive bindings
- **React**: Sample implementation with hooks and components
- **Blazor**: Server-side Blazor component integration

#### Developer Experience
- Comprehensive API documentation generated with DocFX
- TypeScript type definitions for client libraries
- Multiple sample projects (Console, Web API, Angular, React, Blazor)
- Triage agent samples demonstrating intent classification
- Custom widget examples (ECharts, Clock, Weather)
- SSE streaming examples with real-time updates

#### Documentation
- Getting Started guide with step-by-step instructions
- Widget catalog with usage examples
- Architecture overview and design documentation
- Custom widget creation guide
- Action handler implementation guide
- Chat history summarization guide
- Contributing guidelines

### Package Information
- **NuGet**: `BbQ.ChatWidgets` 1.0.0
- **npm**: `@bbq-chat/widgets` 1.0.0
- **npm**: `@bbq-chat/widgets-angular` 1.0.0

[Unreleased]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.4.0...HEAD
[1.4.0]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.3.0...v1.4.0
[1.3.0]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.2.2...v1.3.0
[1.2.2]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.2.1...v1.2.2
[1.2.1]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.2.0...v1.2.1
[1.2.0]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.1.2...v1.2.0
[1.1.2]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.1.1...v1.1.2
[1.1.0]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/compare/v1.0.4...v1.1.0
[1.0.0]: https://github.com/JeanMarcMbouma/BbQ.ChatWidgets/releases/tag/v1.0.0
