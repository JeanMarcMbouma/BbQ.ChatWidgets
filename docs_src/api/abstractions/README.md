# API Abstractions

This section covers the interfaces you can implement to extend the system: `IWidgetRegistry`, `IWidgetActionHandlerResolver`, and `IThreadService` are good entry points.

## Core Interfaces

### Widget System
- [IWidgetRegistry](xref:BbQ.ChatWidgets.Abstractions.IWidgetRegistry) - Central registry for widget templates
- [IWidgetToolsProvider](xref:BbQ.ChatWidgets.Abstractions.IWidgetToolsProvider) - Provides widget tools to AI agents
- [IWidgetHintParser](xref:BbQ.ChatWidgets.Abstractions.IWidgetHintParser) - Parses widget hints from AI responses
- [IWidgetHintSanitizer](xref:BbQ.ChatWidgets.Abstractions.IWidgetHintSanitizer) - Sanitizes widget content
- [IWidgetLocalizer](xref:BbQ.ChatWidgets.Abstractions.IWidgetLocalizer) - Localizes widget content
- [IRecyclableWidget](xref:BbQ.ChatWidgets.Abstractions.IRecyclableWidget) - Interface for widgets that can be recycled

### Action Handling
- [IWidgetAction<T>](xref:BbQ.ChatWidgets.Abstractions.IWidgetAction%601) - Base interface for widget actions
- [IActionWidgetActionHandler<TWidgetAction, T>](xref:BbQ.ChatWidgets.Abstractions.IActionWidgetActionHandler%602) - Handler for typed widget actions
- [IWidgetActionRegistry](xref:BbQ.ChatWidgets.Abstractions.IWidgetActionRegistry) - Registry for widget action metadata
- [IWidgetActionHandlerResolver](xref:BbQ.ChatWidgets.Abstractions.IWidgetActionHandlerResolver) - Resolves action handlers
- [IWidgetActionMetadata](xref:BbQ.ChatWidgets.Abstractions.IWidgetActionMetadata) - Metadata for widget actions

### Thread Management
- [IThreadService](xref:BbQ.ChatWidgets.Abstractions.IThreadService) - Manages conversation threads and history
- [IChatHistorySummarizer](xref:BbQ.ChatWidgets.Abstractions.IChatHistorySummarizer) - Summarizes chat history to manage context windows

### AI Integration
- [IAIToolsProvider](xref:BbQ.ChatWidgets.Abstractions.IAIToolsProvider) - Provides AI tools for the chat system
- [IAIInstructionProvider](xref:BbQ.ChatWidgets.Abstractions.IAIInstructionProvider) - Provides AI instructions and prompts

### SSE (Server-Sent Events)
- [IWidgetSseService](xref:BbQ.ChatWidgets.Abstractions.IWidgetSseService) - Real-time widget streaming via SSE
- [IStreamPayloadValidator](xref:BbQ.ChatWidgets.Abstractions.IStreamPayloadValidator) - Validates SSE stream payloads
- [StreamValidationRules](xref:BbQ.ChatWidgets.Abstractions.StreamValidationRules) - Rules for stream validation

### Exceptions
- [PayloadValidationException](xref:BbQ.ChatWidgets.Abstractions.PayloadValidationException) - Exception for payload validation errors
- [PayloadValidationReason](xref:BbQ.ChatWidgets.Abstractions.PayloadValidationReason) - Reasons for payload validation failures
- [PublishRateLimitExceededException](xref:BbQ.ChatWidgets.Abstractions.PublishRateLimitExceededException) - Exception for rate limit violations

For a complete list of types, see the [API Reference TOC](../toc.html).
