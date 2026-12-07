# 两套 Unity MCP 的差异、DSH 插件调研与落地方案

> 结论先行：**市面上没有现成 DSH 插件同时支持你这套组合**（CoplayDev MCP for Unity + Unity 官方 Assistant relay）。原因不是没人做，而是每个 Unity MCP 实现都自带一套协议/传输，现有插件各自只绑一家。于是本仓库落了一套「工作区技能 + 常驻提示词 bundle + 零依赖体检脚本」的方案，兼容 DSH Web 与 Desktop 两个 profile。
>
> 另外查到一条关键事实：**你之前把 CoplayDev 的 HTTP 端口设成 6666，这个端口被 Node 的 `fetch` 硬编码禁用**，TCP 通但 DSH 的 MCP 客户端必然 `bad port`。这很可能就是“每次都要连一下测试”的根因。

---

## 1. 一张表看懂

| 维度 | CoplayDev **MCP for Unity** | Unity 官方 **Assistant MCP** |
|---|---|---|
| 性质 | 社区开源（MIT），Aura 赞助，非 Unity 官方 | Unity Technologies first-party |
| Unity 侧包 | `com.coplaydev.unity-mcp`（git URL，本机装的是 10.2.0） | `com.unity.ai.assistant` |
| 传输 | **Streamable HTTP** `http://127.0.0.1:8080/mcp`；也支持 stdio（需 Python 3.10+ / uv） | **stdio** `relay_win.exe --mcp` + 每个编辑器一条命名管道 |
| 连接方式 | 编辑器内起 HTTP/stdio 服务，客户端直接连；**无审批** | relay 找到编辑器的 bridge 管道；首次连接要在 **Pending Connections** 里 **Allow** |
| 工具模型 | 固定入口 + 工具分组，README 标称 48 个工具入口 | 由 Unity 包里的 `[McpTool]` / `IUnityMcpTool` 动态注册，数量和名字随包/项目变 |
| Unity 版本 | README 标 2021.3 LTS → 6.x | 随 Assistant 包；国内团结版/较旧 2022 是否可装以 Package Manager 为准 |
| 多实例 | 支持 Multi-Instance Routing，可路由到多个编辑器 | 每个编辑器一条 pipe，按项目区分 |
| 权限/安全 | 无审批，模型可直接改场景/资产/脚本 | 有连接审批；工具可被禁用；官方文档也提示 UI `get_components` 可能把编辑器搞崩 |
| 官方状态 | 社区活跃迭代，v10 仍在更新 | 官方文档 2.20 起标注 **MCP server deprecated**，推荐 Unity CLI |
| 典型优势 | 工具全、迭代快、跨客户端、多实例、场景/资产/测试一条龙 | 官方维护、审批链、与 Assistant 生态一致、不依赖外部 Python |
| 典型代价 | 社区维护、版本/工具名变动快、写权限很大 | 工具有限、审批步骤多、relay 约 100 MB、官方已转向 CLI |

**本机实测补充**

- `CampusVRCoreMigration`：Unity `2022.3.62f3`，装了 `com.coplaydev.unity-mcp@10.2.0`，EditorPrefs `MCPForUnity.HttpUrl = http://127.0.0.1:6666`（**问题端口**）。
- `GTNH_simulator`：Unity `6000.6.2f1`，`~/.unity/mcp/connections/` 里有 3 条官方 bridge 历史记录（pid 19512/30856/72484，均已 dead）。
- relay 文件版本信息：`Unity AI Assistant Relay` 1.3.14，`CompanyName = Unity Technologies`。
- 两个项目互不重叠：CoplayDev 装在 2022 项目，官方 bridge 只出现在 Unity 6 项目。**不要按 Unity 版本号猜后端**，以体检测到的项目和端点为准。

---

## 2. 为什么 6666 连不上：Fetch 的 bad port

WHATWG Fetch 规范定义了一组「bad port」，浏览器/undici 在发起请求前直接拒绝，**即使 TCP 能连**。其中包含 **6665–6669**。

DSH 的 `@deepseek-ai/dsh-mcp-client` 在 `transport: streamable-http` 时创建 `StreamableHTTPClientTransport`，底层用全局 `fetch`（Node 24 = undici）。所以：

```js
// Node 24
await fetch('http://127.0.0.1:6666/mcp', { method: 'POST' })
// TypeError: fetch failed  (cause: Error: bad port)
```

而：

```js
await fetch('http://127.0.0.1:8080/mcp', ...) // 正常
```

体检脚本会同时探测 8080 与 6666，把 6666 明确标成：

```
http://127.0.0.1:6666/mcp  TCP only  — port is in the WHATWG Fetch blocked range 6665-6669
```

**修复两步：**

1. Unity → `Window → MCP for Unity` → HTTP URL 改成 `http://127.0.0.1:8080` → 保存/重启服务。
2. DSH profile（`%USERPROFILE%\.dsh\profiles\web\cordis.patch.yml`）里 `mcp-unity` 行的 `url` 改成 `http://127.0.0.1:8080/mcp`。

改完后体检应显示 `[UP N tools]`，新会话里 `mcp__unity__*` 才会出现。

> 辟谣：`netstat` 看到 6666 `LISTENING`、`Test-NetConnection` 返回 True，都不能证明 MCP 可用；以体检的 `connected` 为准。

---

## 3. 市面上现成的 DSH 插件

DSH 的插件生态已经成型：社区目录 [dshbase](https://dshbase.com/zh/plugins/directory/) 声称实测过 1700+ 插件；官方文档也给了[通过提示词配置持久化插件](https://deepseek-harness.github.io/deepseek-harness/develop/practice/dynamic-cordis.md)的标准做法（写 bundle → `plugin_manager install_bundle` → 调一次 ping 验证）。

Unity 方向能搜到的第三方插件：

| 插件 | 目标 Unity 包 | 说明 | 是否适用你 |
|---|---|---|---|
| [pixelsoyo/dsh-unity-bridge](https://github.com/pixelsoyo/dsh-unity-bridge) | `com.gamelovers.mcp-unity`（CoderGamester） | 纯配置 bundle，stdio 加载项目里的 mcp-unity server，34 个工具，自动找项目/令牌 | ❌ 不是 CoplayDev，也不是官方 relay |
| [xiake-1/dsh-unity-mcp-bridge](https://github.com/xiake-1/dsh-unity-mcp-bridge)（npm 0.9.1） | `com.ivanmurzak.unity.mcp`（AI Game Developer） | 默认休眠，`/unity-mcp-tools` 激活，带 `/unity-mcp-check`、安装/更新技能，端口 20000 | ❌ 目标包不同；思路最接近 |
| `opdsh/unity-plugin`（deepseekplugin.com / dshplugin.online 有收录页） | 未能确认 | 页面打不开，无法验证后端 | ⚠️ 不确定 |
| `dsh-controlunity`（旧） | 未知 | 使用 `serverName: unity`，与现有行重名 | ❌ 冲突 |

**结论**：没有一个插件同时覆盖 `com.coplaydev.unity-mcp`（HTTP）和 `com.unity.ai.assistant`（relay + pipe）。现成插件都假设单一后端，且多数把 MCP 行写死在自己的 patch 里——和你的双后端、双 Unity 版本场景不匹配。

因此选择自建，但**不重复造 MCP 连接**：连接行留在 profile 里（端点因机器而异），插件只负责「常驻规则 + 体检」。

---

## 4. 落地方案（本仓库已实现）

```
tools/dsh-unity-mcp-kit/          # 可安装的 DSH bundle（Web + Desktop 通用）
  index.js                        # Host 插件：注册常驻系统提示词段落
  cordis.patch.yml                # 插入 unity-mcp-kit 行
  scripts/unity-status.mjs        # 零依赖体检：HTTP 握手 / relay / 管道 / 项目包
  scripts/unity-status.ps1
  locale/*.json, icon.svg, README.md

.dsh/skills/unity-mcp/SKILL.md    # 项目级技能（自动发现，按需加载）
AGENTS.md                         # 项目级常驻说明（每个新会话自动加载）
docs/unity-mcp-comparison.md      # 本文
```

### 分层设计

| 层 | 作用 | 生效范围 | 是否要安装 |
|---|---|---|---|
| `AGENTS.md` | 最短的硬规则：先体检、别让用户重写提示词、6666 不可用 | 本项目所有新会话 | 否 |
| `.dsh/skills/unity-mcp` | 详细工作流、后端选择、故障处置、补 profile 行 | 本项目，模型按需加载 | 否 |
| `dsh-unity-mcp-kit` bundle | 把精简版规则注入 profile 里**每个**新会话的系统提示词 | 该 profile 的所有项目 | 是（web/desktop 各一次） |
| `unity-status.mjs` | 唯一的事实来源：哪套后端活着、连的哪个项目 | 任何地方 | 否 |

这样即使不装 bundle，`AGENTS.md` + skill 也已经能消除“重写提示词”；装了 bundle 则连别的项目、别的会话也自动带规则。

### 为什么不让 bundle 直接插 MCP 行

- CoplayDev 的端口、官方 relay 的路径、项目 cwd 都是机器/项目相关；
- profile 里已有 `mcp-unity` / `mcp-pico-unity` 行，再插同 `serverName` 会冲突（后加载的行失败）；
- 连接配置属于“环境”，规则属于“知识”，分开升级更稳。

### 兼容两个 DSH 版本

- 插件只用 Host 的 `systemPrompt.section()`（`dsh-base` 自带），Web 与 Desktop 都有；
- 没有 Client 代码、没有 npm 依赖、没有构建步骤，不会因 surface 不同而缺服务；
- 安装路径：Web 侧边栏 Plugins → Add plugin → 绝对路径；Desktop 同页或 `dsh plugin --profile desktop add <path>`。

---

## 5. 建议的使用顺序

1. 把 Unity 的 MCP for Unity HTTP URL 改成 `http://127.0.0.1:8080`。
2. 把 profile 的 `mcp-unity` URL 改成 `http://127.0.0.1:8080/mcp`（Web 已有行；Desktop 补行）。
3. 安装 `tools/dsh-unity-mcp-kit` 到 `web` 和 `desktop` 两个 profile。
4. 新窗口里直接说「看下当前场景」——Agent 会先跑体检，再决定用哪套。
5. 需要官方后端时：打开装有 `com.unity.ai.assistant` 的项目 → `Project Settings > AI > Unity MCP Server` → Start → Pending Connections → Allow。

---

## 6. 风险与边界

- **写权限**：两套 MCP 都能改场景/资产/脚本。CoplayDev 没有审批，务必在 git 下操作；官方有审批但也不等于安全。
- **同时连接**：同一项目同时开两套写操作会互相打架；体检里两套都 live 时，先只选一套做写。
- **官方 deprecation**：Assistant 2.20 文档已把 MCP server 标为 deprecated，长期新项目优先 CoplayDev 或 Unity CLI；已跑通的官方链路不必急迁移。
- **工具名漂移**：CoplayDev 10.x 的工具名与旧版不同，官方工具随包注册；一律以 `tools/list` 实际返回为准，不要硬编码。
- **端口**：除 6666 外，Fetch 还禁用 6000、6566、6679、6697、10080 等；选端口时避开。

---

## 7. 本机已执行（2026-11-01）

- **CoplayDev 端口**：把 Unity EditorPrefs `MCPForUnity.HttpUrl` 从 `http://127.0.0.1:6666` 改为 `http://127.0.0.1:8080`，并通过 MCP `execute_code` 调用 `MCPServiceLocator.Server.StartLocalHttpServer(true)` 重启服务；新端口已监听。
- **DSH Web**：`mcp-unity` 行改为 `http://127.0.0.1:8080/mcp`；`dsh-unity-mcp-kit` 已安装；当前会话系统提示词已出现常驻段落，`mcp__unity__*` 工具已出现。
- **端到端验证**：`mcp__unity__manage_scene(action="get_active")` 返回 `Hall`（`Assets/CampusVR/Scenes/Hall.unity`），确认 DSH → MCP → Unity 编辑器链路打通。
- **DSH Desktop**：两套 MCP 行 + `dsh-unity-mcp-kit` 已写入 `desktop` profile；桌面版启动后应直接生效（CLI 不允许 dump 该 profile，需启动桌面版验证）。
- **残留**：旧 6666 的 Python 服务进程可能仍在监听（本次未强杀），Unity 重启或重新 Start 后会消失；DSH 已不再使用它。

## 8. 参考

- CoplayDev MCP for Unity：<https://github.com/CoplayDev/unity-mcp> ・ 文档 <https://coplaydev.github.io/unity-mcp/>
- Unity 官方 Assistant MCP 排错：<https://docs.unity3d.com/Packages/com.unity.ai.assistant@2.20/manual/troubleshoot/unity-mcp-troubleshooting.html>
- WHATWG Fetch bad port：<https://fetch.spec.whatwg.org/#bad-port>
- DSH 插件安装（官方文档）：<https://deepseek-harness.github.io/deepseek-harness/develop/practice/dynamic-cordis.md>
- dshbase 插件目录：<https://dshbase.com/zh/plugins/directory/>
- dsh-unity-bridge：<https://github.com/pixelsoyo/dsh-unity-bridge>
- dsh-unity-mcp-bridge：<https://github.com/xiake-1/dsh-unity-mcp-bridge>
