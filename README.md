# SafeText

Text smoothing calibration for OLED screens on Windows 10 and 11, Windows 7 style

**[Download SafeText.exe](https://github.com/Palmine38/SafeText/releases/latest/download/SafeText.exe)** (Windows 10 or 11, 64-bit, nothing to install)

ClearType was made for LCD screens with red, green and blue stripes. OLED panels lay out their dots differently (R W B G on LG WOLED, a triangle on Samsung QD-OLED), so ClearType's colored edges land in the wrong place and show up as fringes around letters. SafeText finds your panel type, lets you pick the sharpest text, and applies it to Windows.

## Features

- **Detects the panel** from the monitor's EDID name and maker: LG WOLED (RWBG), newer LG WOLED (RGWB), Samsung QD-OLED, LCD RGB or BGR. The guess can be changed in the monitor menu.
- **Two settings, one per text engine**: modern apps (DirectWrite: browsers, Windows 11, Office) and classic apps (GDI: Explorer's tree and menus, Control Panel, older programs) are set apart. GDI's grey snaps letters to whole pixels (thin strokes, uneven spacing), so modern apps can stay grey while classic apps keep ClearType, or any other mix. On LG WOLED (RWBG) panels the suggested setting is grey for modern apps and ClearType RGB at gamma 1.8 for classic apps: the fewest color fringes, in dark and light mode.
- **Calibration in 3 to 5 clicks**: a Windows 7 dialog on the monitor being set up shows the same text drawn several ways, at actual size, on white and on OLED black. You click the sharpest. Modern apps: grey or ClearType, color strength (ClearType), thickness (contrast). Classic apps: grey or ClearType, gamma (ClearType). Classic apps previews are drawn by GDI itself: Windows draws the letters, SafeText blends them with the setting's gamma and pixel order, the way GDI does (identical to Windows' own pixels for its current setting).
- **One part at a time**: calibrate modern apps only or classic apps only, the other part is kept.
- **Manual setting** in "My settings": each engine by hand, with live previews.
- **Suggested setting in one click** for each panel: grey for WOLED RWBG and QD-OLED, ClearType RGB at 50 % for RGWB WOLED, ClearType for LCD.
- **Exact previews**: samples are drawn by DirectWrite with the very parameters being tried (Direct2D on a WIC bitmap) and shown pixel for pixel, never resized by WPF.
- **Test text**: modern apps (DirectWrite) and classic apps (GDI, drawn by Windows itself with its current setting), 8 to 14 pt, light and dark.
- **ClearType / SafeText comparison** with a slider, and a **subpixel magnifier** that shows what each panel really lights.
- **My settings**: applied settings, ready-made ones, manual setting, back to the original setting.
- Type your own sample text in the box at the top right.
- No administrator rights. English or French.

## How it works

| Part | File |
| --- | --- |
| Monitors, panel type guess | `Texte/Ecrans.cs` (DisplayConfig + `EnumDisplayMonitors`) |
| Reading and writing Windows' smoothing | `Texte/Lissage.cs` |
| DirectWrite and GDI previews | `Texte/Rendu.cs` |
| Subpixel magnifier | `Texte/Loupe.cs` |
| Calibration dialog | `Vues/FenetreCalibration.cs` |
| Pages | `Vues/Pages.cs`, `Vues/VueTexte.cs` |

Where the setting goes:

- Classic apps (GDI): `SystemParametersInfo` (`SPI_SETFONTSMOOTHINGTYPE`, `SPI_SETFONTSMOOTHINGORIENTATION`, `SPI_SETFONTSMOOTHINGCONTRAST`), stored in `HKCU\Control Panel\Desktop`.
- Modern apps (DirectWrite, WPF): `EnhancedContrastLevel` and `GrayscaleEnhancedContrastLevel` in `HKCU\Control Panel\Desktop`, `ClearTypeLevel`, `PixelStructure`, `GammaLevel` in `HKCU\Software\Microsoft\Avalon.Graphics\DISPLAYn`.

Windows' values are saved before the first change (`%APPDATA%\SafeText\reglages.json`) and can be put back from "My settings". Apps already open pick up the change when restarted. Firefox has its own setting (`gfx.font_rendering.cleartype_params.cleartype_level`).

## Building

.NET 10 SDK on Windows:

```bash
dotnet run                 # debug
dotnet publish -c Release  # one SafeText.exe in bin/Release/net10.0-windows/win-x64/publish/
```

Command-line options: `--lancer calibration|modernes|classiques`, `--page <key>`, `--langue en|fr`, `--appliquer oled|cleartype|origine` (applies and exits), `--capture <folder>` (draws every page off screen into PNG files and exits).

## Credits

Window and theme from ImageShack for Windows, same look as SafeHDR. The Windows 7 icons in `Images/icones` belong to Microsoft (see `Images/icones/LISEZMOI.txt`).

## License

GNU GPL v3 or any later version, see [LICENSE](LICENSE).
