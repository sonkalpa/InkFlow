# MCP Connections

> **Project:** InkFlow · **Status:** None configured · **Updated:** 2026-12-19

InkFlow does not depend on Model Context Protocol servers at runtime. No MCP server,
credential, endpoint, or user-data transfer is configured for this repository. The agent
workflow may use tools provided by the developer's environment, but those are not product
integrations; see [INTEGRATIONS.md](INTEGRATIONS.md).

Before adding an MCP server for project work, document its specific benefit, version,
transport, scopes, and data exposure here. Do not expose notebook contents, user files, or
secrets. Keep optional MCP configuration out of the app and do not add it as a runtime
dependency. The current project agent configuration is summarized in [../AGENTS.md](../AGENTS.md).
