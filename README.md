# Foxtran

**Select, translate, and replace text across Windows apps.** Created by [adfoxtheme](https://github.com/adfoxtheme). Foxtran is a lightweight Windows 10/11 tray app with a WPF settings and reading interface, WinForms notification and floating windows, Windows UI Automation, and a Rust translation core.

## Screenshots

The screenshots below show Foxtran's settings interface in dark and light themes, along with translation provider settings. Some screenshots show Vietnamese UI labels from an earlier preview build; the app also supports English.

| Dark theme: general settings | Dark theme: translation settings |
| --- | --- |
| ![General settings in dark theme](assets/screenshots/Dark0.png) | ![Translation settings in dark theme](assets/screenshots/Dark2.png) |

| Light theme: general settings | Translation provider settings |
| --- | --- |
| ![General settings in light theme](assets/screenshots/Light0.png) | ![Google Translate settings](assets/screenshots/Google.png) |

![Appearance settings](assets/screenshots/Light4.png)
## Current capabilities

- Detects mouse drag, double-click, triple-click, and common keyboard selection gestures. A WinEvent selection hook also signals accessibility selection changes, including keyboard-driven changes.
- Reads selections from classic Win32 `Edit` and RichEdit controls, then tries UI Automation `TextPattern` providers for other applications. Read-only selections can use an orange, on-demand clipboard fallback when Foxtran can identify a plausible text surface.
- Shows non-activating floating buttons so the source app can keep focus. The green action is offered for each detected selection and verifies editability when clicked; orange opens the translation reader. Read-only or unverifiable selections are never pasted into another focused field.
- Revalidates the source window, editable control, and selected text before replacement. Classic Edit/RichEdit controls use `EM_REPLACESEL`; other supported editable selections use a guarded clipboard paste.
- Backs up common clipboard formats for explicit copy fallback, prefers `Ctrl+Insert`, then tries `Ctrl+C` if needed. It only restores the saved clipboard if Foxtran still owns the clipboard sequence.
- Translates with Google Translate or an OpenAI-compatible API. User settings include Vietnamese/English UI, System/Dark/Light themes, target language, shortcuts, and independent icon switches.
- Stores API secrets with Windows DPAPI under `%LOCALAPPDATA%\Foxtran\settings.json`.

## Compatibility status

Compatibility depends on what each source application exposes through Windows accessibility APIs. The following matrix reports only what this repository has actually exercised; other applications are not claimed as supported.

| Environment | Selection / extraction | Floating button | Translate | Replace | Status |
| --- | --- | --- | --- | --- | --- |
| Classic Win32 `Edit` | Native selection and text | Supported | Supported | `EM_REPLACESEL` | Integration test available |
| RichEdit controls | Native selection and text | Supported | Supported | `EM_REPLACESEL` | Test fixture covers common RichEdit classes |
| Notepad | Depends on Windows Notepad implementation | Supported when the control exposes selection | Supported when text is readable | Supported for compatible Edit controls | Test script available; Windows versions can differ |
| Telegram Desktop | Probable selection button and explicit copy fallback | Orange button only when selection APIs do not report a range | Supported when copy returns fresh text | Not supported through the Telegram fallback | Manual testing required |
| Browsers, Office, Zalo, Discord, Teams, Slack, Java, Qt, Electron and other apps | Provider-dependent | Partial | Partial | Partial | Not tested as a complete app matrix |

`Partial` means the generic accessibility path may work, but the named application has not been validated end-to-end. Foxtran does not use OCR, DLL injection, process injection, or kernel drivers. It does not request administrator access or claim to work in Secure Desktop, password controls, elevated windows, games, or every custom-rendered application.

## Download and install

Push a version tag such as `v0.4.11` to build and publish the Windows x64 setup program under the repository's **Releases** page. Download `Foxtran-Setup.exe` from the release assets. GitHub Actions also builds the installer on pushes to `main`, but release downloads are the recommended way to install Foxtran.

Run the setup program and follow the wizard. The default location is `C:\Program Files\Foxtran`. You can choose whether to create a desktop shortcut, and the final wizard page offers to launch Foxtran. The installer also creates a Start menu shortcut.

To build the installer locally, run `build.cmd`, install Inno Setup 6, and compile `installer\Foxtran.iss` with `ISCC.exe`.
## Build on Windows x64

Requirements: Windows, the .NET Framework 4.8 developer/compiler tools, Rust stable with the MSVC target, and the Visual Studio C++ Build Tools/Windows SDK needed by Cargo dependencies.

```bat
build.cmd
```

This runs the Rust checks/build, then creates `dist\Foxtran.exe` and `dist\foxtran_core.dll`. Keep both files together. For a standalone preview build using .NET HTTP instead of the Rust DLL:

```bat
build.cmd preview
```

The repository also includes Windows integration checks:

```bat
test.cmd
test-notepad.cmd
test-rich.cmd
```

`test-notepad.cmd` and `test-rich.cmd` open test windows and exercise real native controls; run them interactively on the Windows version you want to validate. `Foxtran.exe --ui-check` checks settings and popup window lifecycle. `Foxtran.exe --smoke` checks startup and exit.

## Privacy and safety

Foxtran only sends text to the selected translation provider after the user requests translation. It does not write selection text, translation text, or clipboard contents to its logs. The copy fallback is explicit and on demand. Clipboard restoration is best effort; applications can expose private or delayed-rendered formats that Windows does not allow Foxtran to duplicate. Avoid translating sensitive text through online services. AI API calls may incur charges.

Text replacement is limited by each source application's accessibility behavior. Foxtran verifies the active window and selection before a replacement, but a source app can still change state between that check and a paste. Replacement is cancelled when Foxtran detects a changed selection or focus. It never presses Enter or submits a message.

## Research references

These projects were reviewed for public design and implementation guidance. Foxtran does not copy or vendor their source code:

- [selection-hook](https://github.com/0xfullex/selection-hook) — Windows UI Automation, accessibility fallback, worker-thread retrieval, and clipboard transaction guidance. MIT.
- [Selection-hook Windows notes](https://github.com/0xfullex/selection-hook/blob/main/docs/WINDOWS.md)
- [Orbital / ToastBar](https://github.com/CrowKing63/ToastBar) — non-activating floating text actions and Windows UI architecture. MIT.
- [DragSearch](https://github.com/ikeshima-daisuke/DragSearch) — floating search actions and mouse gesture handling.
- [Trayslate](https://github.com/plaintool/trayslate) — tray-based translation and replacement workflow. GPL-3.0 with additional license exception; no code was reused.
- [OpenTranslate](https://github.com/nanof/OpenTranslate) — clipboard translation and editable versus read-only workflow. PolyForm Noncommercial License 1.0.0 (the repository's current README); do not reuse its code for commercial use without a separate license.

Each project keeps its own license and attribution requirements. Since Foxtran only uses them as references and includes no code from them, their licenses do not apply to Foxtran's implementation.

