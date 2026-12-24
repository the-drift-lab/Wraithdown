# Security Policy

## Reporting a Vulnerability

**Please do not report security vulnerabilities through public GitHub issues.**

Please report security vulnerabilities through GitHub Security Advisories or create a private issue if that's not available. We will respond promptly and work on fixing any issues reported to us.

## Supported Versions

| Version | Supported          |
| ------- | ------------------ |
| 1.x.x   | :white_check_mark: |

We only support the latest major version of WraithDown for security updates. Older versions may be vulnerable to known exploits and we will not release patches for them.

## Third-Party Dependencies

WraithDown bundles several third-party libraries with their own licenses:

| Library         | Version    | License       | Usage                                |
|-----------------|------------|---------------|----------------------------------------|
| highlight.js    | v11.9.0    | BSD-3-Clause  | Syntax highlighting in preview pane   |
| mermaid         | v10.6.1    | MIT           | Diagram rendering (flowcharts, etc.)  |
| KaTeX           | v0.16.9    | MIT           | Math typesetting and font rendering   |
| marked.js       | latest      | MIT           | Markdown parsing for live preview     |

### Model:
**Qwen3-4B-Instruct-2507-GGUF (`Q4_K_S` quantization, ~2.22 GiB)** — 4-billion parameter instruction-tuned model downloaded once over HTTPS from [Hugging Face](https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF) into `%LOCALAPPDATA%\WraithDown\models\` on first launch (or optionally embedded via `--bundle-model` for air-gapped builds).

## Security Best Practices

### For Users:
1. **Keep Updated**: Always download the latest version from GitHub Releases
2. **Verify Signatures**: If available, verify GPG signatures on releases before installation
3. **Local Storage**: Your documents stay on your machine — zero cloud dependency by design
4. **Offline Operation**: All features work completely disconnected from the internet

### For Developers:
1. Use HTTPS for all network connections (optional first-run model download from Hugging Face and GitHub Releases update checking only)
2. Validate user input in JavaScript before processing
3. Sanitize markdown content to prevent XSS attacks when rendering HTML
4. Keep dependencies up-to-date with security patches

## Disclosure Policy

When we receive a security vulnerability report, we will:
1. Confirm the issue and determine affected versions
2. Prepare a fix if necessary
3. Release an update as soon as possible
4. Publicly disclose after patch release (with appropriate delay for users to update)

---

Thank you for helping keep WraithDown secure!