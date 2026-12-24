"""Build WraithDown Windows executable from source.

By default, builds a lightweight (~4 MB) WraithDown.exe suitable for GitHub Releases.
On first launch, WraithDown automatically downloads the Ghostwriter model
(Qwen3-4B-Instruct-2507-Q4_K_S.gguf, ~2.22 GiB) once from Hugging Face into
%LOCALAPPDATA%\\WraithDown\\models\\ and runs 100% offline thereafter.

Pass --bundle-model [path] to append a local GGUF model file as a PE overlay
for fully air-gapped single-file builds.
"""
from __future__ import annotations

import argparse
import os
import subprocess
import sys

ROOT_DIR = os.path.dirname(os.path.abspath(__file__))


def build_exe(bundle_model: str | None = None, dll_dir: str | None = None) -> str:
    """Compile C# source into standalone .exe with embedded web assets using .NET Framework csc.exe."""
    print("[WraithDown Build] Compiling executable...")
    csc_path = r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    ref_dir = os.path.abspath(dll_dir) if dll_dir else ROOT_DIR

    required_dlls = [
        "Microsoft.Web.WebView2.WinForms.dll",
        "Microsoft.Web.WebView2.Core.dll",
        "WebView2Loader.dll",
    ]
    missing = [d for d in required_dlls if not os.path.isfile(os.path.join(ref_dir, d))]
    if missing:
        raise FileNotFoundError(
            f"Missing WebView2 DLLs in {ref_dir}: {', '.join(missing)}. "
            "Place them in the project root or pass --dll-dir <path>."
        )

    exe_path = os.path.join(ROOT_DIR, "WraithDown.exe")
    cmd = [
        csc_path,
        "/nologo",
        "/target:winexe",
        "/platform:x64",
        "/out:" + exe_path,
        "/win32icon:" + os.path.join(ROOT_DIR, "wraithdown.ico"),
        "/reference:" + os.path.join(ref_dir, "Microsoft.Web.WebView2.WinForms.dll"),
        "/reference:" + os.path.join(ref_dir, "Microsoft.Web.WebView2.Core.dll"),
        "/reference:System.Web.Extensions.dll",
        "/resource:" + os.path.join(ROOT_DIR, "wraithdown.html") + ",wraithdown.html",
        "/resource:" + os.path.join(ROOT_DIR, "wraithdown.ico") + ",wraithdown.ico",
        "/resource:" + os.path.join(ROOT_DIR, "marked.min.js") + ",vendor/marked.min.js",
        "/resource:" + os.path.join(ROOT_DIR, "web", "vendor", "hljs.min.js") + ",vendor/hljs.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, "web", "vendor", "mermaid.min.js")) + ",vendor/mermaid.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, "web", "vendor", "katex", "katex.min.js")) + ",vendor/katex/katex.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, "web", "vendor", "katex", "auto-render.min.js")) + ",vendor/katex/auto-render.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, "web", "vendor", "katex", "katex.min.css")) + ",vendor/katex/katex.min.css",
        "/res:" + os.path.join(ref_dir, "WebView2Loader.dll"),
        os.path.join(ROOT_DIR, "WraithDownApp.cs"),
    ]

    subprocess.run(cmd, check=True)

    if bundle_model:
        model_path = os.path.abspath(bundle_model)
        if not os.path.isfile(model_path):
            raise FileNotFoundError(f"Model file not found for --bundle-model: {model_path}")
        # Append the GGUF model as an overlay after the PE image. Embedding it as a
        # managed resource would create a .text section larger than 2^31 bytes, which
        # Windows refuses to execute (WinError 193). An appended overlay works fine.
        with open(exe_path, "r+b") as exe:
            exe.seek(0, os.SEEK_END)
            model_size = os.path.getsize(model_path)
            with open(model_path, "rb") as src:
                while True:
                    chunk = src.read(64 * 1024 * 1024)
                    if not chunk:
                        break
                    exe.write(chunk)
            exe.write(b"PDMODEL\x00")
            exe.write(model_size.to_bytes(8, "little"))
        print(f"[WraithDown Build] Embedded Ghostwriter model ({model_size:,} bytes) as overlay.")
    else:
        exe_size = os.path.getsize(exe_path)
        print(f"[WraithDown Build] Built lightweight executable ({exe_size:,} bytes).")
        print("[WraithDown Build] Ghostwriter model will be downloaded once on first launch from Hugging Face.")

    print(f"[WraithDown Build] Successfully created executable: {exe_path}")
    return exe_path


def main() -> int:
    parser = argparse.ArgumentParser(description="Build WraithDown Windows executable.")
    parser.add_argument(
        "--bundle-model",
        nargs="?",
        const=os.path.join(ROOT_DIR, "GhostwriterModel.dll"),
        default=None,
        help="Optional path to a local GGUF model to embed as a PE overlay (for air-gapped builds).",
    )
    parser.add_argument(
        "--dll-dir",
        default=None,
        help="Optional directory containing WebView2 DLLs (defaults to repo root).",
    )
    args = parser.parse_args()

    try:
        build_exe(bundle_model=args.bundle_model, dll_dir=args.dll_dir)
        return 0
    except Exception as exc:
        print(f"Error: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
