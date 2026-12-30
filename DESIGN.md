# Design guide

How the app's windows look and behave. Read it before changing or adding a page, card or control; when the look changes on
purpose, change this file in the same pull request. Sizes are in logical pixels (at 100 % scaling).

## Principles

1. **One screen, no scrolling.** The window opens maximized and each page fits it. When there is more than fits, use the
   width, split the page into columns, or page through a list. A window too small for the page shrinks the page.
2. **The full width.** Cards run from edge to edge in columns that share the width, and reach the bottom of the window.
3. **Data first.** The numbers people open the app for are the largest things on the page. Each fact appears once.
4. **One look.** One accent, one gradient, one font. The only choice is light, dark or following Windows.
5. **Colour means something.** The gradient marks what is picked, switched on or the main action. Green, amber, orange and red
   are kept for states.

## Colours

| Role | Dark | Light |
|---|---|---|
| Background | `#0B0E16` | `#E9EDF7` |
| Card | `#141A2B` | `#FFFFFF` |
| Raised: buttons, menus | `#171D33` | `#F1F4FC` |
| Inset: rows, tiles and fields in a card | `#0F1322` | `#F4F6FC` |
| Line: card edges, dividers, tracks | `#232A45` | `#D6DDEE` |
| Strong line: button and field edges | `#323C5E` | `#B9C3DC` |
| Text | `#E6ECFB` | `#141A2B` |
| Text, secondary | `#94A0C2` | `#4A5573` |
| Text, faint | `#7682A8` | `#5F6A8A` |
| Accent: links, icons, the app's name | `#79B0FF` | `#2F5FC4` |
| Gradient, left to right | `#22D3EE` → `#A855F7` | same |
| Text on the gradient | `#0A1228` | same |
| Close button, hover | `#C42B1C` | same |

Text reads at 4.5:1 or better on whatever is behind it. Under Windows' high contrast the system's own colours replace all of
these.

**Filament** is drawn as a flat disc in its own colour: no ring, gloss or shading, and a hairline only where the colour would
vanish into the card.

## Type

Segoe UI Variable, with tabular figures for numbers that change.

| Use | Size | Weight |
|---|---|---|
| Page title | 28 | Semibold |
| App name in the header | 18 | Bold |
| Card title | 15.5 | Semibold |
| Body, settings, buttons | 14 | Regular |
| Detail rows, menu tabs | 13 | Regular; values semibold |
| Notes | 12 | Regular |

Things of the same kind share one size and font, above all when they sit in one row.

## Window

- **Title bar:** 34 high, drawn by the app: icon, name and version on the left; minimize, maximize and close on the right, each
  46 wide.
- **Header:** the 38 px logo, the name with the version under it, then the menu. On the far right the printer's name and state,
  and Settings in a capsule of its own.
- **Menu:** tabs in one rounded bar. The page on show has the gradient with dark semibold text; the others are secondary text
  with a soft hover. Every tab has a Ctrl+number shortcut.
- **Page:** 24 from the window's edges, 18 between cards.
- **Page title:** only where it carries a summary. The menu already says which page this is.

## Components

- **Card:** radius 15, 1 px line, padding 20 × 18, no shadow. Heading: a 34 × 34 icon tile (radius 10), the title, an optional
  line under it, and actions on the right. Content starts 16 below.
- **Inside a card:** rows and tiles are inset panels, radius 10 to 12.
- **Buttons:** radius 10, 32 high, 28 in headings and rows. One gradient button per card at most, for the main action. Actions
  that destroy something are tinted red and ask first.
- **Switch:** 40 × 22, the gradient when on. The label is on the left and the switch at the card's right edge.
- **Fields and drop-downs:** radius 10, inset fill; the edge turns to the accent on focus.
- **Pick one of a few:** one rounded bar with equal parts.
- **State:** a dot and a word, or a tinted capsule. Always a word as well as the colour.
- **Long lists:** one line per row, as many rows as fit, then "Newer" and "Older".
- **Icons:** Segoe Fluent Icons in one colour.

## Texts

- Short and plain, sentence case, with the unit beside the number.
- Filament weights are whole grams (`790g`, `1000g`), without "about" signs or kilograms. An amount nobody knows is `—`.
- A note under a setting says what it does, and only when the label can't.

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
