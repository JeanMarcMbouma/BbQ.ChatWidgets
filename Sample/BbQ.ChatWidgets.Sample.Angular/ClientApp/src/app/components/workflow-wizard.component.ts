import { AfterViewInit, Component, ElementRef, Input, OnChanges } from '@angular/core';
import { renderWorkflowWizard, type WorkflowStepState, type WorkflowRendererOptions } from '@bbq-chat/widgets';

@Component({
  selector: 'app-workflow-wizard',
  standalone: true,
  template: '',
  host: { style: 'display: block' }
})
export class WorkflowWizardComponent implements AfterViewInit, OnChanges {
  @Input() rendererOptions?: WorkflowRendererOptions;
  @Input({ required: true }) step!: WorkflowStepState;
  @Input({ required: true }) onAction!: (action: string, payload: Record<string, string>) => Promise<void>;

  constructor(private element: ElementRef<HTMLElement>) {}

  ngAfterViewInit() { this.render(); }

  ngOnChanges() {
    if (this.element.nativeElement.shadowRoot) this.render();
  }

  private render() {
    renderWorkflowWizard(this.element.nativeElement, this.step, this.onAction, this.rendererOptions);
  }
}
