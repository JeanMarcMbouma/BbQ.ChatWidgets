# ChatWidgets agent skills

Copy the desired folder including its `SKILL.md` into a skills directory supported by your harness. For Codex a repository can use `.agents/skills/`. Check your host's skill discovery settings before installing. These are portable instructions and require no special access or authentication.

| Skill | Example request |
| --- | --- |
| [Development](chatwidgets-development/SKILL.md) | Add a registered form action to this Blazor page. |
| [MCP](chatwidgets-mcp/SKILL.md) | Discover the widget schema and display an order progress bar. |
| [Workflows](chatwidgets-workflows/SKILL.md) | Inspect this ID and compare its outcomes without submitting anything. |
| [Reporting](chatwidgets-reporting/SKILL.md) | Add an account-scoped grid with server paging. |
| [Testing](chatwidgets-testing/SKILL.md) | Verify the Python-to-Blazor decision handoff. |

Connect the [portable server](../Sample/BbQ.ChatWidgets.Sample.Portable/README.md) separately for tool-driven tasks. Skills cannot grant an agent permission to approve a decision.
