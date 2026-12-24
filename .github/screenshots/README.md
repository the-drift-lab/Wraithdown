# Screenshots

This directory will contain screenshots of WraithDown in action for the GitHub repository README and release page.

## Recommended screenshots:

1. **main-editor.png** — Main view showing editor pane, preview pane (with rendered math/diagrams), chat sidebar open with Ghostwriter conversation
2. **settings-modal.png** — Settings modal displaying model selection dropdown, workspace layout options, font customization
3. **update-dialog.png** — Update checker dialog prompting user to download new version from GitHub releases

## How to capture screenshots:

### Windows (using PowerShell + .NET):
```powershell
# Launch app with WebView2 debugging enabled
.\WraithDown.exe --enable-gpu --disable-features=msWebOOUI,msPdfOOUI
# Use Snipping Tool or ShareX for manual captures
```

### Automated capture using C# host code (future feature):
Add `--screenshot` flag to `build_wraithdown.py` that launches app and uses WebView2's DevTools API to save PNG screenshots.

## Current files:
*(none yet - run WraithDown.exe first)*