"""Build WraithDown Windows executable from source."""
from __future__ import annotations

import os
import subprocess
import sys

ROOT_DIR = os.path.dirname(os.path.abspath(__file__))


def build_exe() -> str:
    """Compile C# source into standalone .exe with embedded assets using .NET Framework csc.exe."""
    print("[WraithDown Build] Compiling executable...")
    csc_path = "C:\\Windows\\Microsoft.NET\\Framework64\\v4.0.30319\\csc.exe"

    cmd = [
        csc_path,
        "/nologo",
        "/target:winexe",
        "/platform:x64",
        "/out:" + os.path.join(ROOT_DIR, 'WraithDown.exe'),
        "/win32icon:" + os.path.join(ROOT_DIR, 'wraithdown.ico'),
        "/reference:" + os.path.join(ROOT_DIR, 'Microsoft.Web.WebView2.WinForms.dll'),
        "/reference:" + os.path.join(ROOT_DIR, 'Microsoft.Web.WebView2.Core.dll'),
        "/resource:" + os.path.join(ROOT_DIR, 'wraithdown.html') + ",wraithdown.html",
        "/resource:" + os.path.join(ROOT_DIR, 'wraithdown.ico') + ",wraithdown.ico",
        "/resource:" + os.path.join(ROOT_DIR, 'marked.min.js') + ",vendor/marked.min.js",
        "/resource:" + os.path.join(ROOT_DIR, 'web', 'vendor', 'hljs.min.js') + ",vendor/hljs.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, 'web', 'vendor', 'mermaid.min.js')) + ",vendor/mermaid.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, 'web', 'vendor', 'katex', 'katex.min.js')) + ",vendor/katex/katex.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, 'web', 'vendor', 'katex', 'auto-render.min.js')) + ",vendor/katex/auto-render.min.js",
        "/resource:" + os.path.abspath(os.path.join(ROOT_DIR, 'web', 'vendor', 'katex', 'katex.min.css')) + ",vendor/katex/katex.min.css",
        "/res:" + os.path.abspath(os.path.join(os.path.dirname(__file__), "WebView2Loader.dll")),
        os.path.join(ROOT_DIR, "WraithDownApp.cs"),
    ]

    result = subprocess.run(cmd, check=True)

    # Embed fonts as a single resource folder if needed. For now just test with the current setup.
    exe_path = os.path.join(ROOT_DIR, "WraithDown.exe")
    # Append the GGUF model as an overlay after the PE image. Embedding it as a
    # managed resource would create a .text section larger than 2^31 bytes, which
    # Windows refuses to execute (WinError 193). An appended overlay works fine.
    ghostwriter = os.path.join(ROOT_DIR, "GhostwriterModel.dll")
    with open(exe_path, "r+b") as exe:
        exe.seek(0, os.SEEK_END)
        model_size = os.path.getsize(ghostwriter)
        # Footer: overlay bytes followed by the 8-byte magic marker.
        with open(ghostwriter, "rb") as src:
            while True:
                chunk = src.read(64 * 1024 * 1024)
                if not chunk:
                    break
                exe.write(chunk)
        exe.write(b"PDMODEL\x00")
        exe.write(model_size.to_bytes(8, "little"))
    print(f"[WraithDown Build] Embedded Ghostwriter model ({model_size:,} bytes) as overlay.")
    print(f"[WraithDown Build] Successfully created executable: {exe_path}")
    return exe_path


def main() -> int:
    try:
        build_exe()
        return 0
    except Exception as exc:
        print(f"Error: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())