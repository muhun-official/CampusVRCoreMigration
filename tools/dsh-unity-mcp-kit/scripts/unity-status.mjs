#!/usr/bin/env node
/**
 * unity-status.mjs — zero-dependency health probe for the two Unity MCP
 * backends used on this machine:
 *
 *   1. CoplayDev "MCP for Unity"  — Streamable HTTP (default 127.0.0.1:8080/mcp)
 *   2. Unity official Assistant  — stdio relay + per-editor named pipe
 *
 * It never starts Unity, never writes files and never needs a DSH profile.
 * Run it from the workspace (or pass --project) and hand the output to the
 * model. `--json` is the machine-readable form used by the kit's prompt.
 *
 * Why the default is 8080 and not 6666: WHATWG Fetch (Node's global fetch,
 * used by the MCP TypeScript client) refuses ports 6665-6669 as "bad port".
 * TCP connects on 6666, so a hand-written socket test looks healthy while the
 * real MCP client fails with `TypeError: fetch failed` / `bad port`. The probe
 * reports that trap explicitly instead of hiding it.
 *
 * Usage:
 *   node unity-status.mjs [--json] [--project <dir>] [--port 8080] [--timeout 3000]
 */
import fs from 'node:fs'
import net from 'node:net'
import os from 'node:os'
import path from 'node:path'

const SCHEMA = 1
const VERSION = '0.2.0'
const argv = process.argv.slice(2)
const FETCH_BLOCKED_PORTS = [[6665, 6669]]

function flag(nameName) {
  const index = argv.indexOf(nameName)
  return index >= 0 ? argv[index + 1] : undefined
}
if (argv.includes('--help') || argv.includes('-h')) {
  console.log(
    [
      'unity-status.mjs — probe CoplayDev MCP for Unity and Unity Assistant MCP',
      '',
      '  --json             emit machine-readable JSON',
      '  --project <dir>    Unity project root to inspect (default: cwd)',
      '  --port <n>         preferred CoplayDev HTTP port (default: 8080 or $UNITY_MCP_COPLAY_PORT)',
      '  --timeout <ms>     per-probe timeout (default: 3000)',
      '',
      'Ports 8080, 6666 and the preferred port are all probed when present.',
    ].join('\n'),
  )
  process.exit(0)
}

const asJson = argv.includes('--json')
const timeoutMs = Math.max(300, Number(flag('--timeout') ?? 3000) || 3000)
const preferredPort = Math.max(1, Number(flag('--port') ?? process.env.UNITY_MCP_COPLAY_PORT ?? 8080) || 8080)
const projectDir = path.resolve(flag('--project') ?? process.cwd())
const home = process.env.USERPROFILE || process.env.HOME || os.homedir()
const connectionsDir = path.join(home, '.unity', 'mcp', 'connections')
const relayPath =
  process.platform === 'win32'
    ? path.join(home, '.unity', 'relay', 'relay_win.exe')
    : process.platform === 'darwin'
      ? path.join(home, '.unity', 'relay', 'relay_mac_arm64.app')
      : path.join(home, '.unity', 'relay', 'relay_linux')

/* ------------------------------------------------------------------ utils */

function readJson(file) {
  try {
    return JSON.parse(fs.readFileSync(file, 'utf8'))
  } catch {
    return undefined
  }
}

function tcpOpen(host, port, ms) {
  return new Promise((resolve) => {
    const socket = net.connect({ host, port })
    const done = (value) => {
      socket.removeAllListeners()
      socket.destroy()
      resolve(value)
    }
    socket.setTimeout(ms)
    socket.once('connect', () => done(true))
    socket.once('timeout', () => done(false))
    socket.once('error', () => done(false))
  })
}

/** Test a Windows named pipe by connecting to it. Never throws. */
function pipeOpen(pipePath, ms) {
  return new Promise((resolve) => {
    if (typeof pipePath !== 'string' || !pipePath.startsWith('\\\\')) {
      resolve(false)
      return
    }
    const socket = net.connect(pipePath)
    const done = (value) => {
      socket.removeAllListeners()
      socket.destroy()
      resolve(value)
    }
    socket.setTimeout(ms)
    socket.once('connect', () => done(true))
    socket.once('timeout', () => done(false))
    socket.once('error', () => done(false))
  })
}

function pidAlive(pid) {
  const value = Number(pid)
  if (!Number.isInteger(value) || value <= 0) return false
  try {
    process.kill(value, 0)
    return true
  } catch (error) {
    return error?.code === 'EPERM'
  }
}

function isFetchBlocked(port) {
  return FETCH_BLOCKED_PORTS.some(([lo, hi]) => port >= lo && port <= hi)
}

function pickJson(text) {
  // Streamable HTTP servers may answer with JSON or with an SSE stream whose
  // last `data:` line is the JSON-RPC response.
  try {
    return JSON.parse(text)
  } catch {
    /* not plain JSON */
  }
  const dataLines = text
    .split(/\r?\n/)
    .filter((line) => line.startsWith('data:'))
    .map((line) => line.slice(5).trim())
    .filter(Boolean)
  for (let index = dataLines.length - 1; index >= 0; index -= 1) {
    try {
      return JSON.parse(dataLines[index])
    } catch {
      /* keep looking */
    }
  }
  return undefined
}

async function postRpc(url, payload, sessionId, ms) {
  const headers = {
    'content-type': 'application/json',
    accept: 'application/json, text/event-stream',
  }
  if (sessionId) headers['mcp-session-id'] = sessionId
  const response = await fetch(url, {
    method: 'POST',
    headers,
    body: JSON.stringify(payload),
    signal: AbortSignal.timeout(ms),
  })
  const text = await response.text()
  return {
    status: response.status,
    sessionId: response.headers.get('mcp-session-id') ?? undefined,
    body: pickJson(text),
    text,
  }
}

/* --------------------------------------------------------------- CoplayDev */

async function probeOnePort(port) {
  const endpoint = `http://127.0.0.1:${port}/mcp`
  const result = {
    port,
    endpoint,
    tcp: false,
    connected: false,
    tools: [],
    serverInfo: undefined,
    error: undefined,
  }
  result.tcp = await tcpOpen('127.0.0.1', port, timeoutMs)
  if (!result.tcp) {
    result.error = `nothing is listening on 127.0.0.1:${port}`
    return result
  }
  if (isFetchBlocked(port)) {
    result.error =
      'port is in the WHATWG Fetch blocked range 6665-6669: TCP connects, but Node/undici fetch (and therefore the MCP client) refuses it with "bad port". Move MCP for Unity to http://127.0.0.1:8080.'
    return result
  }

  let sessionId
  try {
    const init = await postRpc(
      endpoint,
      {
        jsonrpc: '2.0',
        id: 1,
        method: 'initialize',
        params: {
          protocolVersion: '2025-06-18',
          capabilities: {},
          clientInfo: { name: 'dsh-unity-mcp-kit', version: VERSION },
        },
      },
      undefined,
      timeoutMs,
    )
    sessionId = init.sessionId
    const initError = init.body?.error
    if (initError) {
      result.error = `initialize failed: ${initError.message ?? JSON.stringify(initError)}`
      return result
    }
    if (!init.body?.result) {
      result.error = `unexpected initialize response (HTTP ${init.status})`
      return result
    }
    result.serverInfo = init.body.result.serverInfo

    // notifications/initialized is fire-and-forget; a 202 with no body is fine.
    try {
      await postRpc(
        endpoint,
        { jsonrpc: '2.0', method: 'notifications/initialized' },
        sessionId,
        timeoutMs,
      )
    } catch {
      /* some servers do not need it */
    }

    const list = await postRpc(
      endpoint,
      { jsonrpc: '2.0', id: 2, method: 'tools/list', params: {} },
      sessionId,
      timeoutMs,
    )
    const listError = list.body?.error
    if (listError) {
      result.error = `tools/list failed: ${listError.message ?? JSON.stringify(listError)}`
      return result
    }
    const tools = list.body?.result?.tools
    if (!Array.isArray(tools)) {
      result.error = `tools/list returned no tool array (HTTP ${list.status})`
      return result
    }
    result.tools = tools.map((tool) => tool?.name).filter((name) => typeof name === 'string')
    result.connected = true
    return result
  } catch (error) {
    result.error =
      error?.name === 'TimeoutError' ? `timed out after ${timeoutMs}ms` : String(error?.message ?? error)
    return result
  } finally {
    if (sessionId) {
      // Best-effort session teardown; ignore every failure.
      try {
        await fetch(endpoint, {
          method: 'DELETE',
          headers: { 'mcp-session-id': sessionId },
          signal: AbortSignal.timeout(1000),
        })
      } catch {
        /* ignore */
      }
    }
  }
}

async function probeCoplay() {
  const ports = [...new Set([preferredPort, 8080, 6666])]
  const candidates = []
  for (const port of ports) {
    candidates.push(await probeOnePort(port))
  }
  const live = candidates.find((candidate) => candidate.connected)
  const listening = live ?? candidates.find((candidate) => candidate.tcp)
  return {
    serverName: 'unity',
    preferredPort,
    endpoint: live?.endpoint ?? `http://127.0.0.1:${preferredPort}/mcp`,
    port: live?.port ?? preferredPort,
    tcp: Boolean(listening?.tcp),
    connected: Boolean(live),
    tools: live?.tools ?? [],
    serverInfo: live?.serverInfo,
    error: live ? undefined : (listening?.error ?? `nothing is listening on 127.0.0.1:${preferredPort}`),
    candidates,
  }
}

/* ---------------------------------------------------------------- official */

async function probeOfficial() {
  const result = {
    serverName: 'pico_unity',
    relayPath,
    relayPresent: false,
    connectionsDir,
    instances: [],
    error: undefined,
  }
  try {
    result.relayPresent = fs.statSync(relayPath).isFile()
  } catch {
    result.relayPresent = false
  }

  let files = []
  try {
    files = fs
      .readdirSync(connectionsDir)
      .filter((file) => file.endsWith('.json'))
      .map((file) => path.join(connectionsDir, file))
  } catch {
    result.error = `no connection registry at ${connectionsDir}`
    return result
  }

  const instances = []
  for (const file of files) {
    const record = readJson(file)
    if (!record || typeof record !== 'object') continue
    const pipe = typeof record.connection_path === 'string' ? record.connection_path : undefined
    instances.push({
      file,
      project: record.project_path,
      editorPid: record.editor_pid,
      editorAlive: pidAlive(record.editor_pid),
      pipe,
      pipeConnectable: pipe ? await pipeOpen(pipe, Math.min(timeoutMs, 1200)) : false,
      createdAt: record.created_date,
      protocolVersion: record.protocol_version,
    })
  }
  result.instances = instances.sort((a, b) => String(b.createdAt ?? '').localeCompare(String(a.createdAt ?? '')))
  return result
}

/* ----------------------------------------------------------------- project */

function probeProject() {
  const manifestPath = path.join(projectDir, 'Packages', 'manifest.json')
  const versionPath = path.join(projectDir, 'ProjectSettings', 'ProjectVersion.txt')
  const manifest = readJson(manifestPath)
  const dependencies = manifest && typeof manifest === 'object' ? manifest.dependencies ?? {} : {}
  const packages = Object.keys(dependencies)
  let editorVersion
  try {
    const first = fs.readFileSync(versionPath, 'utf8').split(/\r?\n/)[0] ?? ''
    editorVersion = first.includes(':') ? first.slice(first.indexOf(':') + 1).trim() : first.trim()
  } catch {
    editorVersion = undefined
  }
  return {
    dir: projectDir,
    isUnityProject: Boolean(manifest),
    editorVersion,
    hasCoplayDev: packages.some((name) => name.toLowerCase().includes('coplaydev')),
    hasAssistant: packages.some((name) => name.toLowerCase().includes('ai.assistant')),
    mcpPackages: packages.filter((name) => /mcp|ai\.assistant|coplaydev/i.test(name)),
  }
}

/* ------------------------------------------------------------------ report */

function summarize(project, coplay, official) {
  // Editor liveness is the primary signal: a sandboxed probe may be denied a
  // named-pipe connect even when the bridge is healthy, so pipe access is
  // reported separately instead of gating the verdict.
  const liveOfficial = official.instances.filter((instance) => instance.editorAlive)
  const usable = []
  if (coplay.connected) usable.push('unity')
  if (liveOfficial.length > 0) usable.push('pico_unity')

  const notes = []
  if (usable.length === 0) {
    notes.push('两套后端都不可用：先打开对应的 Unity 编辑器并启动/批准 MCP 服务。')
  }
  if (!coplay.connected) {
    const blocked = (coplay.candidates ?? []).find((candidate) => candidate.tcp && isFetchBlocked(candidate.port))
    if (blocked) {
      notes.push(
        `CoplayDev 正在 ${blocked.port} 监听，但 ${blocked.port} 属于 Fetch 禁用端口段（6665-6669），DSH/MCP 客户端会报 bad port；在 Unity 的 MCP for Unity 窗口把它改成 http://127.0.0.1:8080 后重试。`,
      )
    } else if (coplay.tcp) {
      notes.push('CoplayDev 端口在监听，但 MCP 握手失败；可能不是 MCP for Unity，或编辑器正在重载脚本。')
    } else {
      notes.push(
        `CoplayDev 未监听 127.0.0.1:${coplay.preferredPort ?? 8080}：编辑器没开，或 MCP for Unity 服务未启动。`,
      )
    }
  }
  if (!official.relayPresent) {
    notes.push('官方 relay 不存在：打开装有 com.unity.ai.assistant 的编辑器让它重新安装 relay。')
  }
  const stale = official.instances.filter((instance) => !instance.editorAlive)
  if (stale.length > 0) {
    notes.push('存在官方 MCP 的历史 bridge 记录，但对应编辑器/管道已失效；打开该编辑器会自动重建。')
  }
  if (official.instances.some((instance) => instance.editorAlive && !instance.pipeConnectable)) {
    notes.push('官方 bridge 的编辑器进程在，但管道探测失败（可能被沙箱拦截）；以实际工具调用为准。')
  }
  if (project.isUnityProject && project.hasCoplayDev && !coplay.connected) {
    notes.push('当前项目装有 com.coplaydev.unity-mcp，因此 CoplayDev 是该项目的主后端。')
  }
  if (project.isUnityProject && project.hasAssistant && liveOfficial.length === 0) {
    notes.push(
      '当前项目装有 com.unity.ai.assistant，打开它并在 Project Settings > AI > Unity MCP Server 里 Start/Allow。',
    )
  }

  let recommended
  if (usable.length > 0) {
    recommended = project.hasCoplayDev && usable.includes('unity') ? 'unity' : usable[0]
  }

  return { usableBackends: usable, recommendedServer: recommended, notes }
}

function formatHuman(report) {
  const lines = []
  const when = new Date(report.checkedAt).toLocaleString()
  lines.push(`Unity MCP 体检  ${when}`)
  lines.push(
    `项目: ${report.project.dir}${report.project.isUnityProject ? `  (Unity ${report.project.editorVersion ?? 'unknown'})` : '  [不是 Unity 项目]'}`,
  )
  const coplay = report.coplay
  if (coplay.connected) {
    lines.push(`  CoplayDev  ${coplay.endpoint}  [UP  ${coplay.tools.length} tools]`)
    if (coplay.serverInfo) {
      lines.push(`             server: ${coplay.serverInfo.name ?? '?'} ${coplay.serverInfo.version ?? ''}`.trimEnd())
    }
    if (coplay.tools.length > 0) {
      lines.push(`             tools: ${coplay.tools.slice(0, 8).join(', ')}${coplay.tools.length > 8 ? ', …' : ''}`)
    }
  } else {
    lines.push(`  CoplayDev  [DOWN]`)
    for (const candidate of coplay.candidates ?? []) {
      const state = candidate.connected ? 'UP' : candidate.tcp ? 'TCP only' : 'closed'
      lines.push(`             ${candidate.endpoint}  ${state}${candidate.error ? `  — ${candidate.error}` : ''}`)
    }
  }
  if (coplay.error && !coplay.connected) lines.push(`             note: ${coplay.error}`)

  const official = report.official
  const liveCount = official.instances.filter((instance) => instance.editorAlive).length
  lines.push(
    `  官方 MCP   relay=${official.relayPresent ? 'present' : 'missing'}  bridges=${official.instances.length}  live=${liveCount}`,
  )
  for (const instance of official.instances.slice(0, 4)) {
    lines.push(
      `             ${instance.project ?? '(unknown project)'}  pid=${instance.editorPid}  editor=${instance.editorAlive ? 'alive' : 'dead'}  pipe=${instance.pipeConnectable ? 'open' : 'closed'}`,
    )
  }
  if (official.error) lines.push(`             note: ${official.error}`)

  lines.push(
    `结论: ${report.verdict.usableBackends.length > 0 ? `可用后端 ${report.verdict.usableBackends.join(', ')}` : '无可用后端'}`,
  )
  if (report.verdict.recommendedServer) lines.push(`      推荐: ${report.verdict.recommendedServer}`)
  for (const note of report.verdict.notes) lines.push(`      - ${note}`)
  return lines.join('\n')
}

/* -------------------------------------------------------------------- main */

const coplay = await probeCoplay()
const official = await probeOfficial()
const project = probeProject()
const verdict = summarize(project, coplay, official)
const report = {
  schema: SCHEMA,
  tool: 'unity-status',
  version: VERSION,
  checkedAt: new Date().toISOString(),
  project,
  coplay,
  official,
  verdict,
}

if (asJson) {
  console.log(JSON.stringify(report, null, 2))
} else {
  console.log(formatHuman(report))
}

// Exit code is informational only: 0 when at least one backend is usable.
process.exitCode = verdict.usableBackends.length > 0 ? 0 : 1
