# AGENTS.md（项目级说明，每个新会话自动加载）

## Unity / MCP 约定（先读这一节）

- 本机同时有两套 Unity MCP，工具前缀不同：
  - `mcp__unity__*`：CoplayDev **MCP for Unity**（Streamable HTTP，`http://127.0.0.1:8080/mcp`）。
  - `mcp__pico_unity__*`：Unity 官方 **Assistant MCP**（stdio `relay_win.exe --mcp` + 命名管道）。
- **开始任何 Unity 操作前**先运行：

  ```powershell
  node "E:\unityprojects\CampusVRCoreMigration\tools\dsh-unity-mcp-kit\scripts\unity-status.mjs"
  ```

  按体检结果选择 `connected` 的后端，不要凭 Unity 版本猜。

- 端口 `6665–6669`（含 `6666`）是 WHATWG Fetch 的禁用端口段：TCP 能通，但 DSH 的 Node MCP 客户端会报 `bad port`。Unity 的 MCP for Unity 必须用 `8080`。
- 后端不可用时，直接指出要打开哪个编辑器、点哪个 `Start` / `Allow`；**不要要求用户重写项目说明或重新粘贴 MCP 配置**，也不要在同一状态上反复重试。
- 详细工作流：`.dsh/skills/unity-mcp/SKILL.md`
- 两套 MCP 的差异与选型：`docs/unity-mcp-comparison.md`
