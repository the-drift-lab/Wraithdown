# WraithDown Installation Guide

## Installation Options

### Simple Download (Recommended)
1. Download `WraithDown.exe` (~4 MB portable executable) from [Releases](https://github.com/the-drift-lab/Wraithdown/releases)
2. Double-click to run
3. On first launch, WraithDown automatically downloads the Ghostwriter AI model (`Qwen3-4B-Instruct-2507-Q4_K_S.gguf`, ~2.22 GiB) once from [Hugging Face](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) into `%LOCALAPPDATA%\WraithDown\models\`
4. Once downloaded, WraithDown runs **100% offline** — and future app updates only require replacing the ~4 MB `WraithDown.exe`

> **Manual / Offline Model Setup:** If you already have `Qwen3-4B-Instruct-2507-Q4_K_S.gguf` on disk, place it at `%LOCALAPPDATA%\WraithDown\models\ghostwriter-qwen3-4b.gguf` before launching and WraithDown will skip the download automatically.

### From Source Code
```bash
# Default lightweight build (~4 MB)
python build_wraithdown.py

# Optional single-file air-gapped build with embedded GGUF model (~2.22 GiB)
python build_wraithdown.py --bundle-model path/to/Qwen3-4B-Instruct-2507-Q4_K_S.gguf
```

---
**No admin rights required!** All installation works as a standard user. ✨👻
