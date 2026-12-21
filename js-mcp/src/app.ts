import { App } from '@modelcontextprotocol/ext-apps';
import { createInteractionView, type ToolResult } from './index.js';

const root = document.getElementById('root')!;
const app = new App({ name: 'ChatWidgets', version: '1.5.0-preview.1' });
let view: ReturnType<typeof createInteractionView> | undefined;
app.ontoolresult = (result) => {
  view ??= createInteractionView(
    root,
    app.getHostCapabilities()?.serverTools
      ? async (name, args) => (await app.callServerTool({ name, arguments: args })) as ToolResult
      : undefined
  );
  view.show(result as ToolResult);
};
app.onhostcontextchanged = (context) => {
  if (context.theme) document.documentElement.style.colorScheme = context.theme;
};
app
  .connect()
  .then(() => {
    document.documentElement.style.colorScheme = app.getHostContext()?.theme ?? 'light dark';
  })
  .catch(() => {
    root.textContent = 'Unable to connect. Use the tool’s text result to continue.';
  });
