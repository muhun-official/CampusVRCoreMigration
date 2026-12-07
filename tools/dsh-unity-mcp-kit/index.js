/**
 * dsh-unity-mcp-kit — a tiny Host plugin for DeepSeek Harness.
 *
 * It contributes one stable system-prompt section that tells every new session:
 *   - the two independent Unity MCP backends available on this machine,
 *   - their model-facing tool prefixes and endpoints,
 *   - the exact command that checks which one is live right now,
 *   - and the rule that the agent must never ask the user to re-paste the
 *     project / MCP instructions again.
 *
 * No dependency beyond Node built-ins. No MCP connection is opened here; the
 * MCP rows stay in the profile's own cordis.patch.yml (see README.md).
 */
import { fileURLToPath } from 'node:url'
import path from 'node:path'

const name = 'unity-mcp-kit'
const inject = ['systemPrompt']

const PACKAGE_DIR = path.dirname(fileURLToPath(import.meta.url))

/**
 * Build the literal prompt text. Keep it byte-stable for a given config: the
 * section is rendered on every assembly, so churn costs prefix-cache reuse.
 *
 * @param {object} options resolved options
 * @returns {string}
 */
function buildSectionText(options) {
  const { script, coplayServer, officialServer, coplayPort } = options
  return [
    '## Unity 环境（由 dsh-unity-mcp-kit 常驻注入，不是用户本轮输入）',
    '',
    '本机同时存在两套互不相干的 Unity MCP 后端，模型侧工具前缀不同：',
    `- CoplayDev "MCP for Unity"：\`mcp__${coplayServer}__*\`，Streamable HTTP，端点 http://127.0.0.1:${coplayPort}/mcp（以 Unity 里 MCP for Unity 窗口显示的地址为准；默认 8080）。仅当安装了 com.coplaydev.unity-mcp 的编辑器正在运行、且其 MCP 服务已启动时可用。`,
    '- 注意：端口 6665-6669（含 6666）是 WHATWG Fetch 的禁用端口段，TCP 能连但 Node/undici fetch、也就是 DSH 的 MCP 客户端会报 "bad port"。Unity 里若显示 6666，必须改成 8080（或其它不在黑名单的端口），否则每次都会“连接失败”。',
    `- Unity 官方 Assistant MCP：\`mcp__${officialServer}__*\`（若 profile 里改过 serverName，以实际前缀为准），stdio relay（relay_win.exe --mcp）经命名管道连到编辑器。仅当编辑器装有 com.unity.ai.assistant、Project Settings > AI > Unity MCP Server 处于 Started，且该客户端已在 Pending Connections 中被 Allow 时可用。`,
    '',
    '开始任何 Unity 相关操作之前，先运行一次体检，按结果选择后端，不要凭 Unity 版本猜：',
    `\`node "${script}" --json\`（PowerShell 也可用同名 .ps1）`,
    '',
    '规则：',
    '- 体检输出 connected 的后端才可调用其 Unity 工具；两个都不可用时，明确告诉用户要打开哪个编辑器、点哪个 Start/Allow，不要反复重试，也不要让用户重写项目说明或重新粘贴 MCP 配置。',
    '- 同一会话内后端与项目未变化时不必每一步都重复体检；工具调用失败或用户切换编辑器后再查一次。',
    '- 体检会报告当前项目、两套后端的端点/进程/管道状态和工具数量；把它当作事实来源，不要臆造连接成功。',
    '- 需要用哪套：优先选体检中 connected、且 project 与当前工作目录对应的那套；两套都连同一个项目时，深度编辑用 CoplayDev，只读检查可用官方后端。',
    '- 若 profile 尚未配置某个后端，不要假装它存在；把 README 里的对应 MCP row 补进 profile 后再用。',
  ].join('\n')
}

/**
 * Mount the prompt section.
 *
 * @param {import('@deepseek-ai/cordis').Context} ctx host context carrying systemPrompt
 * @param {object} [config] optional row config
 */
function apply(ctx, config = {}) {
  const coplayPort = Number(config.coplayPort ?? 8080)
  const coplayServer = String(config.coplayServerName ?? 'unity')
  const officialServer = String(config.officialServerName ?? 'pico_unity')
  const script = path.join(PACKAGE_DIR, 'scripts', 'unity-status.mjs')
  const text = buildSectionText({ script, coplayServer, officialServer, coplayPort })

  ctx.effect(
    () =>
      ctx.systemPrompt.section({
        name: 'unity:mcp-environment',
        // Between first-party guidance (low orders) and the environment/source
        // sections (10000+). External sections may use any finite order.
        order: 5000,
        text,
      }),
    'unity-mcp-kit/system-prompt',
  )
}

export { apply, inject, name }
