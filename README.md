# WraithDown — Offline AI Writing Assistant

**Local-first Markdown Studio with built-in Ghostwriter AI.** Lightweight `~4 MB` Windows executable that downloads the local Qwen3-4B-Instruct model once on first launch and runs **100% offline** thereafter.

## Installation

### Simple Download (Recommended)
1. Download `WraithDown.exe` (~4 MB) from [Releases](https://github.com/the-drift-lab/Wraithdown/releases) and double-click to run!
2. On first launch, WraithDown automatically downloads the Ghostwriter AI model (`Qwen3-4B-Instruct-2507-Q4_K_S.gguf`, ~2.22 GiB) once from [Hugging Face](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) into `%LOCALAPPDATA%\WraithDown\models\`.
3. After that one-time setup, WraithDown works **completely offline** — and future app updates are just ~4 MB without re-downloading the model.

**That's it!** No installer wizard or admin rights required.

> **Offline-first note:** If you launch WraithDown without an internet connection before the model has been downloaded, the Markdown editor, live preview, KaTeX math, Mermaid diagrams, and export features still work immediately.

### From Source
```bash
# Default lightweight build (~4 MB — downloads Ghostwriter model on first launch)
python build_wraithdown.py

# Optional air-gapped build (~2.22 GiB — embeds a local GGUF model directly into the .exe)
python build_wraithdown.py --bundle-model path/to/Qwen3-4B-Instruct-2507-Q4_K_S.gguf
```

## Features

- 🖋️ **Ghostwriter Chat**: Local Qwen3-4B-Instruct AI model powered by `llama-server`
- 📝 **Markdown Editor** with syntax highlighting, LaTeX math (KaTeX), and diagrams (Mermaid)
- 🔧 **100% Offline After Setup**: One-time model download from Hugging Face, then zero internet required
- ⚡ **Lightweight Updates**: ~4 MB portable `.exe` keeps app downloads and updates fast
- 💾 **Local Storage**: Your documents stay on your machine — zero cloud dependency

## Configuration

### Model Selection (Settings → Model dropdown)
- `Ghostwriter (Bundled, Offline)` — local Qwen3-4B-Instruct model (~4 billion parameters, cached in `%LOCALAPPDATA%\WraithDown\models\`)
- `Off (no AI)` — disables all AI features completely
- Custom entry for advanced users with external Ollama/LM Studio servers

### Workspace Layout
Reorder editor/preview panes via Settings modal to match your workflow preference.

## Architecture

```
┌───────────────┐     ┌──────────────┐    ┌──────────────────────────────┐
│   WraithDown  │◄──► │ llama-server │◄──►│ Qwen3-4B-Instruct GGUF       │
│  WebView2 UI  │     │ NDJSON stream│    │ (%LOCALAPPDATA%\WraithDown)  │
└───────────────┘     └──────────────┘    └──────────────────────────────┘
```

**Why on-demand model download?**
- Keeps `WraithDown.exe` at ~4 MB (well within GitHub Releases' 2 GiB per-asset limit)
- Users only download the ~2.22 GiB model once from Hugging Face (`unsloth/Qwen3-4B-Instruct-2507-GGUF`) instead of re-downloading it on every app release
- Supports optional `--bundle-model` PE-overlay embedding if you need a single-file air-gapped build

**File Structure:**
- `wraithdown.html`: Main HTML application (embedded in exe as managed resource)
- `WraithDownApp.cs`: C# host code for WebView2 native integration, first-run model download, and `llama-server` lifecycle
- `web/vendor/`: Third-party libraries bundled with the app
- `build_wraithdown.py`: Build script that creates `WraithDown.exe`

## Update Checking

WraithDown checks GitHub releases on first save in Settings:
- Compares current version (`localStorage.wraithdown_version_v4`) against latest release tag
- Shows dialog if new version available, opens browser tab when user accepts update prompt
- Silent failure by design — app works fully offline even without internet connectivity

**Update checker location**: `web/update-check.js` (loaded dynamically on first settings save)

## Building from Source

### Prerequisites
- Python 3.8+
- .NET Framework 4.x (comes with Windows)
- WebView2 Runtime (usually pre-installed on modern Windows)
- WebView2 SDK DLLs (`Microsoft.Web.WebView2.WinForms.dll`, `Microsoft.Web.WebView2.Core.dll`, `WebView2Loader.dll`) in the repo root or passed via `--dll-dir`

### Build Steps
```bash
python build_wraithdown.py
# Output: WraithDown.exe (~4 MB; downloads Ghostwriter model once on first launch)
```

The build script embeds all web assets as managed resources within the executable using .NET Framework `csc.exe`:

| Resource | Purpose |
|----------|---------|
| `wraithdown.html` | Main UI HTML/CSS/JS bundle |
| `wraithdown.ico` | App icon resource |
| `vendor/marked.min.js` | Markdown parser for preview pane |
| `vendor/hljs.min.js` | Syntax highlighting (v11.9.0) |
| `vendor/mermaid.min.js` | Diagram rendering (v10.6.1) |
| `vendor/katex/*` | Math typesetting library + fonts |

## License

MIT License — see [LICENSE](LICENSE) file for details.

### Third-party Libraries Included

| Library | Version | License | Usage |
|---------|---------|---------|-------|
| highlight.js | v11.9.0 | BSD-3-Clause | Syntax highlighting in preview pane |
| mermaid | v10.6.1 | MIT | Diagram rendering (flowcharts, sequence diagrams) |
| KaTeX | v0.16.9 | MIT | Math typesetting and font rendering |
| marked.js | latest | MIT | Markdown parsing for live preview |

### Model
**Qwen3-4B-Instruct-2507-GGUF (`Q4_K_S` quantization, ~2.22 GiB)** — 4-billion parameter instruction-tuned model hosted on [Hugging Face](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) and cached locally on first launch.

## Support

For issues, questions, or feature requests, please visit the [GitHub repository](https://github.com/the-drift-lab/Wraithdown).

---

**WraithDown**: Where ghosts write stories in shadow. ✨👻
