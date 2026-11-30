# Sift

**A lightweight, privacy-first web browser for Windows** — macOS-inspired frosted glassmorphism, always-on compact top toolbar, summonable vertical sidebar, built-in ad blocker, sleeping tabs, and zero telemetry in a **~430 KB download** (**1.32 MB** installed).

[![Build & Test](https://github.com/TheAkshantSaini/Sift/actions/workflows/ci.yml/badge.svg)](https://github.com/TheAkshantSaini/Sift/actions/workflows/ci.yml)
[![Latest Release](https://img.shields.io/github/v/release/TheAkshantSaini/Sift?label=Release&color=2563EB)](https://github.com/TheAkshantSaini/Sift/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

---

## One-Click Download (Windows 10 / 11 x64)

[![Download Sift for Windows](https://img.shields.io/badge/Download_Sift_v1.2.0-One--Click_Windows_Installer-2563EB?style=for-the-badge&logo=windows)](https://github.com/TheAkshantSaini/Sift/releases/latest/download/Sift-Setup-win-x64.exe)

1. **[Download Sift Installer (`Sift-Setup-win-x64.exe` — ~508 KB)](https://github.com/TheAkshantSaini/Sift/releases/latest/download/Sift-Setup-win-x64.exe)** — single-file one-click installer (creates Start Menu & Desktop shortcuts, preserves user data, includes clean Windows Add/Remove Programs uninstaller).
2. **[Download Portable ZIP (`Sift-win-x64-portable.zip` — ~474 KB)](https://github.com/TheAkshantSaini/Sift/releases/latest/download/Sift-win-x64-portable.zip)** — unzip anywhere and double-click `Sift.exe`.

> **System requirements**: Windows 10 or Windows 11 (`x64`). EdgeWebView2 Runtime and `.NET Framework 4.8` are built into Windows.

---

## Previews

| Summonable Glass Sidebar + Permanent Topbar | Full-Width Canvas (Sidebar Dismissed · `Ctrl+S`) |
|---|---|
| ![Sift Dark Glass Sidebar](.github/sift-dark.png) | ![Sift Topbar Full Width](.github/sift-folded.png) |

---

## Key Features

### Interface & Workflow
- **Permanent Top Toolbar + Summonable Sidebar**: Always-present topbar (Sidebar toggle, Home, Back/Forward/Reload with right-click Back History menu, unified Pill Address Bar with inline Search Engine switcher & Site Card lock chip, Split View, Extensions & Page Tools, Profile Switcher, Menu `≡`, Window controls) paired with a summonable glass sidebar (`Ctrl+S` or Topbar toggle).
- **macOS-Inspired Glassmorphism & Fast Motion**: Hardware-composited Windows 11 Acrylic backdrop (`DWMWA_SYSTEMBACKDROP_TYPE` + Windows 10 accent blur fallback), crisp `1px` translucent hairline borders, rounded panes (`12px`), and `cubic-bezier(0.22, 1, 0.36, 1)` transform/opacity transitions (`Motion`).
- **Spaces, Profiles & Groups**: Color-tinted Spaces (`Alt+1`–`9`), isolated **Profiles** (Personal / Work / custom with separate sign-ins, bookmarks, and history), collapsible Tab Groups, Pinned icon rows, Pin Folders, and **Live RSS/Atom Folders**.
- **Split View & Navigation**: Side-by-side resizable Split View (`Ctrl+Alt+N`), **Peek** overlay on modified link click, **What's Playing** media manager, **Auto-Float Picture-in-Picture** (`Ctrl+Shift+P`), Back closes link-opened tabs, and external links in a small popup window.

### Privacy, Speed & 4K Efficiency
- **Pre-Network Adblock (`Shield`)**: Stops known ad/tracker domains and YouTube ad stats before network load (`WebResourceRequested`), toggleable per site.
- **Private DNS (DoH) & HTTPS-First**: Built-in encrypted DNS-over-HTTPS support (Cloudflare `1.1.1.1`, Quad9 `9.9.9.9`, AdGuard DNS, or custom endpoint) plus automatic HTTPS upgrades for external `http://` links.
- **Zero-Keystroke-Leak Omnibox**: Local tab/bookmark/history search, `>` command palette, custom search templates, and site shortcuts (`yt`, `gh`, `w`, `ddg`, `g`, `mdn`, `npm`, `r`, or custom) never transmit keystrokes until Enter unless live search suggestions are explicitly opted in.
- **Smooth Scrolling & Low-Resource 4K YouTube**: Hardware decode & rasterization flags (`PlatformHEVCDecoderSupport`, `CanvasOopRasterization`, zero-copy) paired with YouTube ambient effect throttling.
- **Sleeping Tabs & Auto-Archive**: Drops background tabs to `MemoryUsageTargetLevel.Low`, suspends idle pages (`Keep Awake` opt-out per tab), auto-archives stale loose tabs cleanly, and restores closed tabs with `Ctrl+Z` / `Ctrl+Shift+T`.

### Customization, Extensions Hub & Portability
- **Built-in Extensions Hub (9 Consolidated Tools, 0 KB Idle)**: Toggleable right from the topbar puzzle button or **Extensions** panel tab — **Immersive Translate** (bilingual overlay, selection & input-box translate), **Image Lens & OCR** (region text extractor + Google Lens lookup), **PDF & EPUB Reader**, **Keepa Price Tracker** (Amazon), **Focus & Notes Hub** (Pomodoro, time tracker & source-linked notes), **Page Display Controls** (brightness/contrast/saturation sliders + Dark Reader), **Video Suite** (speed/rotate/flip/zoom/save + YouTube ad skip), **Privacy Guard** (cosmetic adblock + ClearURLs), and **Adaptive Tab Colour**.
- **Custom Site CSS & Element Hiding**: Save per-host CSS (`SiteStylesManager`) and permanently hide page clutter (`Curtain`, `Ctrl+Shift+H`) injected before first paint.
- **Reading Mode, Translate & Capture**: Distraction-free Reader (`Ctrl+Shift+R`) with `<link rel="alternate" type="text/markdown">` Markdown twin support, adaptive Dusk dark mode (`Ctrl+Shift+D`), page translation with per-host auto-translate, per-site remembered zoom (`Ctrl+Plus`/`Minus`/`0`), and full-viewport PNG capture.
- **DPAPI Vault + Windows Hello Gate**: Local encrypted password storage using Windows `ProtectedData` (explicit offer-to-fill only, never silent auto-fill) with optional Win32 `CredUIPromptForWindowsCredentials` Windows Hello/PIN verification.
- **Bring Things Over & Sync**: One-click import from **Chrome**, **Edge**, **Brave**, **Arc for Windows** (`StorableSidebar.json`), **Dia**, **Vivaldi**, **Opera**, **Firefox**, and **Zen**; shared-folder sync via OneDrive/Dropbox/Syncthing; unpacked Chrome extensions; opt-in local loopback automation API (`127.0.0.1:48723`).

---

## Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Ctrl+L` / `Ctrl+K` | Command & Address Palette / Search Open Tabs |
| `Ctrl+T` / `Ctrl+W` / `Ctrl+Z` / `Ctrl+Shift+T` | New Tab / Close Tab / Reopen Closed Tab |
| `Ctrl+Shift+N` | New Private Tab |
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | Recent Tabs Switcher |
| `Ctrl+1`–`Ctrl+9` | Jump to Tab by Index |
| `Ctrl+S` / `Ctrl+Shift+S` | Summon or Dismiss Sidebar / Toggle Top Tab Strip |
| `Ctrl+Alt+N` / `Ctrl+Alt+Left` / `Ctrl+Alt+Right` | Split View / Focus Next/Previous Pane |
| `Alt+1`–`Alt+9` / `Ctrl+Alt+1`–`9` | Switch Spaces |
| `Ctrl+Plus` / `Ctrl+Minus` / `Ctrl+0` | Zoom In / Out / Reset (remembered per site) |
| `Ctrl+Shift+R` | Reading Mode (or site Markdown twin) |
| `Ctrl+Shift+H` / `Ctrl+Shift+U` | Element Hider Picker / Manage Hidden Rules |
| `Ctrl+Shift+D` | Darken Current Site (Dusk Mode) |
| `Ctrl+Shift+P` | Picture-in-Picture Floating Video |
| `Ctrl+Shift+B` | Bookmark Current Page |
| `Ctrl+Shift+C` / `Ctrl+Shift+V` | Copy Clean URL / Paste & Go |
| `Ctrl+F` | Find on Page |
| `Ctrl+H` / `Ctrl+J` / `Ctrl+Alt+L` / `Ctrl+,` | History / Downloads / Passwords Vault / Settings |
| `F12` / `Ctrl+Shift+I` | WebView2 Developer Tools |

---

## Build from Source

```powershell
# Build Sift.exe and run all unit tests (no Visual Studio required)
.\build.ps1 -RunTests

# Package portable ZIP and one-click installer in dist\
.\build.ps1 -RunTests -Package

# Build and launch
.\build.ps1 -Launch
```

See [CONTRIBUTING.md](CONTRIBUTING.md) for the project layout and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for acknowledgements.

## License

Licensed under the [MIT License](LICENSE).
