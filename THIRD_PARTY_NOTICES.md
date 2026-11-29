# Third-Party Notices & Acknowledgements

Sift is an independent Windows browser implementation written from the ground up in C# / WPF / EdgeWebView2.

## Design & Architecture Inspiration

Sift's philosophy, monochrome UI aesthetics, keyboard model, and built-in privacy utilities (Shield, Curtain, Reader, Dusk, Vault, Sleeping Tabs, Spaces) were inspired by **Search**:

- Project: [driceroland/Search](https://github.com/driceroland/Search) (`https://searchbrowser.app`)
- License: MIT License (Copyright (c) 2026 Office Commun)

Sift contains zero macOS/Swift source code from Search and is built specifically for Windows using OS-provided runtimes.

## Runtime SDKs

- **Microsoft Edge WebView2 SDK** (`Microsoft.Web.WebView2`): Restored automatically via NuGet at build time. Governed by the Microsoft WebView2 SDK License (`LICENSE.md` in NuGet package).
- **Microsoft.Net.Compilers.Toolset** (build-time only): Roslyn C# compiler restored via NuGet for MSBuild-free Windows compilation under `.NET Framework 4.8`, licensed under the MIT License.
