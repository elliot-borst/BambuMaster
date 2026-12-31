# Design guide: BambuMaster

The look (colours, type, spacing, components, layout rules) is in the shared guide,
[DesignMaster](https://github.com/elliot-borst/DesignMaster/blob/main/DESIGN.md); on claudecode it is
`/data/GitHub/DesignMaster/DESIGN.md`. Read that first. This file has only what is special to BambuMaster, and wins where the
two differ.

## Printer data

- **Filament** is drawn as a flat disc in its own colour: no ring, gloss or shading, and a hairline only where the colour would
  vanish into the card.
- Filament weights are whole grams (`790g`, `1000g`), without "about" signs or kilograms. An amount nobody knows is `—`.
- The header shows the printer's name and state.

## Settings

- **No "Start hidden":** with "Start with Windows" on, BambuMaster always starts in the notification area at sign-in.
- **No Updates card** until BambuMaster updates itself (#44).
- **The Theme bar says "Always Light" and "Always Dark",** not "Light" and "Dark": the shared catalog (`shared/Localizable.xcstrings`)
  already uses "Light" for the chamber light, and one key can't mean both.

## In the code

| What | Where (`windows/src/BambuMaster.Windows`) |
|---|---|
| Window colours | `Theme/WindowTheme.cs` |
| Accent | `BambuMaster.Core/App/Appearance.cs` |
| Radii and sizes | `Metrics` in `Theme/ThemeKeys.cs` |
| Type sizes, cards, rows, buttons | `WRamp` and `W` in `Window/WindowUi.cs` |
| Fitting a page to the window | `FitBox` and `Remainder` in `Window/Common.cs` |
| Title bar, header, menu | `Window/WindowView.cs` |

The desktop widgets and the tray pop-up share a layout of their own (`rainmeter/`, `Widgets/WidgetCard.cs`) on a dark
background, in the same type and state colours.

**Checking a page:** `BambuMaster.exe --snapshot <dir>` draws all pages; `window-<page>-full-*.png` is a maximized window with four
AMS units, `window-<page>-*.png` a small one.
