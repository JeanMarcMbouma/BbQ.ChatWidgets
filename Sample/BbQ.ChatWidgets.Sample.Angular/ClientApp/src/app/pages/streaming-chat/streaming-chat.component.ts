import { WorkflowWizardComponent } from '../../components/workflow-wizard.component';
import { Component, OnInit, Output, EventEmitter, signal, effect } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { StreamingChatService } from '../../services/streaming-chat.service';
import { WidgetRendererComponent } from '../../components/widget-renderer/widget-renderer.component';
import { WidgetGenerationNoticeComponent } from '../../components/widget-generation-notice.component';

@Component({
  selector: 'app-streaming-chat',
  standalone: true,
  imports: [CommonModule, FormsModule, WidgetRendererComponent, WidgetGenerationNoticeComponent, WorkflowWizardComponent],
  templateUrl: './streaming-chat.component.html',
  styleUrls: ['../shared-chat-styles.css']
})
export class StreamingChatComponent implements OnInit {
  input = signal('');
  persona = signal('');
  requireWidgets = signal(true);
  @Output() navigateBack = new EventEmitter<void>();
  
  constructor(public streamingService: StreamingChatService) {
    effect(() => {
      const messages = this.streamingService.messages();
      if (messages.length > 0) {
        setTimeout(() => this.scrollToBottom(), 100);
      }
    });
  }

  ngOnInit() {
    this.streamingService.clearMessages();
  }

  async sendMessage() {
    const text = this.input();
    if (!text.trim() || this.streamingService.isStreaming()) return;
    
    this.input.set('');
    await this.streamingService.sendStreamingMessage(text, '/api/chat/stream/message', this.persona(), this.requireWidgets());
  }

  handleKeyDown(event: KeyboardEvent) {
    if (event.key === 'Enter' && !this.streamingService.isStreaming()) {
      this.sendMessage();
    }
  }

  handleWidgetAction(event: { actionName: string; payload: any }) {
    console.log('Widget action triggered:', event.actionName, event.payload);
    // Handle widget actions if needed
  }

  readonly handleWorkflowAction = (action: string, payload: Record<string, string>) =>
    this.streamingService.sendWorkflowChoice(action, payload);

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
