---
name: unity-mcp
description: 在本机做任何 Unity 相关操作（场景、GameObject、组件、材质、Prefab、脚本、Console、Play Mode、测试、构建）之前使用；也用于排查 CoplayDev MCP for Unity / Unity 官方 Assistant MCP 的连接、端口、工具缺失问题。触发词：Unity、MCP、连接、测试连接、mcp__unity、mcp__pico_unity、CoplayDev、relay、场景层级。
---

# Unity 双 MCP 工作流

本机有**两套互不相干**的 Unity MCP 后端。不要凭 Unity 版本猜，先用体检脚本确认哪套活着。

## 0. 每次 Unity 任务的第一步

```powershell
node "E:\unityprojects\CampusVRCoreMigration\tools\dsh-unity-mcp-kit\scripts\unity-status.mjs"
```

- 想拿机器可读结果就加 `--json`。
- 脚本只读状态，不启动 Unity、不写文件，1 秒左右返回。
- 体检结果只在本会话内有效；工具调用失败或用户切换编辑器后重跑一次。

按输出选择后端：

| 体检结果 | 用哪套 | 工具前缀 |
|---|---|---|
| `CoplayDev ... [UP N tools]` | CoplayDev MCP for Unity | `mcp__unity__*` |
| `官方 MCP ... live≥1` | Unity 官方 Assistant | `mcp__pico_unity__*`（以 profile 里实际 serverName 为准） |
| 两套都可用 | 优先与当前项目匹配的那套；深度编辑用 CoplayDev | 先读后写 |
| 都不可用 | 不要调用任何 Unity 工具；直接告诉用户要打开哪个编辑器/点哪个按钮 | — |

## 1. 两套后端

### CoplayDev MCP for Unity（社区，MIT）

- Unity 包：`com.coplaydev.unity-mcp`（git URL，装在该项目的 `Packages/manifest.json`）。
- 传输：Streamable HTTP，端点 `http://127.0.0.1:8080/mcp`（**以 Unity 的 MCP for Unity 窗口显示的 URL 为准**）。
- 特点：工具多（场景/GameObject/组件/材质/Prefab/脚本/测试/Console/菜单等），支持多实例、工具分组、Roslyn 校验。
- 工具前缀：`mcp__unity__*`。
- 没有“批准”步骤；但 Unity 编辑器必须开着、MCP 服务必须运行。

### Unity 官方 Assistant MCP（first-party）

- Unity 包：`com.unity.ai.assistant`；relay 在 `%USERPROFILE%\.unity\relay\relay_win.exe`。
- 传输：stdio（`relay_win.exe --mcp`）+ 每个编辑器的命名管道（`~/.unity/mcp/connections/*.json`）。
- 特点：官方维护、工具由 `[McpTool]` 注册、有连接审批；工具数量/命名随包和项目变化。
- 工具前缀：`mcp__pico_unity__*`（pico-cli 默认 serverName；profile 改过名就按实际）。
- 必须满足：编辑器装有 `com.unity.ai.assistant` → `Edit > Project Settings > AI > Unity MCP Server` 处于 **Started** → 客户端出现在 **Pending Connections** 里并点 **Allow**。
- 注意：Assistant 2.20 起官方文档把 MCP server 标为 deprecated，推荐 Unity CLI；新项目优先考虑 CoplayDev，旧项目保持现状。

## 2. 6666 端口的坑（本机已踩过）

本机 Unity 的 MCP for Unity 曾把 HTTP URL 设成 `http://127.0.0.1:6666`。**6665–6669 是 WHATWG Fetch 的禁用端口段**：TCP 能连，但 Node 的全局 `fetch`（undici，DSH MCP 客户端底层）直接报 `bad port` / `fetch failed`。

- 体检会把它标成 `TCP only — bad port`。
- 修复：Unity 的 MCP for Unity 窗口改成 `http://127.0.0.1:8080`；DSH profile 的 `mcp-unity` 行同步改成 `http://127.0.0.1:8080/mcp`。
- 不要用 `netstat`/`Test-NetConnection` 的“端口通”来证明 MCP 可用；以体检的 `connected` 为准。

## 3. 调用约定

1. 先做只读检查（`read_console`、场景层级、`get_*`），确认连的是**用户当前项目**，再写。
2. 写操作（增删 GameObject/组件、保存场景/Prefab、切 Play Mode、跑测试）先说明影响；项目在 git 下时提醒可回滚。
3. 工具名以 `tools/list` 实际返回为准；不同版本会改名。不要凭记忆硬编码不存在的工具名。
4. 慢操作（编译、进 Play Mode、跑测试）用大超时；CoplayDev 行已配 `toolCallTimeoutMs: 180000`。
5. Unity 没开时，CoplayDev 的请求可能进队列后超时；不要连续重试，先体检。

## 4. 两套都可用时怎么选

- 当前项目装了 `com.coplaydev.unity-mcp` → 优先 `mcp__unity__*`（工具全、迭代快）。
- 当前项目只装了 `com.unity.ai.assistant` → 用官方。
- 两个包都装：深度编辑用 CoplayDev；只读检查/需要官方审批链时用官方。
- 两套连到不同项目时，**以体检里的 `project` 字段为准**，不要跨项目操作。

## 5. 连接失败时对用户说什么

不要写“连接失败，请重试”。给出可执行的一步：

| 体检现象 | 让用户做什么 |
|---|---|
| CoplayDev 8080 closed | 打开对应 Unity 项目；`Window > MCP for Unity` 确认服务 Running |
| CoplayDev 6666 TCP only | 在 MCP for Unity 窗口把 URL 改成 `http://127.0.0.1:8080`，保存并重启服务 |
| 官方 relay missing | 打开装有 `com.unity.ai.assistant` 的编辑器，它会重装 relay |
| 官方 bridges 有记录但 dead/closed | 打开对应项目；`Project Settings > AI > Unity MCP Server` 点 Start，Pending Connections 里 Allow |
| 两套都不可用 | 问用户要操作哪个项目，只打开那一个编辑器 |

## 6. 给新 profile 补 MCP 行

`web` profile 已有两行；`desktop` 或新 profile 需要时，把下面片段加到
`%USERPROFILE%\.dsh\profiles\<profile>\cordis.patch.yml`：

```yaml
- insert:
    - id: mcp-unity
      name: '@deepseek-ai/dsh-mcp-client'
      config:
        serverName: unity
        transport: streamable-http
        url: http://127.0.0.1:8080/mcp
        toolCallTimeoutMs: 180000
    - id: mcp-pico-unity
      name: '@deepseek-ai/dsh-mcp-client'
      config:
        serverName: pico_unity
        transport: stdio
        command: 'C:\Users\weitongtong\.unity\relay\relay_win.exe'
        args: ['--mcp']
```

`serverName` 在同一 profile 内必须唯一；重复会导致后加载的行失败。

## 7. 常驻规则从哪来

`tools/dsh-unity-mcp-kit` 是 DSH bundle：装进 profile 后会给每个新会话注入一段精简版规则（两套后端、体检命令、不许让用户重写提示词）。本 skill 是项目级详细版；两者冲突时以体检结果和本 skill 的操作为准。

## 8. 参考

- 两套 MCP 的差异与选型：`docs/unity-mcp-comparison.md`
- 体检脚本：`tools/dsh-unity-mcp-kit/scripts/unity-status.mjs`
- CoplayDev 文档：https://coplaydev.github.io/unity-mcp/
- 官方 MCP 排错：https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.20/manual/troubleshoot/unity-mcp-troubleshooting.html
