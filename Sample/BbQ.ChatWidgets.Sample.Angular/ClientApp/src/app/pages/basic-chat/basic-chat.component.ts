import { damagedShipmentRenderers } from './damaged-shipment-renderers';
import { WorkflowWizardComponent } from '../../components/workflow-wizard.component';
import { Component, OnInit, OnDestroy, Output, EventEmitter, signal, effect } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ChatService } from '../../services/chat.service';
import { WidgetRendererComponent } from '../../components/widget-renderer/widget-renderer.component';
import { WidgetGenerationNoticeComponent } from '../../components/widget-generation-notice.component';

const damagedShipmentAction = 'review_damaged_shipment';

const orderCancellationPrompt =
  'Show this fictional order review as one workflow widget. Use the following demo graph exactly, including the null input labels on both opening buttons and all four steps. {"type":"workflow","steps":[{"content":"Order DEMO-1042 has not shipped and qualifies for a £48.00 refund.","choices":[{"label":"Keep order","next":1,"inputLabel":null},{"label":"Review refund","next":2,"inputLabel":null}],"hint":null},{"content":"Order kept. The demo review is complete.","choices":[],"hint":null},{"content":"Review the £48.00 refund and enter a cancellation reason.","choices":[{"label":"Confirm demo cancellation","next":3,"inputLabel":"Cancellation reason"}],"hint":null},{"content":"Demo cancellation and refund reviewed.","choices":[],"hint":null}],"label":"Order cancellation and refund review","action":"start_workflow"}';

@Component({
  selector: 'app-basic-chat',
  standalone: true,
  imports: [CommonModule, FormsModule, WidgetRendererComponent, WidgetGenerationNoticeComponent, WorkflowWizardComponent],
  templateUrl: './basic-chat.component.html',
  styleUrls: ['../shared-chat-styles.css', './basic-chat.component.css']
})
export class BasicChatComponent implements OnInit, OnDestroy {
  readonly workflowRenderers = damagedShipmentRenderers;
  input = signal('');
  persona = signal('');
  requireWidgets = signal(true);
  @Output() navigateBack = new EventEmitter<void>();
  
  constructor(public chatService: ChatService) {
    // Auto-scroll effect
    effect(() => {
      const messages = this.chatService.messages();
      if (messages.length > 0) {
        setTimeout(() => this.scrollToBottom(), 100);
      }
    });
  }

  ngOnInit() {
    this.chatService.clearMessages();
  }

  ngOnDestroy() {
    // Optionally clear messages on destroy
  }

  async sendMessage() {
    const text = this.input();
    if (!text.trim() || this.chatService.isLoading()) return;
    
    this.input.set('');
    await this.chatService.sendMessage(text, '/api/chat/message', this.persona(), this.requireWidgets());
  }

  handleKeyDown(event: KeyboardEvent) {
    if (event.key === 'Enter' && !this.chatService.isLoading()) {
      this.sendMessage();
    }
  }

  startOrderCancellationReview() {
    if (this.chatService.isLoading()) return;
    return this.chatService.sendMessage(
      orderCancellationPrompt, '/api/chat/message', this.persona(), true,
      'Review cancellation and refund for order DEMO-1042.'
    );
  }

  startDamagedShipmentReview() {
    if (this.chatService.isLoading()) return;
    return this.chatService.sendAction(damagedShipmentAction, {});
  }

  async handleWidgetAction(event: { actionName: string; payload: unknown }) {
    if (event.actionName.startsWith('bbq.workflow/')) {
      if (this.chatService.threadId() && !this.chatService.isLoading()) {
        await this.handleWorkflowAction(event.actionName, event.payload);
      }
      return;
    }
    console.log('Widget action triggered:', event.actionName, event.payload);
  }

  readonly handleWorkflowAction = async (action: string, payload: unknown) => {
    if (this.chatService.threadId() && !this.chatService.isLoading()) {
      if (action.startsWith('sample.damage/')) {
        const choicePayload = typeof payload === 'object' && payload !== null ? payload : {};
        await this.chatService.sendAction(damagedShipmentAction, { ...choicePayload, choice: action });
      } else {
        await this.chatService.sendAction(action, payload);
      }
    }
  };

  private scrollToBottom() {
    const element = document.querySelector('.messages-list');
    if (element) {
      element.scrollTop = element.scrollHeight;
    }
  }

  handleBack() {
    this.navigateBack.emit();
  }
}
