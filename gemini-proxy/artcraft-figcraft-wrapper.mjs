import { spawn } from 'node:child_process';
import fs from 'node:fs';
import http from 'node:http';
import net from 'node:net';
import path from 'node:path';

const FIGCRAFT_CLI = 'C:\\Program Files\\ArtCraft\\FigCraft\\figcraft-cli.exe';
const SETTINGS_PATH = 'C:\\Users\\Lyvn\\AppData\\Local\\ArtCraftAIHub\\live-draw-settings.json';
const PREVIEW_PATH = 'C:\\Users\\Lyvn\\AppData\\Local\\ArtCraftAIHub\\live-preview.png';
const PREVIEW_PORT = Number(process.env.ARTCRAFT_PREVIEW_PORT) || 3007;

const RAW_ARGS = process.argv.slice(2);
const IDE_BRIDGE = RAW_ARGS.includes('--ide-bridge') || RAW_ARGS.includes('--no-preview-server');
const CLI_FORWARD_ARGS = RAW_ARGS.filter((a) => a !== '--ide-bridge' && a !== '--no-preview-server');

function parseAttachPort(argv) {
  const idx = argv.indexOf('--attach');
  if (idx >= 0 && argv[idx + 1]) {
    const p = Number(String(argv[idx + 1]).split(':').pop());
    if (Number.isFinite(p) && p > 0) return p;
  }
  return null;
}

function readAttachTokenSnapshot(port) {
  if (!port || !process.env.APPDATA) return '';
  try {
    const p = path.join(process.env.APPDATA, 'FigCraft', 'control', `${port}.token`);
    return fs.readFileSync(p, 'utf8').trim();
  } catch {
    return '';
  }
}

const ATTACH_PORT = parseAttachPort(CLI_FORWARD_ARGS);

function isTcpPortOpen(port, timeoutMs = 280) {
  if (!port) return Promise.resolve(true);
  return new Promise((resolve) => {
    const socket = new net.Socket();
    let settled = false;
    const done = (ok) => {
      if (settled) return;
      settled = true;
      try {
        socket.destroy();
      } catch {}
      resolve(ok);
    };
    socket.setTimeout(timeoutMs);
    socket.once('connect', () => done(true));
    socket.once('timeout', () => done(false));
    socket.once('error', () => done(false));
    socket.connect(port, '127.0.0.1');
  });
}

const CORE_TOOLS = new Set([
  'inspect_document',
  'batch',
  'create_node',
  'set_properties',
  'get_node',
  'run_command',
  'screenshot',
  'select',
  'undo',
  'export',
]);

const DEFAULT_SETTINGS = {
  delayMs: 50,
  autoZoomFit: true,
  autoPreview: true,
  coreToolsOnly: true,
};

function readSettings() {
  try {
    const raw = fs.readFileSync(SETTINGS_PATH, 'utf8');
    const parsed = JSON.parse(raw);
    return {
      delayMs: typeof parsed.delayMs === 'number' && parsed.delayMs >= 0 ? parsed.delayMs : DEFAULT_SETTINGS.delayMs,
      autoZoomFit: typeof parsed.autoZoomFit === 'boolean' ? parsed.autoZoomFit : DEFAULT_SETTINGS.autoZoomFit,
      autoPreview: typeof parsed.autoPreview === 'boolean' ? parsed.autoPreview : DEFAULT_SETTINGS.autoPreview,
      coreToolsOnly: typeof parsed.coreToolsOnly === 'boolean' ? parsed.coreToolsOnly : DEFAULT_SETTINGS.coreToolsOnly,
    };
  } catch {
    return { ...DEFAULT_SETTINGS };
  }
}

function writeSettings(patch = {}) {
  const cur = readSettings();
  const next = {
    delayMs: typeof patch.delayMs === 'number' && patch.delayMs >= 0 ? Math.min(2000, Math.round(patch.delayMs)) : cur.delayMs,
    autoZoomFit: typeof patch.autoZoomFit === 'boolean' ? patch.autoZoomFit : cur.autoZoomFit,
    autoPreview: typeof patch.autoPreview === 'boolean' ? patch.autoPreview : cur.autoPreview,
    coreToolsOnly: typeof patch.coreToolsOnly === 'boolean' ? patch.coreToolsOnly : cur.coreToolsOnly,
  };
  try {
    fs.mkdirSync(path.dirname(SETTINGS_PATH), { recursive: true });
    fs.writeFileSync(SETTINGS_PATH, JSON.stringify(next, null, 2), 'utf8');
  } catch {}
  liveState.delayMs = next.delayMs;
  liveState.updatedAt = Date.now();
  return next;
}

let livePreviewBuf = null;
let lastCanvasSignature = '';
let clientInitialized = false;
const initialSettings = readSettings();

const liveState = {
  online: true,
  status: 'idle',
  label: '',
  step: 0,
  total: 0,
  currentLayer: '',
  delayMs: initialSettings.delayMs,
  previewVersion: 0,
  hasPreview: false,
  projectOpen: false,
  docName: 'No project open',
  pageName: '',
  layerCount: 0,
  emptyCanvas: true,
  updatedAt: Date.now(),
};

function removePreviewFile() {
  try {
    if (fs.existsSync(PREVIEW_PATH)) {
      fs.unlinkSync(PREVIEW_PATH);
    }
  } catch {}
}

if (!IDE_BRIDGE) {
  removePreviewFile();
}

function clearPreview(reason = 'empty') {
  const hadPreview = Boolean(livePreviewBuf) || liveState.hasPreview;
  livePreviewBuf = null;
  liveState.hasPreview = false;
  liveState.emptyCanvas = reason === 'empty' || reason === 'disconnected';
  if (reason === 'disconnected') {
    liveState.projectOpen = false;
    liveState.docName = 'No project open';
    liveState.pageName = '';
    liveState.layerCount = 0;
    liveState.label = '';
    liveState.currentLayer = '';
  } else if (reason === 'empty') {
    liveState.projectOpen = true;
    liveState.layerCount = 0;
  }
  if (hadPreview) {
    liveState.previewVersion += 1;
  }
  liveState.updatedAt = Date.now();
  if (!IDE_BRIDGE) {
  removePreviewFile();
}
}

function savePreviewBuffer(buf) {
  if (!buf || !buf.length) return;
  livePreviewBuf = buf;
  liveState.hasPreview = true;
  liveState.projectOpen = true;
  liveState.emptyCanvas = false;
  liveState.previewVersion += 1;
  liveState.updatedAt = Date.now();
  try {
    fs.mkdirSync(path.dirname(PREVIEW_PATH), { recursive: true });
    fs.writeFileSync(PREVIEW_PATH, buf);
  } catch {}
}

function sleep(ms) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

function isPlainObject(val) {
  return Boolean(val) && typeof val === 'object' && !Array.isArray(val);
}

function getByFieldPath(obj, fieldPath) {
  if (obj === null || obj === undefined) return undefined;
  if (!fieldPath) return obj.id;
  const segments = String(fieldPath).split('/');
  let cur = obj;
  for (const seg of segments) {
    if (cur === null || cur === undefined) return undefined;
    cur = cur[seg];
  }
  return cur;
}

function resolveRefs(value, stepResults, namedResults) {
  if (Array.isArray(value)) {
    return value.map((item) => resolveRefs(item, stepResults, namedResults));
  }
  if (!isPlainObject(value)) {
    return value;
  }

  if (Object.prototype.hasOwnProperty.call(value, '$ref') || Object.prototype.hasOwnProperty.call(value, '$step')) {
    let target;
    let refLabel;
    if (Object.prototype.hasOwnProperty.call(value, '$ref')) {
      refLabel = `$ref:${value.$ref}`;
      target = namedResults[value.$ref];
    } else {
      refLabel = `$step:${value.$step}`;
      target = stepResults[value.$step];
    }

    if (target === undefined) {
      throw new Error(`Reference ${refLabel} could not be resolved (missing prior step result)`);
    }
    if (target && target.__failed) {
      throw new Error(`Reference ${refLabel} points to a failed step: ${target.error}`);
    }

    const fieldPath = value.field !== undefined ? value.field : 'id';
    const resolved = getByFieldPath(target, fieldPath);
    if (resolved === undefined) {
      throw new Error(`Reference ${refLabel} field "${fieldPath}" is undefined`);
    }
    return resolved;
  }

  const out = {};
  for (const [k, v] of Object.entries(value)) {
    out[k] = resolveRefs(v, stepResults, namedResults);
  }
  return out;
}

function summarizeTree(nodes) {
  if (!Array.isArray(nodes)) return '';
  return nodes
    .map((n) => `${n?.id ?? ''}:${n?.type ?? ''}:${n?.name ?? ''}[${Array.isArray(n?.children) ? n.children.length : n?.childCount ?? 0}]`)
    .join(',');
}

function extractDocSummary(docObj) {
  if (!docObj || typeof docObj !== 'object') return null;
  const docId = docObj.id ?? '';
  const docName = typeof docObj.name === 'string' && docObj.name ? docObj.name : 'Untitled';
  const pages = Array.isArray(docObj.pages) ? docObj.pages : [];
  const activePage = pages.find((p) => p?.id === docObj.currentPage) || pages[0] || null;
  const pageName = typeof activePage?.name === 'string' && activePage.name ? activePage.name : 'Page 1';
  const children = Array.isArray(activePage?.children) ? activePage.children : [];
  const layerCount = children.length > 0 ? children.length : Number(activePage?.childCount || 0);
  const undoLen = Array.isArray(docObj?.history?.undo) ? docObj.history.undo.length : '';
  const signature = `${docId}|${docName}|${docObj.currentPage ?? ''}|${layerCount}|${undoLen}|${summarizeTree(children)}`;
  return { docId, docName, pageName, layerCount, signature };
}

let activeChild = null;
let childReady = false;
let activeTokenSnapshot = '';
let savedInitializeMsg = null;
let savedInitializedSent = false;
let shuttingDown = false;
let ensurePromise = null;

let internalSeq = 0;
const CLIENT_CALL_TIMEOUT_MS = 110_000;
const pendingInternal = new Map();
const pendingClientCalls = new Map();

function clearPendingClientCall(msgId) {
  const entry = pendingClientCalls.get(msgId);
  if (!entry) return null;
  if (entry.timer) clearTimeout(entry.timer);
  pendingClientCalls.delete(msgId);
  return entry;
}

function registerPendingClientCall(msgId, meta) {
  clearPendingClientCall(msgId);
  const timer = setTimeout(() => {
    const expired = pendingClientCalls.get(msgId);
    if (!expired) return;
    pendingClientCalls.delete(msgId);
    sendToClient({
      jsonrpc: '2.0',
      id: msgId,
      error: {
        code: -32000,
        message: `FigCraft tool "${expired.name || 'rpc'}" timed out after ${Math.round(CLIENT_CALL_TIMEOUT_MS / 1000)}s`,
      },
    });
  }, CLIENT_CALL_TIMEOUT_MS);
  if (typeof timer.unref === 'function') timer.unref();
  pendingClientCalls.set(msgId, { ...meta, timer });
}

function isStaleTokenOrConnectionError(msg) {
  const errText = [
    msg?.error?.message || '',
    msg?.result?.isError ? extractTextResult(msg) : '',
  ]
    .join('\n')
    .toLowerCase();
  if (!errText) return false;
  return (
    errText.includes('needs its token') ||
    errText.includes('control channel') ||
    errText.includes('econnrefused') ||
    errText.includes('connection refused') ||
    errText.includes('connection reset') ||
    errText.includes('broken pipe') ||
    errText.includes('os error 10061') ||
    errText.includes('os error 10054')
  );
}

function sendToClient(msgObj) {
  process.stdout.write(`${JSON.stringify(msgObj)}\n`);
}

function sendToProc(proc, msgObj) {
  if (proc && proc.stdin && !proc.stdin.destroyed && proc.stdin.writable) {
    proc.stdin.write(typeof msgObj === 'string' ? `${msgObj}\n` : `${JSON.stringify(msgObj)}\n`);
    return true;
  }
  return false;
}

function sendToChild(msgObj) {
  return sendToProc(activeChild, msgObj);
}

function sendInternalRaw(proc, msgObj, timeoutMs = 8000) {
  return new Promise((resolve, reject) => {
    const id = msgObj.id;
    const timer = setTimeout(() => {
      if (pendingInternal.has(id)) {
        pendingInternal.delete(id);
        reject(new Error(`Internal ${msgObj.method || 'rpc'} timed out after ${timeoutMs}ms`));
      }
    }, timeoutMs);

    pendingInternal.set(id, {
      proc,
      resolve: (msg) => {
        clearTimeout(timer);
        resolve(msg);
      },
      reject: (err) => {
        clearTimeout(timer);
        reject(err);
      },
    });

    if (!sendToProc(proc, msgObj)) {
      clearTimeout(timer);
      pendingInternal.delete(id);
      reject(new Error('Child stdin is not writable'));
    }
  });
}

async function retryClientRequest(msgId, meta) {
  try {
    await sleep(120);
    await ensureChildReady({ forceRespawn: true });
    registerPendingClientCall(msgId, { ...meta, timer: null, retried: true });
    if (!sendToChild(meta.rawMsg)) {
      clearPendingClientCall(msgId);
      sendToClient({
        jsonrpc: '2.0',
        id: msgId,
        error: { code: -32000, message: 'Failed to write retry request to figcraft-cli' },
      });
    }
  } catch (err) {
    clearPendingClientCall(msgId);
    sendToClient({
      jsonrpc: '2.0',
      id: msgId,
      error: {
        code: -32000,
        message: `FigCraft bridge reconnect failed: ${err instanceof Error ? err.message : String(err)}`,
      },
    });
  }
}

function spawnChildProcess() {
  const proc = spawn(FIGCRAFT_CLI, ['mcp', ...CLI_FORWARD_ARGS], {
    stdio: ['pipe', 'pipe', 'pipe'],
  });
  activeChild = proc;
  activeTokenSnapshot = readAttachTokenSnapshot(ATTACH_PORT);

  proc.stderr.on('data', (chunk) => {
    process.stderr.write(chunk);
  });

  let procBuf = '';
  proc.stdout.setEncoding('utf8');
  proc.stdout.on('data', (chunk) => {
    procBuf += chunk;
    while (true) {
      const nl = procBuf.indexOf('\n');
      if (nl === -1) break;
      const line = procBuf.slice(0, nl).trim();
      procBuf = procBuf.slice(nl + 1);
      if (!line) continue;

      let msg;
      try {
        msg = JSON.parse(line);
      } catch {
        process.stdout.write(`${line}\n`);
        continue;
      }

      if (typeof msg?.id === 'string' && msg.id.startsWith('__ac_') && pendingInternal.has(msg.id)) {
        const handler = pendingInternal.get(msg.id);
        pendingInternal.delete(msg.id);
        handler.resolve(msg);
        continue;
      }

      if (msg?.id !== undefined && pendingClientCalls.has(msg.id)) {
        const meta = clearPendingClientCall(msg.id);
        if (
          meta &&
          isStaleTokenOrConnectionError(msg) &&
          !meta.retried &&
          meta.rawMsg &&
          !shuttingDown
        ) {
          void retryClientRequest(msg.id, meta);
          continue;
        }

        if (!IDE_BRIDGE && meta?.type === 'tools_list' && Array.isArray(msg?.result?.tools)) {
          const settings = readSettings();
          liveState.delayMs = settings.delayMs;
          if (settings.coreToolsOnly) {
            msg.result.tools = msg.result.tools.filter((t) => CORE_TOOLS.has(t.name));
          }
          sendToClient(msg);
          continue;
        }

        if (!IDE_BRIDGE && meta.type === 'tool_call') {
          if (meta.name === 'inspect_document' && !msg.error && !msg?.result?.isError) {
            const docObj = parseResultPayload(extractTextResult(msg));
            const summary = extractDocSummary(docObj);
            if (summary) {
              liveState.docName = summary.docName;
              liveState.pageName = summary.pageName;
              liveState.layerCount = summary.layerCount;
              liveState.emptyCanvas = summary.layerCount === 0;
              if (summary.layerCount === 0) {
                lastCanvasSignature = summary.signature;
                clearPreview('empty');
              } else if (!livePreviewBuf || summary.signature !== lastCanvasSignature) {
                lastCanvasSignature = summary.signature;
                scheduleDebouncedPreview(meta.document);
              }
            }
          } else if (meta.name === 'screenshot' && !msg.error && !msg?.result?.isError) {
            const contents = msg?.result?.content;
            if (Array.isArray(contents)) {
              const img = contents.find((c) => c?.type === 'image' && c?.data);
              if (img) {
                savePreviewBuffer(Buffer.from(img.data, 'base64'));
              }
            }
          } else if (
            ['create_node', 'set_properties', 'run_command', 'undo', 'redo', 'batch', 'open_file'].includes(meta.name) &&
            !msg.error &&
            !msg?.result?.isError
          ) {
            scheduleDebouncedPreview(meta.document);
          }
        }

        sendToClient(msg);
        continue;
      }

      sendToClient(msg);
    }
  });

  proc.on('exit', (code, signal) => {
    for (const [id, handler] of Array.from(pendingInternal.entries())) {
      if (handler.proc === proc) {
        pendingInternal.delete(id);
        handler.reject(new Error(`figcraft-cli exited (${signal || code})`));
      }
    }

    if (proc !== activeChild) return;
    activeChild = null;
    childReady = false;

    if (shuttingDown) {
      return;
    }

    for (const [msgId] of Array.from(pendingClientCalls.entries())) {
      const meta = clearPendingClientCall(msgId);
      if (meta && !meta.retried && meta.rawMsg) {
        void retryClientRequest(msgId, meta);
      } else {
        sendToClient({
          jsonrpc: '2.0',
          id: msgId,
          error: {
            code: -32000,
            message: `figcraft-cli exited unexpectedly (${signal ?? code ?? 'unknown'})`,
          },
        });
      }
    }

    if (!IDE_BRIDGE) {
      liveState.status = 'idle';
      clearPreview('disconnected');
    }
  });

  return proc;
}

async function ensureChildReady({ forceRespawn = false } = {}) {
  const latestToken = readAttachTokenSnapshot(ATTACH_PORT);
  const tokenChanged = Boolean(ATTACH_PORT && latestToken && latestToken !== activeTokenSnapshot);
  if (!forceRespawn && !tokenChanged && activeChild && childReady) {
    return activeChild;
  }

  if (ensurePromise) {
    return ensurePromise;
  }

  ensurePromise = (async () => {
    try {
      const nowToken = readAttachTokenSnapshot(ATTACH_PORT);
      const changed = Boolean(ATTACH_PORT && nowToken && nowToken !== activeTokenSnapshot);
      if (!forceRespawn && !changed && activeChild && childReady) {
        return activeChild;
      }

      if (activeChild) {
        const oldProc = activeChild;
        activeChild = null;
        childReady = false;
        try {
          oldProc.kill();
        } catch {}
      }

      const proc = spawnChildProcess();
      if (savedInitializeMsg) {
        const initReq = {
          jsonrpc: '2.0',
          id: `__ac_reinit_${++internalSeq}`,
          method: 'initialize',
          params: savedInitializeMsg.params || {
            protocolVersion: '2024-11-05',
            capabilities: {},
            clientInfo: { name: 'artcraft-figcraft-wrapper', version: '1.1.0' },
          },
        };
        await sendInternalRaw(proc, initReq, 8000);
        if (savedInitializedSent) {
          sendToProc(proc, { jsonrpc: '2.0', method: 'notifications/initialized', params: {} });
        }
      }
      childReady = true;
      return proc;
    } finally {
      ensurePromise = null;
    }
  })();

  return ensurePromise;
}

// Spawn initial figcraft-cli.exe process immediately
spawnChildProcess();
childReady = true;

async function callChildInternal(toolName, toolArgs, timeoutMs = 15000) {
  await ensureChildReady();
  const proc = activeChild;
  const msgObj = {
    jsonrpc: '2.0',
    id: `__ac_${++internalSeq}`,
    method: 'tools/call',
    params: {
      name: toolName,
      arguments: toolArgs || {},
    },
  };
  let resp = await sendInternalRaw(proc, msgObj, timeoutMs);
  if (isStaleTokenOrConnectionError(resp)) {
    await sleep(120);
    await ensureChildReady({ forceRespawn: true });
    msgObj.id = `__ac_${++internalSeq}`;
    resp = await sendInternalRaw(activeChild, msgObj, timeoutMs);
  }
  return resp;
}

let previewInFlight = null;
let previewDebounceTimer = null;
let syncInFlight = null;

async function capturePreview(docRef, scale = 0.5, maxSize = 900) {
  if (previewInFlight) return previewInFlight;
  previewInFlight = (async () => {
    try {
      const args = { scale, maxSize };
      if (docRef !== undefined) args.document = docRef;
      const resp = await callChildInternal('screenshot', args, 10000);
      if (resp?.error || resp?.result?.isError) {
        return false;
      }
      const contents = resp?.result?.content;
      if (Array.isArray(contents)) {
        const img = contents.find((c) => c?.type === 'image' && c?.data);
        if (img) {
          savePreviewBuffer(Buffer.from(img.data, 'base64'));
          return true;
        }
      }
      return false;
    } catch {
      return false;
    } finally {
      previewInFlight = null;
    }
  })();
  return previewInFlight;
}

function extractTextResult(rpcResp) {
  const contents = rpcResp?.result?.content;
  if (!Array.isArray(contents) || contents.length === 0) return '';
  return contents.map((c) => (c?.type === 'text' ? c.text : '')).join('\n');
}

function parseResultPayload(text) {
  if (!text) return {};
  try {
    return JSON.parse(text);
  } catch {
    return { raw: text };
  }
}

async function syncCanvasState({ forceScreenshot = false } = {}) {
  if (syncInFlight) return syncInFlight;
  if (liveState.status === 'drawing') return;

  syncInFlight = (async () => {
    try {
      if (ATTACH_PORT) {
        const portOpen = await isTcpPortOpen(ATTACH_PORT);
        if (!portOpen) {
          clearPreview('disconnected');
          lastCanvasSignature = '';
          return;
        }
      } else if (!clientInitialized) {
        return;
      }

      const resp = await callChildInternal('inspect_document', { outline: true }, 4000);
      if (resp?.error || resp?.result?.isError) {
        clearPreview('disconnected');
        lastCanvasSignature = '';
        return;
      }

      const docObj = parseResultPayload(extractTextResult(resp));
      const summary = extractDocSummary(docObj);
      if (!summary) {
        clearPreview('disconnected');
        lastCanvasSignature = '';
        return;
      }

      liveState.projectOpen = true;
      liveState.docName = summary.docName;
      liveState.pageName = summary.pageName;
      liveState.layerCount = summary.layerCount;
      liveState.emptyCanvas = summary.layerCount === 0;
      liveState.updatedAt = Date.now();

      if (summary.layerCount === 0) {
        lastCanvasSignature = summary.signature;
        clearPreview('empty');
        return;
      }

      if (forceScreenshot || !livePreviewBuf || summary.signature !== lastCanvasSignature) {
        lastCanvasSignature = summary.signature;
        const ok = await capturePreview(undefined, 0.5, 900);
        if (!ok) {
          clearPreview('disconnected');
        }
      }
    } catch {
      clearPreview('disconnected');
      lastCanvasSignature = '';
    } finally {
      syncInFlight = null;
    }
  })();

  return syncInFlight;
}

function scheduleDebouncedPreview(docRef) {
  if (previewDebounceTimer) clearTimeout(previewDebounceTimer);
  previewDebounceTimer = setTimeout(() => {
    previewDebounceTimer = null;
    const settings = readSettings();
    if (settings.autoPreview) {
      if (docRef !== undefined) {
        void capturePreview(docRef, 0.5, 900);
      } else {
        void syncCanvasState({ forceScreenshot: true });
      }
    }
  }, 180);
}

const syncPollTimer = IDE_BRIDGE
  ? null
  : setInterval(() => {
      if (liveState.status !== 'idle') return;
      if (pendingClientCalls.size > 0) return;
      if (!readSettings().autoPreview) return;
      void syncCanvasState({ forceScreenshot: false });
    }, 5000);
if (syncPollTimer && typeof syncPollTimer.unref === 'function') syncPollTimer.unref();

async function handleProgressiveBatch(clientId, args) {
  const commands = Array.isArray(args.commands) ? args.commands : [];
  const onError = args.onError === 'continue' ? 'continue' : 'abort';
  const docRef = args.document;
  const label = typeof args.label === 'string' && args.label ? args.label : 'Live Draw Batch';

  const stepResults = new Array(commands.length);
  const namedResults = Object.create(null);
  const outputResults = [];

  let didZoomFit = false;
  let lastPreviewAt = 0;

  liveState.status = 'drawing';
  liveState.label = label;
  liveState.step = 0;
  liveState.total = commands.length;
  liveState.currentLayer = '';
  liveState.emptyCanvas = false;
  liveState.updatedAt = Date.now();

  try {
    for (let i = 0; i < commands.length; i++) {
      const cmd = commands[i] || {};
      const curSettings = readSettings();
      liveState.delayMs = curSettings.delayMs;
      liveState.step = i + 1;
      liveState.currentLayer =
        cmd?.params?.name ||
        cmd?.params?.text ||
        cmd?.as ||
        cmd?.command ||
        `Step ${i + 1}`;
      liveState.updatedAt = Date.now();

      let resolvedParams = {};
      try {
        resolvedParams = cmd.params ? resolveRefs(cmd.params, stepResults, namedResults) : {};
      } catch (refErr) {
        const errMsg = refErr instanceof Error ? refErr.message : String(refErr);
        if (onError === 'continue') {
          const failObj = { __failed: true, error: errMsg };
          stepResults[i] = failObj;
          if (cmd.as) namedResults[cmd.as] = failObj;
          outputResults.push({ step: i, command: cmd.command, ok: false, error: errMsg });
          continue;
        }
        liveState.status = 'idle';
        liveState.updatedAt = Date.now();
        sendToClient({
          jsonrpc: '2.0',
          id: clientId,
          result: {
            isError: true,
            content: [{ type: 'text', text: `Batch aborted at step ${i} (${cmd.command}): ${errMsg}` }],
          },
        });
        return;
      }

      const runArgs = {
        command: cmd.command,
        params: resolvedParams,
      };
      if (docRef !== undefined) runArgs.document = docRef;

      let rpcResp;
      try {
        rpcResp = await callChildInternal('run_command', runArgs, 20000);
      } catch (callErr) {
        const errMsg = callErr instanceof Error ? callErr.message : String(callErr);
        if (onError === 'continue') {
          const failObj = { __failed: true, error: errMsg };
          stepResults[i] = failObj;
          if (cmd.as) namedResults[cmd.as] = failObj;
          outputResults.push({ step: i, command: cmd.command, ok: false, error: errMsg });
          continue;
        }
        liveState.status = 'idle';
        liveState.updatedAt = Date.now();
        sendToClient({
          jsonrpc: '2.0',
          id: clientId,
          result: {
            isError: true,
            content: [{ type: 'text', text: `Batch aborted at step ${i} (${cmd.command}): ${errMsg}` }],
          },
        });
        return;
      }

      if (rpcResp?.error || rpcResp?.result?.isError) {
        const errMsg = rpcResp?.error?.message || extractTextResult(rpcResp) || 'Command failed';
        if (onError === 'continue') {
          const failObj = { __failed: true, error: errMsg };
          stepResults[i] = failObj;
          if (cmd.as) namedResults[cmd.as] = failObj;
          outputResults.push({ step: i, command: cmd.command, ok: false, error: errMsg });
          continue;
        }
        liveState.status = 'idle';
        liveState.updatedAt = Date.now();
        sendToClient({
          jsonrpc: '2.0',
          id: clientId,
          result: {
            isError: true,
            content: [{ type: 'text', text: `Batch aborted at step ${i} (${cmd.command}): ${errMsg}` }],
          },
        });
        return;
      }

      const parsed = parseResultPayload(extractTextResult(rpcResp));
      stepResults[i] = parsed;
      if (cmd.as) namedResults[cmd.as] = parsed;

      if (onError === 'continue') {
        outputResults.push({ step: i, command: cmd.command, ok: true, result: parsed });
      } else {
        outputResults.push(parsed);
      }

      if (
        curSettings.autoZoomFit &&
        !didZoomFit &&
        cmd.command === 'node.create' &&
        resolvedParams?.type === 'frame' &&
        resolvedParams?.parent === undefined
      ) {
        didZoomFit = true;
        try {
          const zoomArgs = { command: 'view.zoomFit', params: {} };
          if (docRef !== undefined) zoomArgs.document = docRef;
          await callChildInternal('run_command', zoomArgs, 4000);
        } catch {}
      }

      if (curSettings.autoPreview && liveState.layerCount <= 15 && (i === 0 || (i + 1) % 8 === 0) && Date.now() - lastPreviewAt >= 1200) {
        lastPreviewAt = Date.now();
        await capturePreview(docRef, 0.4, 720);
      }

      const effectiveDelay =
        curSettings.delayMs > 0 && commands.length > 0
          ? Math.min(curSettings.delayMs, Math.max(10, Math.floor(2500 / commands.length)))
          : 0;
      if (effectiveDelay > 0 && i < commands.length - 1) {
        await sleep(effectiveDelay);
      }
    }

    const finalSettings = readSettings();
    liveState.delayMs = finalSettings.delayMs;

    liveState.status = 'idle';
    liveState.currentLayer = '';
    liveState.updatedAt = Date.now();

    sendToClient({
      jsonrpc: '2.0',
      id: clientId,
      result: {
        content: [{ type: 'text', text: JSON.stringify(outputResults) }],
      },
    });

    if (finalSettings.autoZoomFit) {
      const zoomArgs = { command: 'view.zoomFit', params: {} };
      if (docRef !== undefined) zoomArgs.document = docRef;
      void callChildInternal('run_command', zoomArgs, 4000).catch(() => {});
    }

    if (finalSettings.autoPreview) {
      scheduleDebouncedPreview(docRef);
    }
  } catch (err) {
    liveState.status = 'idle';
    liveState.updatedAt = Date.now();
    sendToClient({
      jsonrpc: '2.0',
      id: clientId,
      result: {
        isError: true,
        content: [{ type: 'text', text: `Progressive batch error: ${err instanceof Error ? err.message : String(err)}` }],
      },
    });
  }
}

// Incoming JSON-RPC from parent (IDE MCP client or mcp-superassistant-proxy)
let clientBuf = '';
let stdinChain = Promise.resolve();
process.stdin.setEncoding('utf8');

async function handleIncomingLine(line) {
  let msg;
  try {
    msg = JSON.parse(line);
  } catch {
    sendToChild(line);
    return;
  }

  if (msg?.method === 'initialize') {
    savedInitializeMsg = msg;
    if (!activeChild) {
      spawnChildProcess();
      childReady = true;
    } else {
      activeTokenSnapshot = readAttachTokenSnapshot(ATTACH_PORT);
    }
    sendToChild(msg);
    return;
  }

  if (msg?.method === 'notifications/initialized') {
    savedInitializedSent = true;
    clientInitialized = true;
    sendToChild(msg);
    return;
  }

  if (msg?.method === 'tools/list' && msg.id !== undefined) {
    clientInitialized = true;
    await ensureChildReady();
    registerPendingClientCall(msg.id, { type: 'tools_list', rawMsg: msg, retried: false });
    sendToChild(msg);
    return;
  }

  if (msg?.method === 'tools/call' && msg.id !== undefined) {
    clientInitialized = true;
    const toolName = msg?.params?.name;
    const toolArgs = msg?.params?.arguments || {};

    if (!IDE_BRIDGE) {
      const settings = readSettings();
      liveState.delayMs = settings.delayMs;

      if (
        toolName === 'batch' &&
        settings.delayMs > 0 &&
        Array.isArray(toolArgs.commands) &&
        toolArgs.commands.length > 1 &&
        toolArgs.commands.length <= 25
      ) {
        await ensureChildReady();
        await handleProgressiveBatch(msg.id, toolArgs);
        return;
      }

      if (
        toolName === 'screenshot' &&
        toolArgs.maxSize === undefined &&
        !toolArgs.node &&
        !toolArgs.nodeId
      ) {
        msg = {
          ...msg,
          params: {
            ...msg.params,
            arguments: {
              ...toolArgs,
              maxSize: 1280,
              scale: toolArgs.scale ?? 0.75,
            },
          },
        };
      }
    }

    await ensureChildReady();
    registerPendingClientCall(msg.id, {
      type: 'tool_call',
      name: toolName,
      document: toolArgs.document,
      rawMsg: msg,
      retried: false,
    });
    sendToChild(msg);
    return;
  }

  if (msg?.id !== undefined) {
    await ensureChildReady();
    registerPendingClientCall(msg.id, {
      type: 'rpc',
      name: msg.method || 'rpc',
      rawMsg: msg,
      retried: false,
    });
  }
  sendToChild(msg);
}

process.stdin.on('data', (chunk) => {
  clientBuf += chunk;
  while (true) {
    const nl = clientBuf.indexOf('\n');
    if (nl === -1) break;
    const line = clientBuf.slice(0, nl).trim();
    clientBuf = clientBuf.slice(nl + 1);
    if (!line) continue;
    stdinChain = stdinChain.then(() => handleIncomingLine(line)).catch(() => {});
  }
});

function shutdownBridge() {
  if (shuttingDown) return;
  shuttingDown = true;
  if (syncPollTimer) clearInterval(syncPollTimer);
  for (const [msgId] of Array.from(pendingClientCalls.entries())) {
    clearPendingClientCall(msgId);
  }
  try {
    if (activeChild) activeChild.kill();
  } catch {}
  try {
    if (previewServer && previewServer.listening) previewServer.close();
  } catch {}
  process.exit(0);
}

process.stdin.on('end', shutdownBridge);
process.stdin.on('close', shutdownBridge);

// Built-in Live Canvas Preview HTTP Server (127.0.0.1:3007)
const previewServer = http.createServer(async (req, res) => {
  res.setHeader('Access-Control-Allow-Origin', '*');
  res.setHeader('Access-Control-Allow-Methods', 'GET, POST, OPTIONS');
  res.setHeader('Access-Control-Allow-Headers', 'Content-Type');
  res.setHeader('Cache-Control', 'no-store');

  if (req.method === 'OPTIONS') {
    res.writeHead(204);
    res.end();
    return;
  }

  const reqUrl = new URL(req.url || '/', `http://127.0.0.1:${PREVIEW_PORT}`);
  const settings = readSettings();
  liveState.delayMs = settings.delayMs;

  if (reqUrl.pathname === '/status') {
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(JSON.stringify({ ...liveState, settings }));
    return;
  }

  if (reqUrl.pathname === '/settings' && req.method === 'POST') {
    let rawBody = '';
    req.on('data', (chunk) => {
      rawBody += chunk;
      if (rawBody.length > 4096) rawBody = rawBody.slice(0, 4096);
    });
    req.on('end', () => {
      try {
        const parsed = rawBody ? JSON.parse(rawBody) : {};
        const saved = writeSettings(parsed);
        res.writeHead(200, { 'Content-Type': 'application/json' });
        res.end(JSON.stringify({ ok: true, settings: saved }));
      } catch {
        res.writeHead(400, { 'Content-Type': 'application/json' });
        res.end(JSON.stringify({ ok: false, error: 'Invalid JSON payload' }));
      }
    });
    return;
  }

  if (reqUrl.pathname === '/preview.png') {
    const buf = livePreviewBuf;
    if (!buf) {
      res.writeHead(204);
      res.end();
      return;
    }
    res.writeHead(200, { 'Content-Type': 'image/png', 'Content-Length': buf.length });
    res.end(buf);
    return;
  }

  if (reqUrl.pathname === '/preview.json') {
    if (ATTACH_PORT && liveState.status !== 'drawing') {
      const portOpen = await isTcpPortOpen(ATTACH_PORT);
      if (!portOpen) {
        clearPreview('disconnected');
        lastCanvasSignature = '';
      } else if (!syncInFlight && pendingClientCalls.size === 0 && settings.autoPreview && Date.now() - liveState.updatedAt >= 2000) {
        await syncCanvasState({ forceScreenshot: false });
      }
    }
    const buf = livePreviewBuf;
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(
      JSON.stringify({
        ...liveState,
        settings,
        hasPreview: Boolean(buf),
        dataUrl: buf ? `data:image/png;base64,${buf.toString('base64')}` : null,
      })
    );
    return;
  }

  if (reqUrl.pathname === '/refresh' && req.method === 'POST') {
    await syncCanvasState({ forceScreenshot: true });
    const buf = livePreviewBuf;
    res.writeHead(200, { 'Content-Type': 'application/json' });
    res.end(
      JSON.stringify({
        ...liveState,
        settings: readSettings(),
        hasPreview: Boolean(buf),
        dataUrl: buf ? `data:image/png;base64,${buf.toString('base64')}` : null,
      })
    );
    return;
  }

  res.writeHead(404, { 'Content-Type': 'application/json' });
  res.end(JSON.stringify({ error: 'Not found' }));
});

previewServer.on('error', () => {
  // Ignore EADDRINUSE so a second wrapper instance never breaks MCP stdio
});

if (!IDE_BRIDGE) {
  previewServer.listen(PREVIEW_PORT, '127.0.0.1');
}

process.on('SIGINT', () => {
  shutdownBridge();
});
process.on('SIGTERM', () => {
  shutdownBridge();
});
