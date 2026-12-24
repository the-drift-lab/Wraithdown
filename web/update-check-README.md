# Update Checker Module

GitHub releases-based update checker for WraithDown.

## Functionality:
- Queries `https://api.github.com/repos/the-drift-lab/Wraithdown/releases/latest` on first settings save
- Compares current version (from localStorage `wraithdown_version_v4`) against latest GitHub release tag
- Shows confirm dialog if new version is found with release notes and download URL
- Opens browser tab to releases page when user accepts update prompt
- Silently fails offline - app works fully offline without internet dependency

## Integration:
Imported dynamically via `import('./web/update-check.js')` in `wraithdown.html` init code.
Exposes global function `window.checkForWraithdownUpdates()` for background checks.

## Version Tracking:
- Stored in localStorage key: `wraithdown_version_v4`
- Default initial value: `'1.0.0'`
- Updated automatically when user downloads new version from GitHub releases page