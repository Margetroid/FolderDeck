# FolderDeck

[简体中文](README.md) · [Portable release](../../releases/latest) · [MIT](LICENSE)

Browse folders in a tabbed Windows desktop card. Drag a folder onto the card, select a tab, and double-click a file to open it. Closing a tab leaves the original files in place.

![Folder tabs with sample files](assets/preview.png)

## Getting started

Extract the release ZIP to a permanent location and run FolderDeck.exe. The app is unsigned and uses a Simplified Chinese interface. Windows 10 or 11 x64 with .NET Framework 4.8 is recommended.

Drag the six dots to move a card or drop it on another header to merge cards. Resize from the lower right. Enable **贴边收纳** in the overflow menu to hide the card after 700 ms away from it. Hover over the colored handle to reveal it. Double-click the tray icon to recover cards.

## Local data

The app stores absolute folder paths in `%LOCALAPPDATA%\FolderDeck\layout.txt`. Redact personal information before reporting issues. Optional startup uses the current user's Run registry key. Disable it before moving the executable. There is no built-in telemetry or updater.

Labels omit the last file extension. Hover for the full path before opening trusted files with their Windows associations. Blur support varies by Windows configuration. Large folders use pages of 100 items.

## Build

Run `build.cmd` on Windows to produce `bin\FolderDeck.exe`. For Visual Studio, install the .NET desktop workload and .NET Framework 4.8 developer pack. See [tests](tests/README.md) for interactive tests.

## Releases

Pushes to main, pull requests to main and manual runs compile both targets and retain a portable build for seven days. Run interactive tests locally before tagging. Push a new stable tag such as `v1.9.1` to publish a GitHub Release with the Windows ZIP, SHA-256 checksum and generated notes. Do not reuse published tags.
