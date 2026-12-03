# API Services

This section lists the hosted services such as `ChatWidgetService`, `DefaultThreadService`, and SSE helpers that manage widget streaming.

## Core Services

- [ChatWidgetService](xref:BbQ.ChatWidgets.Services.ChatWidgetService) - Main orchestrator for chat widget operations
- [DefaultThreadService](xref:BbQ.ChatWidgets.Services.DefaultThreadService) - Default implementation of thread management
- [WidgetSseService](xref:BbQ.ChatWidgets.Services.WidgetSseService) - SSE streaming service for widgets

## Widget Tools & Providers
- [DefaultWidgetToolsProvider](xref:BbQ.ChatWidgets.Services.DefaultWidgetToolsProvider) - Default widget tools provider
- [DefaultAIToolsProvider](xref:BbQ.ChatWidgets.Services.DefaultAIToolsProvider) - Default AI tools provider
- [DefaultWidgetHintParser](xref:BbQ.ChatWidgets.Services.DefaultWidgetHintParser) - Default widget hint parser
- [DefaultStreamPayloadValidator](xref:BbQ.ChatWidgets.Services.DefaultStreamPayloadValidator) - Default stream payload validator

## Registries
- [WidgetRegistry](xref:BbQ.ChatWidgets.Services.WidgetRegistry) - Central widget registry
- [WidgetActionRegistry](xref:BbQ.ChatWidgets.Services.WidgetActionRegistry) - Action registry implementation

## Action Handling
- [DefaultWidgetActionHandlerResolver](xref:BbQ.ChatWidgets.Services.DefaultWidgetActionHandlerResolver) - Default action handler resolver
- [WidgetActionHandlerExtensions](xref:BbQ.ChatWidgets.Extensions.WidgetActionHandlerExtensions) - Action handler extensions
- [WidgetActionMetadata](xref:BbQ.ChatWidgets.Services.WidgetActionMetadata) - Action metadata definition

## Extensions
- [WidgetRegistryExtensions](xref:BbQ.ChatWidgets.Extensions.WidgetRegistryExtensions) - Widget registry extension methods

For a complete list of services, see the [API Reference TOC](../toc.html).
