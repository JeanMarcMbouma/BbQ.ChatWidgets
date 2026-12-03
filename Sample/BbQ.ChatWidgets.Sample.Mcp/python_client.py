"""Request a simulated ChatWidgets refund review from a Python MCP client."""

import asyncio
from pathlib import Path

from mcp import Client, StdioServerParameters
from mcp.types import TextContent, TextResourceContents


SERVER = Path(__file__).with_name("server.mjs").resolve()
TOOL = "refund_demo_review"
APP_MIME_TYPE = "text/html;profile=mcp-app"


async def main() -> None:
    if not SERVER.with_name("dist").joinpath("refund.html").is_file():
        raise SystemExit("Build the Node demo first: npm ci --ignore-scripts && npm run build")

    server = StdioServerParameters(command="node", args=[str(SERVER)])
    async with Client(server, read_timeout_seconds=10) as client:
        # The MCP host uses this metadata to find the same UI as the React sample.
        tools = await client.list_tools()
        tool = next((tool for tool in tools.tools if tool.name == TOOL), None)
        ui = tool.meta.get("ui") if tool and tool.meta else None
        uri = ui.get("resourceUri") if isinstance(ui, dict) else None
        if not isinstance(uri, str) or not uri.startswith("ui://"):
            raise RuntimeError("The refund review tool did not advertise an MCP App.")

        resource = await client.read_resource(uri)
        if not any(
            isinstance(entry, TextResourceContents)
            and str(entry.uri) == uri
            and entry.mime_type == APP_MIME_TYPE
            for entry in resource.contents
        ):
            raise RuntimeError("The server did not return the expected MCP App HTML.")

        # Call only the review tool. This client does not render or approve anything.
        result = await client.call_tool(TOOL, arguments={})
        if result.is_error:
            raise RuntimeError("The server rejected the simulated review.")
        summary = next((part.text for part in result.content if isinstance(part, TextContent)), None)
        data = result.structured_content or {}
        step = data.get("step")
        if not summary or not isinstance(step, dict) or not isinstance(step.get("choices"), list):
            raise RuntimeError("The review did not include the text and widget data.")

        print(summary)
        print("Available choices:", ", ".join(choice["label"] for choice in step["choices"]))
        print("MCP App:", uri)


if __name__ == "__main__":
    asyncio.run(main())
