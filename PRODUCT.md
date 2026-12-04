# Product

<!-- impeccable:product-schema 1 -->

## Platform

windows

Native Windows desktop app (WPF on .NET 10, x64), Windows 10 2004+ with Windows 11 as the primary target. Not web, iOS or Android.

## Users

Public Windows users who want a nicer, more useful taskbar than the stock one. They install Tabby on their own machines, which Tabby has never seen: different screen counts, scales, laptops and desktops, with or without a battery, with or without vendor tools like G-Helper. They use it all day, in the background, while doing other work.

## Product Purpose

Tabby replaces the Windows taskbar with a slim dock along the screen edge. It brings pinned apps and their windows, a launcher, quick settings and small widgets together in one place. Success means people forget it is a replacement: it is there the moment they sign in, it answers in one click, and it never gets in the way of their work.

## Positioning

A calm, all-in-one dock. The taskbar, launcher (Windows key search), quick toggles, tray mirror and widgets live in one bar with one settings surface, instead of being spread across the stock taskbar and add-ons like StartAllBack or Rainmeter. Onboarding states it as "a faster, calmer taskbar that's all yours".

## Operating Context

- Starts at sign-in (optional) and runs all day. The Windows taskbar is hidden while it runs, and a watchdog process brings it back if Tabby exits.
- Interaction happens in seconds-long moments: rest on an app to peek at its windows, click a widget, press the Windows key to search, then go back to work.
- Panels open as flyouts above the bar and close on an outside click.
- Customize is the one settings surface, with its own search. A welcome flow and a four-step tour introduce the dock.
- It works across multiple monitors, each with its own dock and layout.

## Capabilities and Constraints

- **Dock:** pinned apps with grouped windows, thumbnails, jump lists, pinned files, drag-and-drop to open or pin files.
- **Launcher:** apps, files, folders, settings, open windows, quick math and quick commands from the Windows key.
- **Toggles and panels:** Wi-Fi, Ethernet, Bluetooth, VPN, volume with a per-app mixer, brightness, dark mode, night light, do not disturb, hotspot, game mode, snip, stats, screen OCR.
- **Widgets ("islands"):** calendar and notifications, battery, clipboard history, weather, water reminders, focus timer, to-dos, media, tray apps, updates.
- **Customization:** themes and looks, presets with undo, per-screen layouts, widget order, a full settings backup and restore.
- **Automation:** power rules switch Silent / Balanced / Turbo by running app, battery level or time of day (through G-Helper when present).
- **Terminology:** dock, island (a widget on the bar), panel or flyout (what opens from it), look, preset, toggle, power rule, Customize.
- **Constraints:** x64 only. A per-user install with no admin rights. The updater is inert because there is no update source yet.

## Brand Commitments

- The name is **Tabby**. The voice is short, warm and plain, written in the second person ("Let's make it feel like home", "Nothing is final", "Everything you set is kept").
- **Local only:** every setting stays on the PC. No telemetry, no accounts, no network calls beyond features the user turns on (weather).
- **Lightweight and fast:** low CPU and memory are a promise, not a nice-to-have. Background polling must justify its cost.
- **Native to Windows 11:** the Windows key, Segoe glyphs, flyout behavior and system conventions stay familiar. Tabby improves the taskbar without asking people to learn a new one.

## Evidence on Hand

- In-app copy: the welcome flow, tour and release notes (`src/Tabby/Dock/WelcomeWindow.cs`, `Tour.cs`, `ReleaseNotes.cs`).
- The app icon, `src/app.ico`.
- There are no testimonials, user counts, reviews, press or benchmarks. Future work must not invent any.

## Product Principles

1. **Calm over clever.** It is on screen all day, so restraint and quiet motion beat novelty.
2. **One place, one click.** A feature earns a spot on the bar only if it saves a trip to Settings or another app.
3. **Never cost the user their machine.** Speed, memory and battery come before features.
4. **Familiar first.** Windows habits keep working, and Tabby adds to them rather than retraining people.
5. **Their PC, their data.** Nothing leaves the machine unless the user asks for it.
