# TightBeam - Flashlight Overhaul for Schedule I

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/tightbeam](https://support.doodesch.de/tightbeam).

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2255) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-TightBeam/releases/latest).

> **A flashlight you hold in your hand.** Your phone or the Flashlight item, with a beam you can see in the air. Hold
> **ALT + mouse wheel** to go from a wide flood to a tight, far throw. Works in co-op.

![Version](https://img.shields.io/badge/version-2.3.0-blue)
![Game](https://img.shields.io/badge/game-Schedule%20I-purple)
![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3+-green)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/tightbeam.svg)](https://polyfill.doomods.com/mod/tightbeam)

[![MLVScan TightBeam.dll](https://mlvscan.com/attestations/att_I7onG9jrp_fS4WN8K-tVqYpw/badge.svg)](https://mlvscan.com/attestations/att_I7onG9jrp_fS4WN8K-tVqYpw)

![TightBeam](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/header.jpg)

## Features

- **Two flashlights.** The phone is up in your hand and gives a cool, even light. The Flashlight item from the hardware
  stores is warmer, with a hot centre and lens rings. Both are equally strong.
- **Wide or far.** Hold **ALT** and scroll: a broad flood for the room, a tight spot for the end of the street.
- **A beam you can see.** Light and dust hang in the air, thicker in rain and fog.
- **It moves with your hand.** The beam trails your view a little and bobs while you walk.
- **Real sounds.** A click for the switch, a crackle when something is wrong.
- **It can break, but never by itself.** Some mods can kill the light. Press your flashlight key to hit it until it works
  again. There is no battery.
- **Works in co-op.** Your friends' beams point where they look, even if they don't have the mod.
- **No glare.** It never lights up the whole map, and walls block it.
- **For modders:** dim, flicker, cut or override the light through the
  [Modder API](https://docs.doodesch.de/mods/tightbeam/guides/modder-api/).

## Controls

- Your flashlight key: light on and off. With the Flashlight item in your hand, it switches that one.
- `ALT` + mouse wheel: wide or narrow. The key can be changed in the settings.

## Screenshots

![The game's light next to TightBeam](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/vanilla-vs-tightbeam.jpg)
![Phone and Flashlight item](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/phone-or-flashlight.jpg)

## Requirements

- **Schedule I** (IL2CPP) with **MelonLoader 0.7.3+**. No other dependencies.

## Settings

In `UserData/MelonPreferences.cfg` under `[TightBeam]`. Every effect has its own switch: `PhoneInHand`, `TorchItem`,
`LensPattern`, `BeamSway`, `AirQuality` (0 = off), `Dust`, `Sounds`, `HitToFix`. Colour, brightness, range and angle are
there too, and `CastShadows` for slower PCs.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

## License

DooDesch API License - build on the API, do not copy the code. See [LICENSE.md](https://github.com/DooDesch-Mods/ScheduleOne-TightBeam/blob/main/LICENSE.md).

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).

If you have fun with it, a like on the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/TightBeam/) really helps other people find it (thumbs up next to Download, you need to be logged in) - ty either way, and lemme know if anything breaks or you've got ideas
