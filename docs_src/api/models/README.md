# API Models

Explore the widget, message, and thread models that flow through the service boundary. Each model has JSON converters and helper extensions in `BbQ.ChatWidgets.Models`.

## Widget Models

### Core Widgets
- [ChatWidget](xref:BbQ.ChatWidgets.Models.ChatWidget) - Base class for all widgets
- [ButtonWidget](xref:BbQ.ChatWidgets.Models.ButtonWidget) - Clickable button widget
- [CardWidget](xref:BbQ.ChatWidgets.Models.CardWidget) - Card display widget
- [ImageWidget](xref:BbQ.ChatWidgets.Models.ImageWidget) - Image display widget
- [ImageCollectionWidget](xref:BbQ.ChatWidgets.Models.ImageCollectionWidget) - Collection of images
- [ProgressBarWidget](xref:BbQ.ChatWidgets.Models.ProgressBarWidget) - Progress indicator widget
- [ThemeSwitcherWidget](xref:BbQ.ChatWidgets.Models.ThemeSwitcherWidget) - Theme switcher control

### Form Widgets
- [FormWidget](xref:BbQ.ChatWidgets.Models.FormWidget) - Container for form fields
- [FormField](xref:BbQ.ChatWidgets.Models.FormField) - Individual form field
- [FormAction](xref:BbQ.ChatWidgets.Models.FormAction) - Form action definition
- [InputWidget](xref:BbQ.ChatWidgets.Models.InputWidget) - Text input field
- [TextAreaWidget](xref:BbQ.ChatWidgets.Models.TextAreaWidget) - Multi-line text input
- [DropdownWidget](xref:BbQ.ChatWidgets.Models.DropdownWidget) - Dropdown select widget
- [MultiSelectWidget](xref:BbQ.ChatWidgets.Models.MultiSelectWidget) - Multi-select dropdown
- [SliderWidget](xref:BbQ.ChatWidgets.Models.SliderWidget) - Numeric slider widget
- [ToggleWidget](xref:BbQ.ChatWidgets.Models.ToggleWidget) - Toggle/switch widget
- [FileUploadWidget](xref:BbQ.ChatWidgets.Models.FileUploadWidget) - File upload widget
- [DatePickerWidget](xref:BbQ.ChatWidgets.Models.DatePickerWidget) - Date picker widget

## Chat Models
- [ChatTurn](xref:BbQ.ChatWidgets.Models.ChatTurn) - Represents a conversation turn
- [StreamChatTurn](xref:BbQ.ChatWidgets.Models.StreamChatTurn) - Streaming conversation turn
- [ChatMessages](xref:BbQ.ChatWidgets.Models.ChatMessages) - Message collection utilities

## Supporting Models
- [ImageItem](xref:BbQ.ChatWidgets.Models.ImageItem) - Image item for collections
- [WidgetTool](xref:BbQ.ChatWidgets.Models.WidgetTool) - AI tool definition for widgets

## Utilities
- [ChatWidgetConverter](xref:BbQ.ChatWidgets.Models.ChatWidgetConverter) - JSON converter for widgets
- [ChatWidgetExtensions](xref:BbQ.ChatWidgets.Models.ChatWidgetExtensions) - Extension methods for widgets
- [ChatMessageExtensions](xref:BbQ.ChatWidgets.Models.ChatMessageExtensions) - Extension methods for messages
- [Serialization](xref:BbQ.ChatWidgets.Models.Serialization) - Serialization utilities

For a complete list of models, see the [API Reference TOC](../toc.html).
