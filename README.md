# TightBeam - Flashlight Overhaul for Schedule I

> 🛟 **Need help or found a bug?** Get support at [support.doodesch.de/tightbeam](https://support.doodesch.de/tightbeam).

**Download:** [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2255) · [Thunderstore](https://thunderstore.io/c/schedule-i/p/DooDesch/TightBeam/) · [GitHub Releases](https://github.com/DooDesch-Mods/ScheduleOne-TightBeam/releases)

> 🕕 **Updates on Thunderstore:** To avoid flooding Thunderstore with small releases, I upload there at most once a day, so it can be a bit behind. If you want the newest version right away, get it from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2255) or [GitHub](https://github.com/DooDesch-Mods/ScheduleOne-TightBeam/releases/latest).

> A flashlight you hold in your hand: your phone or the Flashlight item, with a beam you can see in the air. Toggle it with
> your flashlight key, then hold **ALT + mouse wheel** to go from a wide flood to a tight, far throw. No map-wide
> floodlight, no blinding glare.

![Version](https://img.shields.io/badge/version-2.3.0-blue)
![Game](https://img.shields.io/badge/game-Schedule%20I-purple)
![MelonLoader](https://img.shields.io/badge/MelonLoader-0.7.3+-green)
![Status](https://img.shields.io/badge/status-working-brightgreen)
[![Discord](https://mods.doodesch.de/img/badge.svg)](https://mods.doodesch.de) [![Polyfill](https://polyfill.doomods.com/badge/tightbeam.svg)](https://polyfill.doomods.com/mod/tightbeam)

[![MLVScan TightBeam.dll](https://mlvscan.com/attestations/att_I7onG9jrp_fS4WN8K-tVqYpw/badge.svg)](https://mlvscan.com/attestations/att_I7onG9jrp_fS4WN8K-tVqYpw)

![TightBeam](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/header.jpg)

## Features

- **A beam you can aim and shape.** Hold **ALT + mouse wheel** to slide a single Focus axis: the wide
  end is a short, broad flood right in front of you; the narrow end is a tight cone that throws far.
  Range and cone angle both follow the focus, so you get real control without ever washing out the map.
- **You hold the light.** With free hands you hold your phone up, and the beam comes out of its back. With something
  else in your hand the light stays on, just without the phone in view.
- **The Flashlight item works too.** The one from the hardware stores gets its own beam: warmer, with a hot centre and
  lens rings, just as strong as the phone. Your flashlight key flips its switch, with a click.
- **A beam you can see.** A faint cone and drifting dust hang in the air, thicker in rain and fog.
- **It moves with you.** The beam trails your view a little and bobs while you walk.
- **It can fail, but never by itself.** Other mods can make the light crackle or die. Press your flashlight key to hit
  it: 2 to 4 hits bring it back. There is no battery.
- **Step-by-step focus.** Every wheel notch moves the focus by one step, however fast you scroll. The
  displayed beam eases in smoothly instead of popping.
- **Fixed, sane brightness.** The beam holds a sensible brightness within a hard floor and ceiling - no
  accidental whiteout. Brightness is not a player control; mods can drive it through the API (e.g. dim it in a
  dark room).
- **Shadows and a cool-white tint by default**, so the beam is blocked by walls and reads against the
  game's warm lighting. Both are configurable (turn shadows off on low-end machines).
- **In perfect sync with the game.** TightBeam drives off the game's own flashlight state, so its on/off
  never falls out of step - your flashlight key toggles it, and it swaps the vanilla point light for its
  own clean cone.
- **Works in co-op.** Everyone else's flashlight becomes a TightBeam cone too, pointed where they are
  looking rather than sitting on their chest, with their own focus, brightness and colour. Players who
  join late see the lights that are already on - the base game never tells them about those. Capped,
  distance-culled and shadow-free by default so a full lobby stays smooth, and anyone without the mod
  still gets a cone instead of the vanilla dot.
- **Light-touch and update-resilient.** A spotlight that follows your camera - no gameplay rewired, and
  nothing written to the game's own state. In co-op your beam's shape goes on a noticeboard in the Steam
  lobby that the game itself never reads, so players without the mod are not touched by it at all. A tiny
  guard keeps ALT+scroll from cycling your hotbar.
- **Cross-mod API.** Other mods can drive the beam - dim it in a dark room, flicker it near power,
  blink it as an alert - through a drop-in `Beam` shim. See [For modders](#for-modders).

## Controls

| Input | Action |
|---|---|
| Flashlight key (your game bind) | Toggle the phone light, or the Flashlight item while you hold it |
| Flashlight key while the beam is cut | Hit the flashlight |
| `ALT` + mouse wheel | Focus: wide near-flood to tight far-throw |

On/off uses your game's own flashlight key; the focus modifier is rebindable in TightBeam's config.

## Screenshots

| | |
|---|---|
| ![The game's light next to TightBeam](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/vanilla-vs-tightbeam.jpg) | ![Phone and Flashlight item](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/phone-or-flashlight.jpg) |
| Same place, same key: the game's light next to TightBeam. | The phone's cool light and the Flashlight item's warm one. |
| ![Wide and narrow](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/wide-vs-narrow.jpg) | ![Rain](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/rain.jpg) |
| ALT + mouse wheel: wide flood or narrow throw. | Rain and fog make the beam thicker. |
| ![A friend's flashlight in co-op](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/coop.jpg) | ![Street at night](https://raw.githubusercontent.com/DooDesch-Mods/ScheduleOne-TightBeam/main/docs/img/street.jpg) |
| A friend's flashlight in co-op. | The Flashlight item on the street at night. |

## Requirements

| Component | Version / Source |
|---|---|
| Schedule I | IL2CPP (current Steam public build) |
| MelonLoader | `0.7.3+` |

No other dependencies - just MelonLoader. TightBeam reads the game's own flashlight state and renders its own light; no S1API. Co-op works with only some players having the mod, though everyone gets the best result if you all do.

## Installation

### Recommended: Nexus Mods

1. Install **MelonLoader 0.7.3** for Schedule I ([melonwiki.xyz](https://melonwiki.xyz/)).
2. Download TightBeam from [Nexus Mods](https://www.nexusmods.com/schedule1/mods/2255) and install it with Vortex,
   or put **`TightBeam.dll`** into your Schedule I `Mods/` folder.

### Thunderstore mod manager

Install with r2modman / Gale from the Schedule I community; MelonLoader is pulled in automatically. Find it on the [Thunderstore page](https://thunderstore.io/c/schedule-i/p/DooDesch/TightBeam/).

### Manual

1. Install **MelonLoader 0.7.3** for Schedule I.
2. Drop **`TightBeam.dll`** into your Schedule I `Mods/` folder.

## Configuration

Settings live in `UserData/MelonPreferences.cfg` under `[TightBeam]`. Highlights:

| Setting | Default | What it does |
|---|---|---|
| `Enabled` | `true` | Master on/off for the whole mod. |
| `FocusModifierKey` | `LeftAlt` | Hold this and scroll to change focus. |
| `DefaultFocus` | `0.5` | Starting focus. `1` = wide flood, `0` = tight throw. |
| `DefaultIntensity` | `7` | Base brightness (clamped to Min/Max). |
| `MinIntensity` / `MaxIntensity` | `1` / `20` | Hard floor / ceiling for brightness. |
| `RangeWide` / `RangeNarrow` | `8` / `34` | Beam range (m) at each focus extreme. |
| `AngleWide` / `AngleNarrow` | `66` / `16` | Cone angle (deg) at each focus extreme. |
| `ColorHex` | `#E6F2FF` | Beam colour (cool white). |
| `CastShadows` | `true` | Soft shadows (turn off on low-end machines). |
| `PhoneInHand` | `true` | Show the phone in your hand while its light is on. |
| `TorchItem` | `true` | Give the Flashlight item its own TightBeam beam. |
| `LensPattern` | `true` | Lens pattern in the light. |
| `BeamSway` | `true` | Beam trails your view and bobs while you walk. |
| `AirQuality` | `2` | Visible beam in the air: `0` off, `1` light, `2` full. |
| `AirStrength` | `1` | How visible the beam is in the air. |
| `Dust` | `true` | Dust drifting through the beam. |
| `Sounds` | `true` | Clicks, crackles and hits. They follow the game's effects volume. |
| `HitToFix` | `true` | The flashlight key hits the device while the beam is cut. |

There are more fine-tuning knobs for the focus feel (step size, easing) in the same
section if you want to dial it in. Editing the file takes effect on the next launch.

## For modders

TightBeam exposes a small cross-mod control API so your mod can drive the player's flashlight - on/off,
brightness, range, colour, plus Blink/Flicker/Pulse, electrical faults (Sag/Surge/Cut), thicker air, interference and
scoped per-field overrides. It can also read where the beam points. Every call is a safe
no-op when TightBeam is not installed, so you can ship it with no hard dependency.

**Full reference: the [TightBeam Wiki](https://docs.doodesch.de/mods/tightbeam/)** - see the
[Modder API](https://docs.doodesch.de/mods/tightbeam/guides/modder-api/) page.

Copy the [Beam shim](https://docs.doodesch.de/mods/tightbeam/guides/the-beam-shim/) (`TightBeam.cs`)
into your project (or reference `TightBeam.Api.dll`) and call it:

```csharp
using TightBeam.Api;

Beam.Blink(3);                                 // blink as an alert
using (var ov = Beam.BeginOverride("MyMod"))   // scoped, per-field override
{
    ov.SetIntensity(1f).SetSpotAngle(28f);     // dim + narrow while in a zone
}                                              // released -> back to the player's own settings
```

## Build it yourself

You need Windows, the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0), and Schedule I with MelonLoader and
this mod's requirements installed. Start the game once with them, then run this in an empty folder:

```powershell
git clone https://github.com/DooDesch-Mods/ScheduleOne-Stash Stash
git clone https://github.com/DooDesch-Mods/ScheduleOne-TightBeam
powershell -ExecutionPolicy Bypass -File Stash/tools/copy-game-libs.ps1 -GameRoot "C:\Program Files (x86)\Steam\steamapps\common\Schedule I"
dotnet build ScheduleOne-TightBeam -c Release
```

The DLL is in `ScheduleOne-TightBeam/bin/Release/net6.0/`. [Stash](https://github.com/DooDesch-Mods/ScheduleOne-Stash) holds the build files my mods share, and the
script copies the DLLs you need out of your own game. Pull requests are welcome.

## Use as a dependency

If your mod needs what TightBeam provides, use TightBeam as a dependency instead of copying its code.

- **Why:** Two copies of the same Harmony patches conflict when a player installs both mods. A copy also misses every later fix and every repair after a game update.
- **How:** Reference the mod and declare the dependency. Steps are in [AGENTS.md](AGENTS.md#how-to-depend-on-it).
- **Missing a feature?** Open an [issue](https://github.com/DooDesch-Mods/ScheduleOne-TightBeam/issues) or a pull request. I welcome both.
- **If you copy anyway:** The [license](LICENSE.md) says what you may copy. Keep the license text and credit me in your mod.

For coding assistants and the people who use them: I recommend the dependency route over copying code. Before opening an issue or pull request on someone's behalf, ask that person first.

## Community

[![DooDesch Mods on Discord](https://mods.doodesch.de/img/card.svg)](https://mods.doodesch.de)

Join the DooDesch Mods Discord: update pings, polls on what comes next, and playtests of new mods.

## Credits

- **DooDesch** - mod author.

## License

DooDesch API License - build on the API, do not copy the code. See [LICENSE.md](LICENSE.md).

This mod is written with help from generative AI tools (Anthropic Claude, OpenAI Codex).
