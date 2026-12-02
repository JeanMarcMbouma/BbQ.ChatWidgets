import { mergeWorkflowSteps, type WorkflowStepState } from '@bbq-chat/widgets';
import { damagedShipmentRenderers } from './damagedShipmentRenderers';
import { WorkflowWizard } from '../components/WorkflowWizard';
import { useState, useEffect, useRef, useCallback } from 'react';
import { ChatMessage } from '../types';
import { WidgetRenderer } from '../components/WidgetRenderer';
import { WidgetGenerationNotice } from '../components/WidgetGenerationNotice';
import '../styles/BasicChat.css';

const damagedShipmentAction = 'review_damaged_shipment';

const orderCancellationPrompt =
  'Show this fictional order review as one workflow widget. Use the following demo graph exactly, including the null input labels on both opening buttons and all four steps. {"type":"workflow","steps":[{"content":"Order DEMO-1042 has not shipped and qualifies for a £48.00 refund.","choices":[{"label":"Keep order","next":1,"inputLabel":null},{"label":"Review refund","next":2,"inputLabel":null}],"hint":null},{"content":"Order kept. The demo review is complete.","choices":[],"hint":null},{"content":"Review the £48.00 refund and enter a cancellation reason.","choices":[{"label":"Confirm demo cancellation","next":3,"inputLabel":"Cancellation reason"}],"hint":null},{"content":"Demo cancellation and refund reviewed.","choices":[],"hint":null}],"label":"Order cancellation and refund review","action":"start_workflow"}';

interface BasicChatPageProps {
  onBack: () => void;
}

export function BasicChatPage({ onBack }: BasicChatPageProps) {
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [workflows, setWorkflows] = useState<WorkflowStepState[]>([]);
  const [input, setInput] = useState('');
  const [persona, setPersona] = useState('');
  const [requireWidgets, setRequireWidgets] = useState(true);
  const [isLoading, setIsLoading] = useState(false);
  const [threadId, setThreadId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const messagesEndRef = useRef<HTMLDivElement>(null);

  const scrollToBottom = useCallback(() => {
    messagesEndRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, []);

  useEffect(() => {
    scrollToBottom();
  }, [messages, scrollToBottom]);

  async function requestTurn(endpoint: string, body: Record<string, unknown>) {
    const isAction = endpoint.endsWith('/action');
    setIsLoading(true);
    setError(null);

    try {
      const response = await fetch(endpoint, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body)
      });

      if (!response.ok) {
        throw new Error(`HTTP ${response.status}`);
      }

      const data = await response.json();
      if (data.threadId) {
        setThreadId(data.threadId);
      }

      if (data.workflows?.length) {
        setWorkflows(current => mergeWorkflowSteps(current, data.workflows));
        if (isAction || (!data.content && !data.widgets?.length)) return;
      }

      const assistantMessage: ChatMessage = {
        id: crypto.randomUUID(),
        role: 'assistant',
        content: data.content,
        widgets: data.widgets,
        widgetGeneration: data.widgetGeneration,
        timestamp: new Date()
      };
      setMessages(prev => [...prev, assistantMessage]);
    } catch (err) {
      const message = err instanceof Error ? err.message : 'Unknown error';
      setError(`Failed to ${isAction ? 'send action' : 'get response'}: ${message}`);
    } finally {
      setIsLoading(false);
    }
  }

  function handleSendMessage(text: string, includeWidget = requireWidgets, displayText = text) {
    if (!text.trim() || isLoading) return;

    const userMessage: ChatMessage = {
      id: crypto.randomUUID(),
      role: 'user',
      content: displayText,
      timestamp: new Date()
    };
    setMessages(prev => [...prev, userMessage]);
    setInput('');
    return requestTurn('/api/chat/message', {
      message: text,
      requireWidgets: includeWidget,
      threadId,
      persona: persona.trim() || null
    });
  }

  function handleWidgetAction(action: string, payload: unknown) {
    const isSample = action.startsWith('sample.damage/');
    if (isSample || action.startsWith('bbq.workflow/')) {
      if (threadId && !isLoading) {
        const choicePayload = typeof payload === 'object' && payload !== null ? payload : {};
        return requestTurn('/api/chat/action', isSample
          ? { action: damagedShipmentAction, payload: { ...choicePayload, choice: action }, threadId }
          : { action, payload, threadId });
      }
      return;
    }
    console.log(`Widget action: ${action}`, payload);
  }

  return (
    <div className="page basic-chat-page">
      <div className="page-header">
        <button className="back-button" onClick={onBack}>← Back</button>
        <h1>💬 Basic Chat</h1>
        <div className="thread-info">
          {threadId && <span className="thread-id">Thread: {threadId.slice(0, 8)}...</span>}
        </div>
      </div>

      <div className="chat-container">
        <div className="messages-list">
          {messages.length === 0 && !isLoading && (
            <div className="demo-welcome">
              <span className="welcome-mark" aria-hidden="true">B</span>
              <h2>Start a conversation</h2>
              <p>Ask a question or try “Show me a button labelled Say hello with action greet.”</p>
            </div>
          )}
          {messages.map(msg => (
            <div key={msg.id} className={`message ${msg.role}`}>
              <div className="message-content">
                <p>{msg.content}</p>
                <WidgetGenerationNotice outcome={msg.widgetGeneration} />
                {msg.widgets && msg.widgets.length > 0 && (
                  <WidgetRenderer 
                    widgets={msg.widgets}
                    onWidgetAction={handleWidgetAction}
                  />
                )}
              </div>
              <span className="timestamp">{msg.timestamp.toLocaleTimeString()}</span>
            </div>
          ))}
          {isLoading && (
            <div className="message assistant loading">
              <div className="spinner"></div>
              <p>Thinking...</p>
            </div>
          )}
          <div ref={messagesEndRef} />
        </div>

        {error && <div className="error-message">{error}</div>}

        <button type="button" className="send-button" disabled={isLoading}
          onClick={() => handleSendMessage(orderCancellationPrompt, true, 'Review cancellation and refund for order DEMO-1042.')}>
          Order cancellation and refund review
        </button>
        <button type="button" className="send-button" disabled={isLoading}
          onClick={() => requestTurn('/api/chat/action', { action: damagedShipmentAction, payload: {}, threadId })}>
          Damaged shipment review
        </button>
        {workflows.map(step => (
          <WorkflowWizard key={step.id} step={step} onAction={handleWidgetAction} rendererOptions={damagedShipmentRenderers} />
        ))}
        <div className="input-area">
          <label><input type="checkbox" checked={requireWidgets} onChange={event => setRequireWidgets(event.target.checked)} /> Include a widget</label>
          <input
            type="text"
            value={persona}
            onChange={(e) => setPersona(e.target.value)}
            disabled={isLoading}
            placeholder="Optional persona (blank = default)"
            className="chat-input"
          />
          <input
            type="text"
            value={input}
            onChange={(e) => setInput(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter' && !isLoading) {
                handleSendMessage(input);
              }
            }}
            disabled={isLoading}
            placeholder="Type a message..."
            className="chat-input"
          />
          <button
            onClick={() => handleSendMessage(input)}
            disabled={isLoading || !input.trim()}
            className="send-button"
          >
            {isLoading ? 'Sending...' : 'Send'}
          </button>
        </div>
      </div>

      <div className="scenario-info">
        <h3>About This Scenario</h3>
        <p>
          <strong>Basic Chat</strong> demonstrates the traditional request-response pattern. 
          Send a message and receive the complete response with any embedded widgets.
        </p>
        <ul>
          <li>Endpoint: POST /api/chat/message</li>
          <li>Response: Complete ChatTurn with all widgets</li>
          <li>Best for: Simple interactions, form submissions</li>
        </ul>
      </div>
    </div>
  );
}

export default BasicChatPage;
