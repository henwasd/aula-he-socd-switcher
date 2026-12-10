# AULA HE Control Hub — Design Document

**Date:** 2026-12-09
**Status:** Approved (Phase 1 implementation in progress)
**Repository:** `aula-he-socd-switcher` (evolving into a general-purpose AULA/SONiX HE keyboard control utility)

---

## 1. Intent & Why

This project started as a lightweight Windows background switcher to toggle SOCD on the **AULA MINI60HE MAX** over its 2.4GHz dongle (primarily to avoid CS2 VAC kicks while keeping SOCD available elsewhere). Through live daily use, the native app proved faster, lighter, and more capable for per-key customization than the official AULA HUB web driver.

The user now wants to pivot the project's identity and architecture from a single-purpose "SOCD switcher" into a **complete, general-purpose native Windows control hub for AULA/SONiX Hall-Effect keyboards**, exposing everything the hardware safely allows — while **preserving automatic per-process SOCD toggling with clear visual indication (on the keyboard LEDs and system tray) as a first-class feature**.

The UI aesthetic is explicitly **authentic Windows 95/98 Classic** (`#C0C0C0` surfaces, 3D beveled frames, `GroupBox` panels, `Tahoma 8.25pt`, zero modern visual bloat, zero duplicate/confusing controls).

---

## 2. Goals, Non-Goals, and Anti-Goals

### Goals
1. **General-purpose keyboard control:** Expose all safe hardware features supported by the AULA/SONiX HFD protocol over both **2.4GHz dongle (`0xFF80`, 33B)** and **USB wired (`0xFF68`, 65B)**:
   - Unlimited named **Profiles** (stored on PC, applied differentially to hardware).
   - **Per-process Automation** supporting both **SOCD auto-toggle** (with visual indicator) and **full profile switching**.
   - **Lighting (LEDs):** per-key color + single unified brightness (`0–100%`), 19 built-in firmware effects (works on dongle & USB), and live 2-layer animated effects + pinned keys on USB wired (`0x32`).
   - **Magnetic Axis / Actuation & Rapid Trigger (`0x17`/`0x27`):** per-key actuation point (mm), Rapid Trigger enable, press/release RT sensitivity, Continuous RT.
   - **Key Remapping, FN Layer & SOCD (`0x12`/`0x22`, `0x16`/`0x26`):** base layer & FN layer key assignment, visual SOCD pair editor, plus DKS (`0x18`/`0x28`) and Macros (`0x15`/`0x25`) in Phase 3.
   - **Performance & Hardware Settings (`0x11`/`0x21`):** USB & 2.4GHz polling rate, Win Lock / Alt+Tab / Alt+F4 locks, top/bottom deadzones, wireless sleep timer, stability mode, NKRO, Win/Mac mode, live battery & firmware info (`0x10`).
2. **First-class SOCD automation & visual feedback:**
   - Automatic per-process SOCD enable/disable must remain effortless to configure and rock-solid.
   - Visual indicator of SOCD state must be unmistakable in **two places simultaneously**:
     1. **On the physical keyboard:** user-chosen indicator keys (e.g., the user's 19-key heart) switch cleanly between a SOCD-ON color/brightness and SOCD-OFF color/brightness — composited on top of whichever profile is active (no need to duplicate whole profiles just to change an indicator color).
     2. **In the Windows UI & System Tray:** status badge + red/blue tray icon + optional balloon notification.
3. **Retro simplicity:** Authentic Windows 95/98 tabbed utility ("System Properties" style), zero duplicate controls (one brightness slider, one reusable visual keyboard map shared across tabs).
4. **Seamless migration:** Automatically migrate existing `config.json` and `profiles/normal.json` + `profiles/cs2.json` on first launch with zero data loss.

### Non-Goals
- Firmware flashing / OTA updates (`0x80+` commands).
- Hall-Effect magnetic sensor calibration (`0x64`–`0x6A`) or factory reset (`0x0F`).
- Cross-platform (Linux/macOS) UI support.
- Cloud account sync or telemetry.

### Anti-Goals (Failure Conditions Even If Technically Working)
- **Dongle freezes or LED blackouts:** Never send `0x30`/`0x35` live streaming packets over the 2.4GHz dongle (`Out < 65B`), never use `HidD_FlushQueue`, never allow concurrent overlapping HID handles/transfers, and always enforce safe inter-chunk and post-flash commit delays (`>= 300ms` after 512B flash writes).
- **Anti-cheat risk:** Never install keyboard hooks, `SendInput`, Interception drivers, or read game memory. Process detection stays 100% passive (`Process.GetProcesses()`), and `DisableSocd` always takes priority over `EnableSocd` when multiple rules match.
- **Confusing duplicate controls:** Never expose two competing brightness sliders or dump unused USB-only effect parameters into the default static workflow.
- **Heavy runtime dependencies:** Never introduce NuGet packages, external DLLs, WebView2, or Electron. Output must remain a single tiny native `.exe` + embedded `.exe` installer.

---

## 3. Technical Constraints

1. **Toolchain & Language:** C# 5.0 syntax compatibility required (compiles both locally via `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /codepage:65001` and in GitHub Actions via `dotnet build` targeting `net48`). No C# 6+ syntax (`$""`, `?.`, `out var`, `nameof`, `??=`).
2. **Win95/98 Classic Rendering:** `Application.EnableVisualStyles()` stays disabled in `Program.cs` so native `comctl32` renders authentic 3D beveled Windows 95/98 widgets alongside custom `ControlPaint.DrawBorder3D` controls.
3. **Hardware Protocol Constraints (Verified on MINI60HE MAX FW 1.53):**
   - Single onboard hardware slot (`MaxProfile = 0`): all multi-profile switching is managed on the PC via differential HID block writes (`0x21`, `0x22`, `0x23`, `0x24`, `0x25`, `0x26`, `0x27`, `0x28`).
   - Wired USB (`0x0C45:0x80A1`, `UP=0xFF68 U=0x0061`, 65B reports): supports all config blocks + live RAM RGB streaming (`0x32`, 5 packets of 56B, ~25 FPS).
   - 2.4GHz Dongle (`0x0C45:0xFEFC`, `UP=0xFF80 U=0x0001`, 33B reports): supports all config blocks (24B chunks, `25ms` inter-chunk delay, `300ms` post-512B flash commit delay before `0x23`). Live RGB streaming is **disabled** on dongle (`Out < 65B`); the keyboard displays the baked static per-key colors/brightnesses or a native firmware effect (`mode 1..19`).
4. **Privacy & Git Discipline:** Never commit user personal configs (`config.json`, `profiles/`, `watcher.log`, `dist/`). Never commit/tag a release before live verification on the user's physical keyboard.

---

## 4. Approaches Considered

### Approach A — Modular Win95/98 Tabbed Hub + Layered Architecture *(Selected by User)*
- Single main window styled like classic Windows 95/98 "System Properties" with 5 clean tabs (`Geral & Automação`, `LEDs`, `Atuação / RT`, `Teclas & SOCD`, `Desempenho`) and a single shared `KeyboardViewControl` reused across LEDs, Actuation/RT, and Keys/SOCD.
- Codebase refactored cleanly into `Hardware/`, `Domain/`, `Services/`, `UI/` with a single serialized `DeviceCommandQueue` protecting all HID I/O.
- **Pros:** Eliminates multi-window sprawl; one consistent keyboard map across all hardware features; centralized HID serialization prevents dongle collisions permanently; delivers cleanly in testable phases.
- **Trade-off:** Requires refactoring `src/` into subfolders and running a one-time automatic migration of existing `config.json` / `normal.json` / `cs2.json`.

### Approach B — Tiny Main Window + Separate Modal Windows per Feature
- Keeps a tiny launcher window with buttons opening separate modal dialogs for LEDs, Rapid Trigger, Keys, and Performance.
- **Trade-off:** With 5 hardware domains, bouncing across 4–5 modal windows duplicates keyboard rendering and fragments workflow.

### Approach C — WebView2 / Electron / WPF Rewrite
- Modern embedded browser or XAML UI.
- **Trade-off:** Destroys the sub-200 KB single-binary footprint, low tray RAM usage, and authentic native Windows 95/98 rendering.

---

## 5. System Architecture

```text
src/
├── Program.cs
├── Hardware/
│   ├── HidTransport.cs
│   ├── DeviceCommandQueue.cs
│   ├── AulaProtocol.cs
│   └── LiveLedStreamer.cs
├── Domain/
│   ├── KeyboardLayout.cs
│   ├── HardwareModels.cs
│   ├── KeyboardProfile.cs
│   ├── AutomationConfig.cs
│   └── LegacyMigrator.cs
├── Services/
│   ├── ProfileService.cs
│   ├── AutomationService.cs
│   ├── StartupService.cs
│   └── LogService.cs
└── UI/
    ├── Controls/
    │   ├── Win98Controls.cs
    │   └── KeyboardViewControl.cs
    ├── MainForm.cs
    ├── ProcessPickerForm.cs
    └── Tabs/
        ├── OverviewTab.cs
        ├── LightingTab.cs
        ├── ActuationTab.cs
        ├── KeysSocdTab.cs
        └── PerformanceTab.cs
```

---

## 6. Phased Delivery Plan

- **Phase 1 — Architectural Foundation + Core Hub (`Geral & Automação` + `LEDs`)**
- **Phase 2 — Hardware Performance & Hall-Effect Control (`Atuação / RT` + `Desempenho`)**
- **Phase 3 — Key Remapping, Visual SOCD Editor, FN Layer, DKS & Macros (`Teclas & SOCD`)**
