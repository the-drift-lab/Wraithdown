# Contributing to WraithDown

Thank you for your interest in contributing! Here's how to get started.

## Development Setup

### Prerequisites
- Python 3.8+
- .NET Framework 4.x (comes with Windows)
- WebView2 Runtime (usually pre-installed on modern Windows)

### Building from Source

```bash
python build_wraithdown.py  # Creates lightweight WraithDown.exe (~4 MB)
# Or for an air-gapped single-file build with an embedded GGUF model:
python build_wraithdown.py --bundle-model path/to/Qwen3-4B-Instruct-2507-Q4_K_S.gguf
```

The build script embeds all web assets as PE overlay resources within the executable using .NET Framework csc.exe:

| Resource | Purpose |
|----------|---------|
| `wraithdown.html` | Main UI HTML/CSS/JS bundle |
| `wraithdown.ico` | App icon and toolbar SVG logo resource |
| `vendor/marked.min.js` | Markdown parser for preview pane |
| `vendor/hljs.min.js` | Syntax highlighting (v11.9.0) |
| `vendor/mermaid.min.js` | Diagram rendering (v10.6.1) |
| `vendor/katex/*` | Math typesetting library + fonts |

## File Structure

```
├── wraithdown.html            # Main UI HTML/CSS/JS bundle
├── WraithDownApp.cs           # C# host code for WebView2 native integration
├── web/vendor/                # Third-party libraries bundled with the app
│   ├── hljs.min.js            # Syntax highlighting (v11.9.0)
│   ├── mermaid.min.js         # Diagram rendering (v10.6.1)
│   └── katex/*                # Math typesetting library + fonts
├── build_wraithdown.py        # Build script that creates WraithDown.exe
├── README.md                  # Project overview and features
├── LICENSE                    # MIT License terms
└── .github/                   # GitHub configuration files
    └── screenshots/           # UI screenshot placeholders
```

## Architecture Overview

```
┌───────────────┐     ┌──────────────┐    ┌───────────────┐
│   WraithDown  │◄──►│ llama-server │◄──►│   Qwen3-4B    │
│ WebView2 UI    │ NDJSON stream     │ GGUF model        │
└───────────────┘                      └───────────────┘
```

### Key Components:
1. **WebView2 Integration**: Native Windows window hosting via C# WinForms host code
2. **Local AI Model**: Qwen3-4B-Instruct-2507-GGUF (`Q4_K_S`, ~2.22 GiB) downloaded once on first launch from Hugging Face into `%LOCALAPPDATA%\WraithDown\models\` (or optionally embedded via `--bundle-model`)
3. **Streaming Backend**: llama-server provides NDJSON streaming API for real-time chat responses
4. **Syntax Highlighting**: highlight.js v11.9.0 bundled for markdown code blocks
5. **Math Rendering**: KaTeX library + fonts for LaTeX equation typesetting
6. **Diagrams**: Mermaid v10.6.1 supports flowcharts, sequence diagrams, etc.

## Update Checking Mechanism

WraithDown checks GitHub releases on first save in Settings:
- Compares current version (`localStorage.wraithdown_version_v4`) against latest release tag
- Shows dialog if new version available, opens browser tab when user accepts update prompt
- Silent failure by design — app works fully offline even without internet connectivity

**Update checker location**: `web/update-check.js` (loaded dynamically on first settings save)

## Testing Your Changes

1. Build the executable:
   ```bash
   python build_wraithdown.py  # Creates lightweight WraithDown.exe (~4 MB)
   ```

2. Launch and test features:
   - Model dropdown should show only Ghostwriter / Off (no AI) / Custom entry
   - Settings modal saves correctly to localStorage with `wraithdown_*` keys
   - Preview pane renders math, diagrams, syntax highlighting offline
   - Chat sidebar streams NDJSON responses from llama-server

3. Check browser console for errors using DevTools API (future feature).

## Code Style Guidelines

- Keep JavaScript modular within `wraithdown.html` — use functions over global variables where possible
- All localStorage keys should be prefixed with `wraithdown_` to avoid conflicts
- Maintain consistency in naming: camelCase for JS variables/functions, PascalCase for CSS classes
- Test on Windows 10/11 before submitting PRs

## Pull Request Process

1. Fork the repository and create a feature branch
2. Make your changes following code style guidelines above
3. Run `python build_wraithdown.py` to verify executable builds successfully
4. Submit pull request with clear description of changes
5. Include screenshots or screen recording if UI changes are involved

## License

By contributing, you agree that your contributions will be licensed under the MIT License - see [LICENSE](LICENSE) file for details.

---

**WraithDown**: Where ghosts write stories in shadow. ✨👻