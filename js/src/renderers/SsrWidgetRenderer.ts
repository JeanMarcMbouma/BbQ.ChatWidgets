import { renderReporting } from '../reporting/engine';
import type {
  CardWidget,
  DatePickerWidget,
  DropdownWidget,
  FileUploadWidget,
  FormWidget,
  ImageCollectionWidget,
  ImageWidget,
  InputWidget,
  MultiSelectWidget,
  ProgressBarWidget,
  ReportingWidget,
  SliderWidget,
  TextAreaWidget,
  ThemeSwitcherWidget,
  ToggleWidget,
} from '../models/ChatWidget';
import type { WidgetPayload } from '../models/WidgetPayload';
import { ChatWidget } from '../models/ChatWidget';
import { resolveFormLayout } from '../models';
import { renderImage, renderImageCollection } from './imageRenderers';

/**
 * Interface for widget renderers
 */
export interface IWidgetRenderer {
  framework: string;
  renderWidget(widget: ChatWidget): string;
}

export type RenderFn = (widget: WidgetPayload, ctx: SsrWidgetRenderer) => string;

export interface SsrRendererOptions {
  /**
   * Per-widget-type render overrides. Key is widget.type.
   */
  renderers?: Partial<Record<string, RenderFn>>;
  /**
   * Custom HTML escape function
   */
  escape?: (value?: string) => string;
  /**
   * Custom ID generation function
   */
  generateId?: (action: string) => string;
}

/**
 * Server-side rendering (SSR) widget renderer
 * Generates framework-agnostic HTML suitable for hydration
 * Accepts optional overrides so consumers can customize rendering behaviour
 */
export class SsrWidgetRenderer implements IWidgetRenderer {
  readonly framework = 'SSR';
  private overrides: SsrRendererOptions['renderers'] | undefined;
  private customEscape?: (value?: string) => string;
  private customGenerateId?: (action: string) => string;

  constructor(options?: SsrRendererOptions) {
    this.overrides = options?.renderers;
    this.customEscape = options?.escape;
    this.customGenerateId = options?.generateId;
  }

  renderWidget(widget: ChatWidget): string {
    const type = widget.type;

    // If a custom renderer is provided for this type, call it
    if (this.overrides && this.overrides[type]) {
      return (this.overrides[type] as RenderFn)(widget, this);
    }

    switch (type) {
      case 'reporting':
        return renderReporting(widget as ReportingWidget);
      case 'button':
        return this.renderButton(widget);
      case 'card':
        return this.renderCard(widget as CardWidget);
      case 'input':
        return this.renderInput(widget as InputWidget);
      case 'textarea':
        return this.renderTextArea(widget as TextAreaWidget);
      case 'dropdown':
        return this.renderDropdown(widget as DropdownWidget);
      case 'slider':
        return this.renderSlider(widget as SliderWidget);
      case 'toggle':
        return this.renderToggle(widget as ToggleWidget);
      case 'fileupload':
        return this.renderFileUpload(widget as FileUploadWidget);
      case 'themeswitcher':
        return this.renderThemeSwitcher(widget as ThemeSwitcherWidget);
      case 'datepicker':
        return this.renderDatePicker(widget as DatePickerWidget);
      case 'multiselect':
        return this.renderMultiSelect(widget as MultiSelectWidget);
      case 'progressbar':
        return this.renderProgressBar(widget as ProgressBarWidget);
      case 'form':
        return this.renderForm(widget as FormWidget);
      case 'image':
        return renderImage(widget as ImageWidget, this);
      case 'imagecollection':
        return renderImageCollection(widget as ImageCollectionWidget, this);
      default:
        return this.renderUnsupported(widget);
    }
  }

  private renderButton(widget: ChatWidget): string {
    const action = this.escape(widget.action);
    const label = this.escape(widget.label);
    const id = this.generateId(widget.action);

    return `<button class="bbq-widget bbq-button" data-widget-id="${id}" data-widget-type="button" data-action="${action}" type="button">${label}</button>`;
  }

  private renderCard(widget: CardWidget): string {
    const action = this.escape(widget.action);
    const title = this.escape(widget.title);
    const label = this.escape(widget.label);
    const id = this.generateId(widget.action);

    let html = `<div class="bbq-widget bbq-card" data-widget-id="${id}" data-widget-type="card" data-action="${action}" role="article">`;
    html += `<h3 class="bbq-card-title">${title}</h3>`;

    if (widget.description) {
      const description = this.escape(widget.description);
      html += `<p class="bbq-card-description">${description}</p>`;
    }

    if (widget.imageUrl) {
      const imageUrl = this.escape(widget.imageUrl);
      const imageAlt = this.escape(widget.title);
      // Inline styles ensure the image never exceeds the card bounds even if consumer CSS is missing
      const imgStyle =
        'display:block;max-width:100%;height:auto;object-fit:cover;max-height:200px;border-radius:6px;margin-bottom:12px;';
      html += `<img class="bbq-card-image" src="${imageUrl}" alt="${imageAlt}" loading="lazy" style="${imgStyle}" />`;
    }

    html += `<button class="bbq-card-action bbq-button" data-action="${action}" type="button">${label}</button></div>`;

    return html;
  }

  private renderInput(widget: InputWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const inputId = `${id}-input`;

    let html = `<div class="bbq-widget bbq-input" data-widget-id="${id}" data-widget-type="input">`;
    html += `<label class="bbq-input-label" for="${inputId}">${label}</label>`;

    const placeholder = widget.placeholder
      ? ` placeholder="${this.escape(widget.placeholder)}"`
      : '';
    const maxLength = widget.maxLength
      ? ` maxlength="${this.escape(String(widget.maxLength))}"`
      : '';

    html += `<input type="text" id="${inputId}" class="bbq-input-field" data-action="${action}"${placeholder}${maxLength} aria-label="${label}" />`;
    html += '</div>';

    return html;
  }

  private renderTextArea(widget: TextAreaWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const textareaId = `${id}-textarea`;

    let html = `<div class="bbq-widget bbq-textarea" data-widget-id="${id}" data-widget-type="textarea">`;
    html += `<label class="bbq-textarea-label" for="${textareaId}">${label}</label>`;

    const placeholder = widget.placeholder
      ? ` placeholder="${this.escape(widget.placeholder)}"`
      : '';
    const maxLength = widget.maxLength
      ? ` maxlength="${this.escape(String(widget.maxLength))}"`
      : '';
    const rows = widget.rows ? ` rows="${this.escape(String(widget.rows))}"` : ' rows="4"';

    html += `<textarea id="${textareaId}" class="bbq-textarea-field" data-action="${action}"${placeholder}${maxLength}${rows} aria-label="${label}"></textarea>`;
    html += '</div>';

    return html;
  }

  private renderDropdown(widget: DropdownWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const selectId = `${id}-select`;

    let html = `<div class="bbq-widget bbq-dropdown" data-widget-id="${id}" data-widget-type="dropdown">`;
    html += `<label class="bbq-dropdown-label" for="${selectId}">${label}</label>`;
    html += `<select id="${selectId}" class="bbq-dropdown-select" data-action="${action}" aria-label="${label}">`;

    for (const option of widget.options) {
      const escapedOption = this.escape(option);
      html += `<option value="${escapedOption}">${escapedOption}</option>`;
    }

    html += '</select></div>';

    return html;
  }

  private renderSlider(widget: SliderWidget & { default?: number }): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const sliderId = `${id}-slider`;

    let html = `<div class="bbq-widget bbq-slider" data-widget-id="${id}" data-widget-type="slider">`;
    html += `<label class="bbq-slider-label" for="${sliderId}">${label}</label>`;

    const defaultValue = widget.defaultValue ?? widget.default ?? widget.min;

    html += `<input type="range" id="${sliderId}" class="bbq-slider-input" min="${this.escape(String(widget.min))}" max="${this.escape(String(widget.max))}" step="${this.escape(String(widget.step))}" value="${this.escape(String(defaultValue))}" data-action="${action}" aria-label="${label}" />`;
    html += `<span class="bbq-slider-value" aria-live="polite">${this.escape(String(defaultValue))}</span>`;
    html += '</div>';

    return html;
  }

  private renderToggle(widget: ToggleWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const checkboxId = `${id}-checkbox`;
    const checked = widget.defaultValue ? ' checked' : '';

    let html = `<div class="bbq-widget bbq-toggle" data-widget-id="${id}" data-widget-type="toggle">`;
    html += `<label class="bbq-toggle-label" for="${checkboxId}">`;
    html += `<input type="checkbox" id="${checkboxId}" class="bbq-toggle-input" data-action="${action}"${checked} aria-label="${label}" />`;
    html += `<span class="bbq-toggle-text">${label}</span>`;
    html += '</label></div>';

    return html;
  }

  private renderFileUpload(widget: FileUploadWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const inputId = `${id}-file`;

    let html = `<div class="bbq-widget bbq-file-upload" data-widget-id="${id}" data-widget-type="fileupload">`;
    html += `<label class="bbq-file-label" for="${inputId}">${label}</label>`;

    const accept = widget.accept ? ` accept="${this.escape(widget.accept)}"` : '';
    const maxBytes = widget.maxBytes
      ? ` data-max-bytes="${this.escape(String(widget.maxBytes))}"`
      : '';

    html += `<input type="file" id="${inputId}" class="bbq-file-input" data-action="${action}"${accept}${maxBytes} aria-label="${label}" />`;
    html += '</div>';

    return html;
  }

  private renderThemeSwitcher(widget: ThemeSwitcherWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const selectId = `${id}-select`;

    let html = `<div class="bbq-widget bbq-theme-switcher" data-widget-id="${id}" data-widget-type="themeswitcher">`;
    html += `<label class="bbq-theme-switcher-label" for="${selectId}">${label}</label>`;
    html += `<select id="${selectId}" class="bbq-theme-switcher-select" data-action="${action}" aria-label="${label}">`;

    for (const theme of widget.themes) {
      const escapedTheme = this.escape(theme);
      html += `<option value="${escapedTheme}">${escapedTheme}</option>`;
    }

    html += '</select></div>';

    return html;
  }

  private renderDatePicker(widget: DatePickerWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const inputId = `${id}-date`;

    let html = `<div class="bbq-widget bbq-date-picker" data-widget-id="${id}" data-widget-type="datepicker">`;
    html += `<label class="bbq-date-picker-label" for="${inputId}">${label}</label>`;

    const minDate = widget.minDate ? ` min="${this.escape(widget.minDate)}"` : '';
    const maxDate = widget.maxDate ? ` max="${this.escape(widget.maxDate)}"` : '';

    html += `<input type="date" id="${inputId}" class="bbq-date-picker-input" data-action="${action}"${minDate}${maxDate} aria-label="${label}" />`;
    html += '</div>';

    return html;
  }

  private renderMultiSelect(widget: MultiSelectWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const selectId = `${id}-select`;

    let html = `<div class="bbq-widget bbq-multi-select" data-widget-id="${id}" data-widget-type="multiselect">`;
    html += `<label class="bbq-multi-select-label" for="${selectId}">${label}</label>`;
    html += `<select id="${selectId}" class="bbq-multi-select-select" data-action="${action}" multiple aria-label="${label}">`;

    for (const option of widget.options) {
      const escapedOption = this.escape(option);
      html += `<option value="${escapedOption}">${escapedOption}</option>`;
    }

    html += '</select></div>';

    return html;
  }

  private renderProgressBar(widget: ProgressBarWidget): string {
    const label = this.escape(widget.label);
    const action = this.escape(widget.action);
    const id = this.generateId(widget.action);
    const percentage = widget.max > 0 ? Math.floor((widget.value * 100) / widget.max) : 0;

    let html = `<div class="bbq-widget bbq-progress-bar" data-widget-id="${id}" data-widget-type="progressbar">`;
    html += `<label class="bbq-progress-bar-label" for="${id}-progress">${label}</label>`;
    html += `<progress id="${id}-progress" class="bbq-progress-bar-element" value="${this.escape(String(widget.value))}" max="${this.escape(String(widget.max))}" data-action="${action}" aria-label="${label}" aria-valuenow="${this.escape(String(widget.value))}" aria-valuemin="0" aria-valuemax="${this.escape(String(widget.max))}">${percentage}%</progress>`;
    html += `<span class="bbq-progress-bar-value" aria-live="polite">${percentage}%</span>`;
    html += '</div>';

    return html;
  }

  private renderForm(widget: FormWidget): string {
    const id = this.generateId(widget.action);
    const title = this.escape(widget.title);
    const action = this.escape(widget.action);

    let html = `<div class="bbq-widget bbq-form" data-widget-id="${id}" data-widget-type="form" data-action="${action}">`;
    const hasLayout = Array.isArray(widget.layout) && widget.layout.length > 0;
    html += `<fieldset class="bbq-form-fieldset${hasLayout ? ' bbq-form-layout' : ''}">`;
    html += `<legend class="bbq-form-title">${title}</legend>`;

    const renderField = (field: FormWidget['fields'][number]) => {
      const fieldId = `${id}-${this.escape(field.name)}`;
      const fieldLabel = this.escape(field.label);
      const fieldType = this.escape(field.type);
      const required = field.required ? ' required' : '';
      const requiredAttr = field.required ? ' data-required="true"' : '';

      html += `<div class="bbq-form-field${field.required ? ' bbq-form-field-required' : ''}"${requiredAttr}>`;
      html += `<label class="bbq-form-field-label" for="${fieldId}">${fieldLabel}${field.required ? '<span class="bbq-form-required">*</span>' : ''}</label>`;

      switch (fieldType) {
        case 'input':
        case 'text':
        case 'email':
        case 'number':
        case 'password':
          html += `<input type="${fieldType === 'input' ? 'text' : fieldType}" id="${fieldId}" class="bbq-form-input" name="${this.escape(field.name)}" placeholder="${this.escape(field.label)}"${required} data-field-type="${fieldType}" />`;
          break;
        case 'textarea':
          html += `<textarea id="${fieldId}" class="bbq-form-textarea" name="${this.escape(field.name)}" placeholder="${this.escape(field.label)}"${required} data-field-type="${fieldType}"></textarea>`;
          break;
        case 'dropdown':
        case 'select':
          html += `<select id="${fieldId}" class="bbq-form-select" name="${this.escape(field.name)}"${required} data-field-type="${fieldType}"><option value="">Select...</option>`;
          // Render options if provided
          if (field.options && Array.isArray(field.options)) {
            for (const option of field.options) {
              const escapedOption = this.escape(option);
              html += `<option value="${escapedOption}">${escapedOption}</option>`;
            }
          }
          html += `</select>`;
          break;
        case 'checkbox':
          html += `<input type="checkbox" id="${fieldId}" class="bbq-form-checkbox" name="${this.escape(field.name)}" data-field-type="${fieldType}" />`;
          break;
        case 'radio':
          html += `<input type="radio" id="${fieldId}" class="bbq-form-radio" name="${this.escape(field.name)}" data-field-type="${fieldType}" />`;
          break;
        case 'slider': {
          const min = field.min ?? 0;
          const max = field.max ?? 100;
          const step = field.step ?? 1;
          const defaultValue = field.default ?? field.defaultValue ?? min;
          html += `<input type="range" id="${fieldId}" class="bbq-form-slider" name="${this.escape(field.name)}" min="${this.escape(String(min))}" max="${this.escape(String(max))}" step="${this.escape(String(step))}" value="${this.escape(String(defaultValue))}"${required} data-field-type="${fieldType}" />`;
          html += `<span class="bbq-form-slider-value" aria-live="polite">${this.escape(String(defaultValue))}</span>`;
          break;
        }
        case 'toggle': {
          const checked = field.defaultValue ? ' checked' : '';
          html += `<input type="checkbox" id="${fieldId}" class="bbq-form-toggle" name="${this.escape(field.name)}"${checked} data-field-type="${fieldType}" />`;
          break;
        }
        case 'datepicker': {
          const minDate = field.minDate ? ` min="${this.escape(field.minDate)}"` : '';
          const maxDate = field.maxDate ? ` max="${this.escape(field.maxDate)}"` : '';
          html += `<input type="date" id="${fieldId}" class="bbq-form-datepicker" name="${this.escape(field.name)}"${minDate}${maxDate}${required} data-field-type="${fieldType}" />`;
          break;
        }
        case 'multiselect':
          html += `<select id="${fieldId}" class="bbq-form-multiselect" name="${this.escape(field.name)}" multiple${required} data-field-type="${fieldType}">`;
          // Render options if provided
          if (field.options && Array.isArray(field.options)) {
            for (const option of field.options) {
              const escapedOption = this.escape(option);
              html += `<option value="${escapedOption}">${escapedOption}</option>`;
            }
          }
          html += `</select>`;
          break;
        case 'fileupload': {
          const accept = field.accept ? ` accept="${this.escape(field.accept)}"` : '';
          const maxBytes = field.maxBytes
            ? ` data-max-bytes="${this.escape(String(field.maxBytes))}"`
            : '';
          html += `<input type="file" id="${fieldId}" class="bbq-form-fileupload" name="${this.escape(field.name)}"${accept}${maxBytes}${required} data-field-type="${fieldType}" />`;
          break;
        }
        default:
          html += `<input type="text" id="${fieldId}" class="bbq-form-input" name="${this.escape(field.name)}"${required} data-field-type="${fieldType}" />`;
      }

      // Add validation hint if present
      if (field.validationHint) {
        html += `<span class="bbq-form-field-hint">${this.escape(field.validationHint)}</span>`;
      }

      html += '</div>';
    };

    const fields = Array.isArray(widget.fields) ? widget.fields : [];
    if (hasLayout) {
      for (const block of resolveFormLayout(fields, widget.layout, widget.action)) {
        const emphasis = block.priority ? ` bbq-form-group-${block.priority}` : '';
        if (block.kind === 'keyValue') {
          html += `<dl class="bbq-form-key-values${emphasis}">`;
          for (const row of block.rows) {
            html += `<dt>${this.escape(row.label)}</dt><dd>${this.escape(row.value)}</dd>`;
          }
          html += '</dl>';
        } else {
          html += `<div class="bbq-form-group bbq-form-group-${block.kind}${emphasis}">`;
          renderField(block.field);
          if (block.action) {
            html += `<button type="button" class="bbq-form-button bbq-form-field-action" data-action="${this.escape(block.action.name)}" data-action-type="field" data-action-field="${this.escape(block.field.name)}">${this.escape(block.action.label)}</button>`;
          }
          html += '</div>';
        }
      }
    } else {
      fields.forEach(renderField);
    }

    // Add validation message container (hidden by default)
    html +=
      '<div class="bbq-form-validation-message" style="display: none;">Please fill in all required fields before submitting.</div>';

    // Render form actions
    if (widget.actions && Array.isArray(widget.actions)) {
      html += '<div class="bbq-form-actions">';
      for (const formAction of widget.actions) {
        const actionLabel = this.escape(formAction.label);
        const actionType = this.escape(formAction.type);
        const buttonClass = formAction.type === 'submit' ? 'bbq-form-submit' : 'bbq-form-cancel';
        html += `<button type="button" class="bbq-form-button ${buttonClass}" data-action="${action}" data-action-type="${actionType}">${actionLabel}</button>`;
      }
      html += '</div>';
    }

    html += '</fieldset>';
    html += '</div>';

    return html;
  }

  private renderUnsupported(widget: ChatWidget): string {
    const type = this.escape(widget.type);
    return `<div class="bbq-widget bbq-unsupported" role="alert">Unsupported widget type: ${type}</div>`;
  }

  /**
   * Escape HTML content to prevent XSS attacks
   */
  private escape(value: string | undefined): string {
    if (this.customEscape) return this.customEscape(value);
    if (!value) return '';
    const map: Record<string, string> = {
      '&': '&amp;',
      '<': '&lt;',
      '>': '&gt;',
      '"': '&quot;',
      "'": '&#039;',
    };
    return value.replace(/[&<>"']/g, (char) => map[char]);
  }

  /**
   * Generate unique ID from action string
   */
  private generateId(action: string): string {
    if (this.customGenerateId) return this.customGenerateId(action);
    return `bbq-${this.escape(action).replace(/\s+/g, '-').toLowerCase()}`;
  }
}
