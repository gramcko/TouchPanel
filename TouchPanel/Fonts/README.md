# Bundled fonts

These fonts are embedded as WPF `<Resource>` items and referenced by pack URI. All three
families are licensed under the SIL Open Font License 1.1 (see the `OFL-*.txt` files beside
each family). They are used only by the `nothing` / `nothingLight` themes; the other built-in
themes keep the system `Segoe UI` family.

| File | Family | Weight / instance | Source |
| --- | --- | --- | --- |
| `SpaceGrotesk-Regular.ttf` | Space Grotesk | Regular (400) | Space Grotesk 2.0.0 release, `ttf/static` |
| `SpaceGrotesk-Medium.ttf` | Space Grotesk | Medium (500) | Space Grotesk 2.0.0 release, `ttf/static` |
| `SpaceGrotesk-Bold.ttf` | Space Grotesk | Bold (700) | Space Grotesk 2.0.0 release, `ttf/static` |
| `SpaceMono-Regular.ttf` | Space Mono | Regular (400) | Google Fonts repository |
| `SpaceMono-Bold.ttf` | Space Mono | Bold (700) | Google Fonts repository |
| `DotoRounded.ttf` | Doto Rounded | Regular (400); static instance, roundness axis `ROND=100` | Google Fonts service, static instance generated with the roundness axis set to 100 |

Upstream sources:

- Space Grotesk: https://github.com/floriankarsten/space-grotesk/releases/tag/2.0.0
  (OFL: `OFL-SpaceGrotesk.txt`).
- Space Mono: https://github.com/google/fonts/tree/main/ofl/spacemono
  (OFL: `OFL-SpaceMono.txt`).
- Doto: https://github.com/google/fonts/tree/main/ofl/doto
  (OFL: `OFL-Doto.txt`).

## Pack URIs

The family names above are the real names reported by `GlyphTypeface.FamilyNames`; use them,
not the file names:

- `pack://application:,,,/TouchPanel;component/Fonts/#Space Grotesk`
- `pack://application:,,,/TouchPanel;component/Fonts/#Space Mono`
- `pack://application:,,,/TouchPanel;component/Fonts/#Doto Rounded`

## Doto Rounded note

The upstream Doto family is only distributed as a variable font (`ROND` roundness and `wght`
axes). WPF does not expose variation axes, so the old bundled file always rendered the
square-ish default instance. `DotoRounded.ttf` replaces it with a **static instance generated
by the Google Fonts service with the roundness axis set to 100** (`ROND=100`). It has no
`fvar` table and reports the family name `Doto Rounded`, so the circular-dot design is what
WPF paints, with no variation-axis dependency. The single static face is Regular (400); the
templates keep their configured weights and WPF synthesizes bolder strokes for the Clock hero
number as before. The rendered previews and `BundledFontTests` verify that WPF loads the
family by its exact name and paints visible glyphs.
