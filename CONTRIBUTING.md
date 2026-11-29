# Contributing to Sift

Thank you for checking out **Sift**! Everything is kept lightweight, self-contained, and zero-dependency on Windows.

## Building & Running Locally

Prerequisites: Windows 10 or Windows 11 (both `.NET Framework 4.8` and the `EdgeWebView2` runtime come pre-installed). No Visual Studio installation is required.

```powershell
# Compile Sift.exe and run all unit tests
.\build.ps1 -RunTests

# Compile and build portable ZIP + single-file Setup installer in dist\
.\build.ps1 -RunTests -Package

# Build and launch Sift
.\build.ps1 -Launch
```

## Code Organization

- `src/App.cs` — Single-instance mutex, bidirectional named-pipe forwarding, crash handler
- `src/Models/` — Serialized data models (`BrowserModels.cs`) and atomic JSON storage (`JsonStore.cs`)
- `src/Core/` — Address parsing, search engines, ad/tracker blocker (`ShieldBlocker`), element hider (`CurtainHider`), per-site CSS (`SiteStylesManager`), Reading mode + Markdown twin (`ReaderMode`), dark mode (`DuskMode`), DPAPI + Windows Hello (`WindowsAuth`), `Motion`, importer, folder sync, Live Folders, translation, coding-agent server, updater, and `BrowserManager`
- `src/UI/` — `MainWindow`, `WebPaneHost`, `OmniboxOverlay`, `SiteCardPopup`, `PeekOverlay`, `WhatsPlayingPopup`, `FindBarOverlay`, `TabSwitcherOverlay`, `SidePanels`, `UiKit`
- `installer/SiftSetup.cs` — Lightweight 429 KB single-file Windows installer
- `tests/SiftTests.cs` — Standalone test suite (`91` unit tests covering Core and Models)
