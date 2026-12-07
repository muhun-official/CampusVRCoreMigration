# dsh-unity-mcp-kit

给 DeepSeek Harness 的 **Unity 双 MCP 常驻助手**：装一次，之后每个新窗口（新会话）都自动知道本机两套 Unity MCP 的存在、端点、工具前缀和体检命令，不再需要你重写提示词，也不需要你手动说“帮我连一下测试”。

适用：**DSH Web（`dsh web`）和 DSH Desktop（`dsh --profile desktop`）两个版本**——它只依赖 Host 的 `systemPrompt` 服务，没有 Client 代码、没有 npm 依赖、没有构建步骤。

---

## 它解决什么

你的现状：

- 机器上同时有 Unity 6（国内）和 Unity 2022（国际）；
- 两套互不相干的 MCP：
  - CoplayDev `unity-mcp`（社区，HTTP）；
  - Unity 官方 Assistant MCP（`com.unity.ai.assistant`，stdio relay + 命名管道）；
- 每开一个新 DSH 窗口，都要重新交代背景、再让 Agent 连一次、测一次。

装了这个 bundle 之后：

1. 每个新会话的系统提示词里自动出现一段约 300 token 的「Unity 环境」规则：
   - 两套后端的工具前缀（`mcp__unity__*` / `mcp__pico_unity__*`）与端点；
   - **开始 Unity 操作前必须先跑体检**，按结果选后端，不许凭 Unity 版本猜；
   - 后端不可用时只报告「该开哪个编辑器、点哪个 Start/Allow」，**不许让用户重写提示词**。
2. 体检脚本是零依赖的 Node 脚本，1 秒内返回：
   - CoplayDev HTTP 是否在监听、MCP 握手是否成功、工具数量；
   - 官方 relay 是否存在、每个编辑器的 bridge 管道是否还活着；
   - 当前 Unity 项目装了哪个 MCP 包；
   - 明确的结论和下一步操作。

---

## 重要：6666 端口连不上不是你的错觉

本机 Unity 的 **MCP for Unity** 窗口里，HTTP URL 目前是 `http://127.0.0.1:6666`（Unity EditorPrefs 键 `MCPForUnity.HttpUrl` 的值）。这个端口 **TCP 能连**，但 **Node 的全局 `fetch`（undici）会直接拒绝 6665–6669 端口**，报 `TypeError: fetch failed`，底层原因是 `bad port`。而 DSH 的 `@deepseek-ai/dsh-mcp-client` 的 Streamable HTTP 传输正是用这个 `fetch`。

所以：

- 用 `Test-NetConnection` / `netstat` 看 6666 是“通的”；
- 但 DSH 里 `mcp__unity__*` 永远出不来，或者每次都要重连；
- 这不是配置写错，是端口撞上了 Fetch 规范的禁用端口段。

**修复（两处都要改）：**

1. Unity → `Window → MCP for Unity`（或 MCP for Unity 窗口）→ 把 HTTP URL 从
   `http://127.0.0.1:6666` 改成 `http://127.0.0.1:8080`，保存/重启 MCP 服务。
2. DSH profile 里把 `mcp-unity` 行的 `url` 改成 `http://127.0.0.1:8080/mcp`。

体检脚本会同时探测 8080 和 6666，并把 6666 标成 `TCP only — bad port`，方便你确认。

---

## 安装

### 1. 装 bundle（两个 profile 各装一次）

Web 侧边栏 → **Plugins** → **Add plugin** → 填本目录的绝对路径：

```
E:\unityprojects\CampusVRCoreMigration\tools\dsh-unity-mcp-kit
```

安装后启用 `dsh-unity-mcp-kit`。桌面版对 `desktop` profile 重复一次（Plugins 页在桌面版同样有；或用 CLI）：

```powershell
dsh plugin --profile web add "E:\unityprojects\CampusVRCoreMigration\tools\dsh-unity-mcp-kit"
dsh plugin --profile desktop add "E:\unityprojects\CampusVRCoreMigration\tools\dsh-unity-mcp-kit"
```

> 本 bundle 是纯 Host 插件，安装后 HMR 会直接生效；不需要重启。若安装器提示需要重启，重启一次即可。

### 2. 确认 profile 里有 MCP 行

bundle **不负责**改 MCP 连接（端点因机器/项目而异），只负责“知道并检查”。Web profile 目前已经有 `mcp-unity` 和 `mcp-pico-unity` 两行；把 `mcp-unity` 的 URL 改成 8080 即可：

```yaml
- insert:
    - id: mcp-unity
      name: '@deepseek-ai/dsh-mcp-client'
      config:
        serverName: unity
        transport: streamable-http
        url: http://127.0.0.1:8080/mcp
        toolCallTimeoutMs: 180000
        reconnect:
          maxAttempts: 1000

    - id: mcp-pico-unity
      name: '@deepseek-ai/dsh-mcp-client'
      config:
        serverName: pico_unity
        transport: stdio
        command: 'C:\Users\weitongtong\.unity\relay\relay_win.exe'
        args: ['--mcp']
```

如果某个 profile（例如 `desktop`）还没有这两行，把上面的片段追加到
`%USERPROFILE%\.dsh\profiles\<profile>\cordis.patch.yml`，或在 Plugins 页安装一个只含这两行的配置型 bundle。

> `serverName` 必须唯一。同一 profile 里不要同时存在两个 `serverName: unity` 的行，否则后加载的那条会失败。

### 3. 验证

```powershell
node "E:\unityprojects\CampusVRCoreMigration\tools\dsh-unity-mcp-kit\scripts\unity-status.mjs"
```

- Unity 没开：`无可用后端` + 明确提示；
- CoplayDev 在 8080 且正常：`CoplayDev http://127.0.0.1:8080/mcp [UP N tools]`；
- 官方 MCP 正常：`live=1` 且对应项目的 `editor=alive pipe=open`。

然后在**新窗口**里直接说「看下当前场景」，Agent 应先跑体检、再调 `mcp__unity__*`，不再问你要背景。

---

## 配置（可选）

`cordis.patch.yml` 里可以给插件传 config：

```yaml
- id: unity-mcp-kit
  config:
    coplayPort: 8080
    coplayServerName: unity
    officialServerName: pico_unity
```

| 字段 | 默认 | 说明 |
|---|---|---|
| `coplayPort` | `8080` | 提示词里展示的 CoplayDev 端口；体检仍会自动探测 8080/6666 和 `--port` |
| `coplayServerName` | `unity` | 模型侧工具前缀 `mcp__<name>__*` |
| `officialServerName` | `pico_unity` | 官方 relay 的 serverName（pico-cli 默认值） |

---

## 本机状态（2026-11-01）

- CoplayDev 已从 `6666` 切到 `8080`，MCP 服务已重启；`mcp__unity__*` 已可用。
- `web` profile：`mcp-unity` 已改为 8080，`dsh-unity-mcp-kit` 已安装并生效（新会话系统提示词可见）。
- `desktop` profile：两套 MCP 行 + 本 bundle 已写入；启动桌面版后验证一次即可。
- 旧 6666 的 Python 进程可能仍残留监听；Unity 重启后消失，DSH 不再使用它。
- 安装方式是 pnpm `link:`，指向本目录。**不要删除/移动 `tools/dsh-unity-mcp-kit`**，否则 profile 里的插件会失效；要迁移就重新安装或改成发布到 npm/git 后再装。

## 兼容性

- **DSH Web / Desktop**：只用 Host `systemPrompt.section()`，两个 surface 都有；无 Client 代码。
- **DSH 0.2.x（含 rc）**：已按 `0.2.0-rc.2` 的 API 编写；更高版本若改了 `systemPrompt.section` 的签名，改 `index.js` 一处即可。
- **Windows**：体检脚本的命名管道/relay 路径按 Windows 写；macOS/Linux 的 relay 路径已做分支，但未实测。
- **不绑定 Unity 版本**：只检查端点、进程与项目包，不解析 Unity 版本号。

## 卸载

Plugins 页 → 该 bundle → Uninstall；或：

```powershell
dsh plugin --profile web remove dsh-unity-mcp-kit
dsh plugin --profile desktop remove dsh-unity-mcp-kit
```

卸载只移除提示词段落，不碰 MCP 行。

## 文件

| 文件 | 作用 |
|---|---|
| `index.js` | Host 插件：注册常驻系统提示词段落 |
| `cordis.patch.yml` | bundle 清单：插入 `unity-mcp-kit` 行 |
| `scripts/unity-status.mjs` | 体检：CoplayDev HTTP 握手 + 官方 relay/管道 + 项目包 |
| `scripts/unity-status.ps1` | PowerShell 包装 |
| `locale/*.json` | Plugins 页显示名/描述 |
| `icon.svg` | Plugins 页图标 |

## License

MIT。脚本只读本机状态，不写文件、不启动 Unity、不改 EditorPrefs。
