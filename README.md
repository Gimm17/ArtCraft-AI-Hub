<div align="center">
  <img src="app_icon.png" alt="ArtCraft AI Hub Icon" width="88" height="88" />
  <h1>ArtCraft AI Hub</h1>
  <p>
    <strong>Executive Studio Bridge, Multi-Client MCP Sync &amp; Skills Control Center (v2.8)</strong><br />
    Orchestrate all <strong>8 ArtCraft Suite desktop apps</strong> alongside <strong>Google Antigravity</strong>, <strong>Claude Code CLI</strong>, <strong>OpenAI Codex</strong>, <strong>Claude Desktop</strong>, and <strong>Gemini Web</strong> from one <strong>Warm Compact Studio</strong> desktop console.
  </p>

  <p>
    <img src="https://img.shields.io/badge/.NET-8.0%20WPF-359FA0?style=for-the-badge&logo=dotnet" alt=".NET 8 WPF" />
    <img src="https://img.shields.io/badge/Platform-Windows-172B2D?style=for-the-badge&logo=windows" alt="Windows" />
    <img src="https://img.shields.io/badge/Suite-8%20Apps%20%2B%20Omni-FF8C52?style=for-the-badge" alt="8 Apps + Omni" />
    <img src="https://img.shields.io/badge/UI-Warm%20Compact%20Studio-F2DEAA?style=for-the-badge&labelColor=172B2D" alt="Warm Compact Studio" />
    <a href="https://github.com/Gimm17/ArtCraft-Studio-MCP">
      <img src="https://img.shields.io/badge/Companion-ArtCraft--Studio--MCP-287C7D?style=for-the-badge&logo=googlechrome" alt="ArtCraft Studio MCP Extension" />
    </a>
  </p>

  <p>
    <a href="#-screenshots">Screenshots</a> •
    <a href="#-download--auto-update">Download</a> •
    <a href="#-core-modules">Core Modules</a> •
    <a href="#-suite-port--mode-matrix">Port Matrix</a> •
    <a href="#-standalone-vs-paired-mode-supercharged-with-chrome-extension">Standalone vs. Paired</a> •
    <a href="#-build--run-from-source">Build &amp; Setup</a>
  </p>
</div>

---

## 📦 Download & Auto-Update

Download ready-to-run Windows builds directly from [**GitHub Releases**](https://github.com/Gimm17/ArtCraft-AI-Hub/releases) *(no .NET Runtime installation required — self-contained `win-x64`)*:

| Artifact | Best For |
| :--- | :--- |
| **`ArtCraft-AI-Hub-Setup-v*.exe`** | Standard Windows installer (Start Menu &amp; Desktop shortcuts, uninstaller, installs cleanly to `%LocalAppData%\ArtCraftAIHub`). |
| **`ArtCraft-AI-Hub-Portable-v*-win-x64.exe`** | Instant single-file portable launch (double-click and run anywhere). |
| **`ArtCraft-AI-Hub-Portable-v*-win-x64.zip`** | Complete portable bundle including `Start_Gemini_Web_MCP.bat` &amp; `gemini-proxy/` scripts. |

> **Built-in Update Notifier:** ArtCraft AI Hub automatically checks GitHub Releases on startup (or manually via **Check Update** in the titlebar / footer) and displays an in-app banner with **1-click Download &amp; Install** whenever you publish a new `v*` release.

---

## 📸 Screenshots

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <strong>1. Live Bridge &amp; 8-App Matrix</strong><br />
      <sub>Real-time port polling (2s heartbeat) • Gemini Web MCP strip (:3006/:3007) • Live / CLI / Off mode switcher • Deep Ink telemetry stream</sub>
      <br /><br />
      <img src="assets/screenshots/01-live-bridge-apps.jpg" alt="ArtCraft AI Hub - Live Bridge & Apps" width="100%" />
    </td>
    <td width="50%" align="center" valign="top">
      <strong>2. Agent Skills Matrix (22 Curated Triggers)</strong><br />
      <sub>Instant search (`Ctrl+K`) • App &amp; Anti-Slop filter chips • 1-click prompt copy • AI runtime sync</sub>
      <br /><br />
      <img src="assets/screenshots/02-skills-matrix.jpg" alt="ArtCraft AI Hub - Agent Skills Matrix" width="100%" />
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <strong>3. Live MCP Console (JSON-RPC 2.0)</strong><br />
      <sub>Per-app command presets • JSON payload formatter • Direct TCP &amp; Stdio RPC execution (`Ctrl+Enter`) • Formatted response inspector</sub>
      <br /><br />
      <img src="assets/screenshots/03-live-mcp-console.png" alt="ArtCraft AI Hub - Live MCP Console" width="100%" />
    </td>
    <td width="50%" align="center" valign="top">
      <strong>4. Status Sync &amp; AI Runtimes Config</strong><br />
      <sub>One-click sync to Antigravity, Claude Code CLI, OpenAI Codex (`TOML`), &amp; Claude Desktop • Live port topology table</sub>
      <br /><br />
      <img src="assets/screenshots/04-sync-config.jpg" alt="ArtCraft AI Hub - Sync & Config" width="100%" />
    </td>
  </tr>
</table>

---

## ✨ Core Modules

| Module | What It Does |
| :--- | :--- |
| **Live Bridge & Apps** | Launch, focus, stop, and monitor all 8 ArtCraft apps (`FigCraft`, `GridCraft`, `LightCraft`, `DesignCraft`, `DeckCraft`, `WordCraft`, `PhotoCraft`, `Craft Anything`) in `Live` (GUI bridge) or `CLI` (headless) mode with live RAM/PID/ping telemetry and active document inspection. |
| **Gemini Web MCP Strip** | Starts/stops the local SSE MCP proxy (`:3006/sse`), switches between single-app profiles (`FigCraft Studio`, `WordCraft`, `DeckCraft`, `DesignCraft`, `LightCraft`, `PhotoCraft`, or `All Craft Suite`), tunes Live Draw animation speed (`0ms` / `50ms` / `110ms` + `ZoomFit` + `:3007` preview), and arranges a `42% / 58%` Split Studio window beside Chrome. |
| **Agent Skills Matrix** | Searchable 2-column catalog of 22 structured workflow cards covering FigCraft editorial layout, Anti-Slop WCAG contrast, GridCraft Python analytics, LightCraft RAW color grading, PhotoCraft raster compositing, DesignCraft IMRaD publishing, DeckCraft pitch decks, WordCraft documents, GSAP motion, and Craft Anything / REA analysis. |
| **Live MCP Console** | Test raw `tools/call` JSON-RPC payloads directly against live app sockets or stdio CLIs with per-app presets (`inspect_document`, `batch`, `doc_render_preview`, `command_batch`, `render_page`, `ui_screenshot`). |
| **Multi-Client Config Sync** | Atomically updates `mcpServers` / `[mcp_servers]` entries across **Google Antigravity** (`mcp_config.json`), **Claude Code CLI** (`.claude.json`), **OpenAI Codex** (`config.toml`), and **Claude Desktop** (`claude_desktop_config.json`). |

---

## 🔌 Suite Port & Mode Matrix

| App | Live Port / Transport | Live Flag | Headless / CLI Mode |
| :--- | :--- | :--- | :--- |
| **FigCraft** | `:7980` | `mcp --attach 7980 --timeout 300` | `mcp --headless` (sandboxed `Agents\FigCraft`) |
| **GridCraft** | `:7979` | `mcp --connect 7979` | `mcp` |
| **LightCraft** | `:7981` | `mcp --connect 7981` | `mcp` |
| **DesignCraft** | `:7978` | `mcp --connect 7978` | `mcp` |
| **DeckCraft** | `:7977` | `mcp --connect 7977` | `mcp` |
| **WordCraft** | `:7976` | `mcp --connect 127.0.0.1:7976` | `mcp` |
| **PhotoCraft** | `:7982` | `mcp --bridge 127.0.0.1:7982` (`photocraft.exe --control 7982`) | `mcp` (sandboxed `Agents\PhotoCraft`) |
| **Craft Anything** | `Stdio` | `mcp` | `mcp` |
| **ArtCraft Omni Studio** | `Stdio` | `artcraft-mcp.exe` (61 tools) | `artcraft-mcp.exe` |

---

## 🌐 Standalone vs. Paired Mode (Supercharged with Chrome Extension)

**ArtCraft AI Hub** works cleanly on its own — and becomes dramatically more capable when paired with its companion Chrome extension, [**ArtCraft Studio — MCP Bridge**](https://github.com/Gimm17/ArtCraft-Studio-MCP):

| Mode | Best For | What You Get |
| :--- | :--- | :--- |
| **Standalone Mode** *(Desktop App Only)* | Native desktop & CLI AI runtimes (**Google Antigravity**, **Claude Code CLI**, **OpenAI Codex**, **Claude Desktop**) | Full 8-App live launcher & port monitor (`7976–7982` + `Stdio`), 4-runtime MCP config auto-sync, 22-card Agent Skills Matrix, Direct JSON-RPC Console, and built-in GitHub Release auto-updater. |
| **Paired Mode** *(`ArtCraft AI Hub` + [`ArtCraft-Studio-MCP`](https://github.com/Gimm17/ArtCraft-Studio-MCP))* | Full desktop + browser orchestration in **Gemini Web**, **ChatGPT**, **Claude**, **Perplexity**, **Grok**, and more | Everything in Standalone **plus**: 1-click `:3006/sse` Web Bridge, per-app profile switching (`FigCraft`, `WordCraft`, `DeckCraft`, `DesignCraft`, `LightCraft`, `PhotoCraft`, `All Craft Suite`), `:3007` real-time progressive Live Draw streaming (`0ms` / `50ms` / `110ms` + `Auto ZoomFit`), automatic `No project open` sync when apps close, and coordinated `42% Chrome / 58% Desktop App` Split Studio layout. |

### How Paired Mode Works Under the Hood
1. **SSE Proxy (`http://localhost:3006/sse`):** Managed via `gemini-proxy/` (`@srbhptl39/mcp-superassistant-proxy`) or standalone via `Start_Gemini_Web_MCP.bat`.
2. **Progressive Live Draw Wrapper (`http://127.0.0.1:3007`):** `gemini-proxy/artcraft-figcraft-wrapper.mjs` intercepts `batch` calls, resolves `$ref` / `$step` layer references step-by-step, triggers `view.zoomFit`, streams live canvas previews to `:3007/preview.json`, and clears stale previews immediately with `No project open` whenever the target app closes.
3. **Prefer Browser-Only Without `.exe`?** Visit [**Gimm17/ArtCraft-Studio-MCP**](https://github.com/Gimm17/ArtCraft-Studio-MCP) — the Chrome extension also runs completely standalone on Windows, macOS, and Linux with no desktop `.exe` required.

---

## 🛠️ Build & Run From Source

### Prerequisites
- **Windows 10 / 11**
- [**.NET 8 SDK**](https://dotnet.microsoft.com/download/dotnet/8.0) (`net8.0-windows`)
- [**Node.js 22+**](https://nodejs.org/) *(for the optional Gemini Web MCP proxy in `gemini-proxy/`)*
- Installed ArtCraft suite executables under `C:\Program Files\ArtCraft\` *(custom paths can be edited at the top of `MainWindow.xaml.cs`)*

### 1. Install Gemini Web Proxy Dependencies
```powershell
cd gemini-proxy
npm install
```

### 2. Build & Publish ArtCraft AI Hub
```powershell
dotnet publish -c Release -o publish
```

Run the published executable:
```powershell
.\publish\ArtCraftAIHub.exe
```

### 3. Optional Standalone Proxy Launch
```powershell
.\Start_Gemini_Web_MCP.bat
```

### 4. Build & Publish Release Artifacts (Setup EXE + Portable EXE/ZIP)
```powershell
.\scripts\build-release.ps1            # Builds Setup EXE + Portable EXE & ZIP into release-assets\
.\scripts\build-release.ps1 -Upload    # Builds and uploads directly to GitHub Releases via gh CLI
```

---

## 📁 Repository Structure

```text
ArtCraft-AI-Hub/
├── ArtCraftAIHub.csproj                  # .NET 8 WPF project definition
├── App.xaml / App.xaml.cs                # Application entry & exception safety net
├── MainWindow.xaml / MainWindow.xaml.cs  # Warm Compact Studio UI, port polling, sync & RPC engine
├── Start_Gemini_Web_MCP.bat              # Standalone launcher for the :3006 SSE MCP proxy
├── app_icon.png / icon.ico               # Coral #FF8C52 ArtCraft Hub brand icons
├── gemini-proxy/
│   ├── package.json                      # @srbhptl39/mcp-superassistant-proxy runtime dependency
│   └── artcraft-figcraft-wrapper.mjs     # Live Draw progressive batch engine & :3007 preview server
└── assets/
    └── screenshots/                      # UI showcase screenshots (4 views)
```

---

## 🎨 Design System Tokens

Built with the **Warm Compact Studio** palette (zero generic slate/dark-card bloat):
- **Canvases & Surfaces:** `#FFF0C5` Warm Cream Canvas · `#FFF8E6` Elevated Card · `#F5E2B2` Left Rail · `#F3DFAD` Table Header · `#D6BE85` Crisp Warm Hairline
- **Accents & Ink:** `#FF8C52` Coral CTA · `#359FA0` / `#287C7D` Studio Teal · `#8AD6D1` Mint Badge · `#172B2D` Deep Ink Text & Console Surface
