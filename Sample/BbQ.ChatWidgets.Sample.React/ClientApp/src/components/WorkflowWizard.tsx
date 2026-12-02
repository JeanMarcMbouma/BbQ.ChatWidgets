import { useEffect, useRef } from 'react';
import { renderWorkflowWizard, type WorkflowStepState, type WorkflowRendererOptions } from '@bbq-chat/widgets';

interface WorkflowWizardProps {
  step: WorkflowStepState;
  rendererOptions?: WorkflowRendererOptions;
  onAction: (action: string, payload: Record<string, string>) => void | Promise<void>;
}

export function WorkflowWizard({ step, onAction, rendererOptions }: WorkflowWizardProps) {
  const host = useRef<HTMLDivElement>(null);
  const action = useRef(onAction);

  useEffect(() => {
    action.current = onAction;
  }, [onAction]);

  useEffect(() => {
    if (host.current) {
      renderWorkflowWizard(host.current, step, (id, payload) => action.current(id, payload), rendererOptions);
    }
  }, [step, rendererOptions]);

  return <div ref={host} />;
}
