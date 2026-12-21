"""Exercise the portable host through two independent Python MCP sessions."""

import argparse
import asyncio
import tempfile
from pathlib import Path
from uuid import uuid4

from mcp import Client, StdioServerParameters
from mcp.types import TextContent


async def call(client: Client, name: str, **arguments) -> dict:
    result = await client.call_tool(name, arguments=arguments)
    if result.is_error or not result.structured_content:
        raise RuntimeError(f"{name} failed: {result.content}")
    if not any(isinstance(item, TextContent) and item.text for item in result.content):
        raise RuntimeError(f"{name} omitted its text fallback")
    return result.structured_content


async def exercise(dll: Path, db: Path) -> None:
    server = StdioServerParameters(
        command="dotnet",
        args=[str(dll)],
        env={"CHATWIDGETS_DB": str(db), "Logging__LogLevel__Default": "Warning"},
    )
    workflow = "damaged-shipment"
    async with Client(server, read_timeout_seconds=20) as first:
        available = await call(first, "list_workflows")
        if workflow not in available["workflows"]:
            raise RuntimeError("The shipment workflow is unavailable")
        initial = await call(first, "start_workflow", workflow=workflow)
        interaction = initial["id"]
        preview = await call(first, "preview_outcomes", id=interaction)
        if not preview["step"]["preview"]["outcomes"]:
            raise RuntimeError("No outcomes available for rehearsal")
        print(f"Started {interaction} and previewed outcomes.")

    if not db.is_file():
        raise RuntimeError("The host did not create the temporary database")

    # A new .NET process must recover the same workflow using only its ID.
    async with Client(server, read_timeout_seconds=20) as second:
        current = await call(second, "inspect_workflow", id=interaction)
        if current != initial:
            raise RuntimeError("Rehearsal or restart changed the workflow")
        transition = {
            "id": interaction,
            "revision": current["revision"],
            "requestId": uuid4().hex,
            "action": "credit",
        }
        pending = await call(second, "resume_workflow", **transition)
        replay = await call(second, "resume_workflow", **transition)
        if replay != pending or pending["status"] != "awaiting_approval":
            raise RuntimeError("Credit request did not replay the same pending decision")
        blocked = await second.call_tool(
            "resume_workflow",
            arguments={
                "id": interaction,
                "revision": pending["revision"],
                "requestId": uuid4().hex,
                "action": "approve",
            },
        )
        if not blocked.is_error or (blocked.structured_content or {}).get("code") != "approval_required":
            raise RuntimeError("The MCP client must not be allowed to approve")
        if await call(second, "inspect_workflow", id=interaction) != pending:
            raise RuntimeError("A rejected approval changed the workflow")
        print("Resumed after restart. Retry was idempotent and agent approval was blocked.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("dll", type=Path, help="Path to BbQ.ChatWidgets.Sample.Portable.dll")
    dll = parser.parse_args().dll.resolve(strict=True)
    with tempfile.TemporaryDirectory(prefix="chatwidgets-") as directory:
        asyncio.run(exercise(dll, Path(directory).resolve() / "smoke.sqlite"))
