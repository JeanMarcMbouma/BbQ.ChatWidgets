import type { FormLayoutBlock } from './FormLayout';
import { reportingKinds, type ReportingDefinition, type ReportingKind } from '../reporting/types';
/**
 * ChatWidget Type Discriminator
 * Used to identify widget types in JSON serialization
 */
/**
 * ChatWidget Type Discriminator
 * Can be any string - built-in types are documented but custom types are supported at runtime
 */
export type ChatWidgetType = string;

import { customWidgetRegistry } from './CustomWidgetRegistry';
import type { WidgetPayload } from './WidgetPayload';

/**
 * Base class for all chat widgets
 */
export abstract class ChatWidget {
  readonly type: ChatWidgetType;
  readonly label: string;
  readonly action: string;

  constructor(type: ChatWidgetType, label: string, action: string) {
    this.type = type;
    this.label = label;
    this.action = action;
  }

  /**
   * Deserialize a widget from JSON string
   */
  static fromJson(json: string): ChatWidget | null {
    try {
      const data = JSON.parse(json);
      return ChatWidget.fromObject(data);
    } catch {
      return null;
    }
  }

  /**
   * Deserialize a widget from plain object
   */
  static fromObject(value: unknown): ChatWidget | null {
    if (!value || typeof value !== 'object' || !('type' in value) || typeof value.type !== 'string')
      return null;
    const obj = value as Record<string, WidgetPayload>;

    // Try runtime-registered custom widgets first
    const factory = customWidgetRegistry.getFactory(obj.type);
    if (factory) return factory(obj);

    switch (obj.type) {
      case 'reporting':
        return reportingKinds.includes(obj.kind)
          ? new ReportingWidget(obj.label, obj.action, obj.kind, obj)
          : null;
      case 'button':
        return new ButtonWidget(obj.label, obj.action);
      case 'card':
        return new CardWidget(obj.label, obj.action, obj.title, obj.description, obj.imageUrl);
      case 'input':
        return new InputWidget(obj.label, obj.action, obj.placeholder, obj.maxLength);
      case 'textarea':
        return new TextAreaWidget(obj.label, obj.action, obj.placeholder, obj.maxLength, obj.rows);
      case 'dropdown':
        return new DropdownWidget(obj.label, obj.action, obj.options || []);
      case 'slider':
        return new SliderWidget(
          obj.label,
          obj.action,
          obj.min,
          obj.max,
          obj.step,
          obj.defaultValue
        );
      case 'toggle':
        return new ToggleWidget(obj.label, obj.action, obj.defaultValue ?? false);
      case 'fileupload':
        return new FileUploadWidget(obj.label, obj.action, obj.accept, obj.maxBytes);
      case 'themeswitcher':
        return new ThemeSwitcherWidget(obj.label, obj.action, obj.themes || []);
      case 'datepicker':
        return new DatePickerWidget(obj.label, obj.action, obj.minDate, obj.maxDate);
      case 'multiselect':
        return new MultiSelectWidget(obj.label, obj.action, obj.options || []);
      case 'progressbar':
        return new ProgressBarWidget(obj.label, obj.action, obj.value, obj.max);
      case 'form':
        return new FormWidget(
          obj.label || obj.title,
          obj.action,
          obj.title,
          obj.fields || [],
          obj.actions || [],
          obj.layout
        );
      case 'image':
      case 'imagecollection': {
        if (obj.type === 'image') {
          return new ImageWidget(
            obj.label,
            obj.action,
            obj.imageUrl,
            obj.alt,
            obj.width,
            obj.height
          );
        }
        return new ImageCollectionWidget(obj.label, obj.action, obj.images || []);
      }
      default:
        return null;
    }
  }

  /**
   * Deserialize a list of widgets from JSON string
   */
  static listFromJson(json: string): ChatWidget[] | null {
    try {
      const data = JSON.parse(json);
      if (!Array.isArray(data)) return null;
      return data
        .map((item) => ChatWidget.fromObject(item))
        .filter((w): w is ChatWidget => w !== null);
    } catch {
      return null;
    }
  }

  /**
   * Serialize widget to JSON string
   */
  toJson(): string {
    return JSON.stringify(this.toObject());
  }

  /**
   * Serialize widget to plain object
   */
  abstract toObject(): Record<string, WidgetPayload>;
}

/**
 * Button widget - triggers an action on click
 */
export class ButtonWidget extends ChatWidget {
  constructor(label: string, action: string) {
    super('button', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
    };
  }
}

/**
 * Card widget - displays rich content
 */
export class CardWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly title: string,
    readonly description?: string,
    readonly imageUrl?: string
  ) {
    super('card', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      title: this.title,
      description: this.description,
      imageUrl: this.imageUrl,
    };
  }
}

/**
 * Input widget - text input field
 */
export class InputWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly placeholder?: string,
    readonly maxLength?: number
  ) {
    super('input', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      placeholder: this.placeholder,
      maxLength: this.maxLength,
    };
  }
}

/**
 * TextArea widget - multi-line text input
 */
export class TextAreaWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly placeholder?: string,
    readonly maxLength?: number,
    readonly rows?: number
  ) {
    super('textarea', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      placeholder: this.placeholder,
      maxLength: this.maxLength,
      rows: this.rows,
    };
  }
}

/**
 * Dropdown widget - single select from options
 */
export class DropdownWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly options: string[]
  ) {
    super('dropdown', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      options: this.options,
    };
  }
}

/**
 * Slider widget - numeric range selection
 */
export class SliderWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly min: number,
    readonly max: number,
    readonly step: number,
    readonly defaultValue?: number
  ) {
    super('slider', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      min: this.min,
      max: this.max,
      step: this.step,
      defaultValue: this.defaultValue,
    };
  }
}

/**
 * Toggle widget - boolean on/off switch
 */
export class ToggleWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly defaultValue: boolean = false
  ) {
    super('toggle', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      defaultValue: this.defaultValue,
    };
  }
}

/**
 * File upload widget - file selection input
 */
export class FileUploadWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly accept?: string,
    readonly maxBytes?: number
  ) {
    super('fileupload', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      accept: this.accept,
      maxBytes: this.maxBytes,
    };
  }
}

/**
 * Theme switcher widget - theme selection
 */
export class ThemeSwitcherWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly themes: string[]
  ) {
    super('themeswitcher', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      themes: this.themes,
    };
  }
}

/**
 * Date picker widget - date selection
 */
export class DatePickerWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly minDate?: string,
    readonly maxDate?: string
  ) {
    super('datepicker', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      minDate: this.minDate,
      maxDate: this.maxDate,
    };
  }
}

/**
 * Multi-select widget - select multiple options
 */
export class MultiSelectWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly options: string[]
  ) {
    super('multiselect', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      options: this.options,
    };
  }
}

/**
 * Progress bar widget - display task progress
 */
export class ProgressBarWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly value: number,
    readonly max: number
  ) {
    super('progressbar', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      value: this.value,
      max: this.max,
    };
  }
}

/**
 * Form field definition for use in FormWidget
 */
export interface FormField {
  name: string;
  label: string;
  type: string; // widget type or input type
  required: boolean;
  validationHint?: string;
  // Allow additional properties for field-specific attributes (options, min, max, etc.)
  [key: string]: WidgetPayload;
}

/**
 * Form action (submit or cancel) for use in FormWidget
 */
export interface FormAction {
  type: 'submit' | 'cancel';
  label: string;
}

/**
 * Form widget - collect structured input with multiple fields
 */
export class FormWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly title: string,
    readonly fields: FormField[],
    readonly actions: FormAction[],
    readonly layout?: FormLayoutBlock[] | null
  ) {
    super('form', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      title: this.title,
      fields: this.fields,
      actions: this.actions,
      ...(this.layout == null ? {} : { layout: this.layout }),
    };
  }
}

export class ImageWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly imageUrl: string,
    readonly alt?: string,
    readonly width?: number,
    readonly height?: number
  ) {
    super('image', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      imageUrl: this.imageUrl,
      alt: this.alt,
      width: this.width,
      height: this.height,
    };
  }
}

export interface ImageItem {
  imageUrl: string;
  alt?: string;
  action?: string;
  width?: number;
  height?: number;
}

export class ImageCollectionWidget extends ChatWidget {
  constructor(
    label: string,
    action: string,
    readonly images: ImageItem[]
  ) {
    super('imagecollection', label, action);
  }

  toObject() {
    return {
      type: this.type,
      label: this.label,
      action: this.action,
      images: this.images,
    };
  }
}

/** A reporting tile or a dashboard containing reporting tiles and inherited data. */
export class ReportingWidget extends ChatWidget implements ReportingDefinition {
  declare readonly type: 'reporting';
  readonly settings?: ReportingDefinition['settings'];
  readonly sources?: ReportingDefinition['sources'];
  readonly rows?: ReportingDefinition['rows'];
  readonly children?: ReportingDefinition['children'];
  readonly filterField?: string;
  readonly pageSize?: number;
  readonly error?: string;

  constructor(
    label: string,
    action: string,
    readonly kind: ReportingKind,
    options: Omit<ReportingDefinition, 'type' | 'kind' | 'label' | 'action'> = {}
  ) {
    super('reporting', label, action);
    const { settings, sources, rows, children, filterField, pageSize, error } = options;
    Object.assign(this, { settings, sources, rows, children, filterField, pageSize, error });
  }

  toObject(): ReportingDefinition {
    const {
      type,
      label,
      action,
      kind,
      settings,
      sources,
      rows,
      children,
      filterField,
      pageSize,
      error,
    } = this;
    return {
      type,
      label,
      action,
      kind,
      settings,
      sources,
      rows,
      children,
      filterField,
      pageSize,
      error,
    };
  }
}
