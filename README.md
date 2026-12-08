# Frostfire

One app for my peripherals and PC lighting, instead of four vendor apps fighting over the same LEDs.

It talks to each device directly:

- **OMEN Mindframe Prime** headset: lighting, cooling, mic settings, hardware EQ, and the C-Media effects (10-band EQ, Surround Max, Dynamic Bass, Smart Volume, Audio Brilliant, Voice Clarity). No OMEN Gaming Hub needed.
- **Attack Shark X11** mouse: lighting, DPI stages, polling rate, angle snap, ripple control, key response, battery.
- **AULA F99** keyboard: all 15 onboard effects (including the key press ones), the side light bar, battery.
- **Fans, RGB RAM and motherboard** through [OpenRGB](https://openrgb.org).

Lighting is split into color and effect. Both are global by default, and any device can take its own color, effect, brightness, or just switch off. There's also a wallpaper mode that picks the most vivid color from your current wallpaper (Wallpaper Engine or a normal Windows one) and remembers it per wallpaper.

## Install

Windows 10 or 11, nothing else to install first.

```powershell
.\install.ps1
```

This builds Frostfire with the C# compiler that ships with Windows, puts it in `%LOCALAPPDATA%\Programs\Frostfire`, grabs OpenRGB 1.1, adds a Start menu shortcut, and registers OpenRGB to start at login. That last part needs one admin prompt, because OpenRGB has to run as admin to reach RGB RAM.

For RGB RAM you also need the [PawnIO](https://pawnio.eu) driver. Fans and the motherboard work without it.

To remove it again:

```powershell
.\uninstall.ps1
```

## Build only

```powershell
.\build.ps1
```

Output goes to `bin\Frostfire.exe`. When run from `bin`, it looks for OpenRGB in `engine\` at the repo root.

## Notes

- The mouse only answers while it's awake. If its settings haven't loaded, move it.
- Mouse and keyboard store lighting in their own memory, so changes take a moment to reach them and stay even when Frostfire is closed. Each keyboard save is checked packet by packet and read back afterwards.
- Colors are converted for LEDs before they're sent, so what you pick on screen is what the hardware shows.
