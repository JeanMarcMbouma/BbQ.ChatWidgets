import { WidgetRenderer } from "@bbq-chat/widgets-react";
import type { PlaygroundExample } from "./examples";

export default function InvoiceLayoutPreview({
  example,
  onResult,
}: {
  example: PlaygroundExample;
  onResult: (result: string) => void;
}) {
  return (
    <WidgetRenderer
      widgets={example.widgets}
      onWidgetAction={(action, payload) =>
        onResult(example.result(action, payload as Record<string, unknown>))
      }
    />
  );
}
