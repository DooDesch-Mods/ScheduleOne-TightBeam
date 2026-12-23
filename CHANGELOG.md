# Changelog

All notable changes to TightBeam are documented here. This project adheres to
[Semantic Versioning](https://semver.org/).

## [2.3.0] - 2026-12-24

### Added

- You hold your phone up while its light is on and your hands are free. `PhoneInHand` turns it off.
- The Flashlight item from the hardware stores has its own warm beam. Your flashlight key switches it on and off.
- You can see the beam and the dust in it, more so in rain and fog. `AirQuality` and `Dust` control it.
- The beam trails your view a little and bobs while you walk (`BeamSway`), and the switch clicks (`Sounds`).
- When another mod makes your light fail, press your flashlight key to hit it until it works again.

### Fixed

- In co-op your friends see your focus and colour. They only saw a standard beam before.

### For mod authors

- `Beam.TryGetPose` reads where the light is, where it points and how bright it is.
- `Beam.Sag`, `Surge`, `Cut` and `Restrike` run electrical faults that other players see too; `IsCut` reports one.
- `OverrideHandle.SetAir` thickens the air in the beam, `SetInterference` disturbs the light.
- `Beam.AbiVersion` is 3. Copy the new `TightBeam.cs` for these; older copies keep working.

## [2.2.1] - 2026-12-22

### Changed

- A hard flick of the wheel sends the beam all the way to wide or narrow; normal scrolling never does.

### Fixed

- Scrolling the focus no longer jumps between wide and narrow. Every wheel notch moves it one step, set by
  `FocusSensitivity`.

## [2.2.0] - 2026-12-07

### Added

- Ready for game update 0.4.8 (also runs on 0.4.7).
- Texts follow the game language: German, French, Spanish, Italian, Portuguese, Japanese and Chinese.

## [2.1.4] - 2026-11-19

### Fixed

- Turning the flashlight on no longer flashes the game's own lamp for a moment before the beam appears.

## [2.1.3] - 2026-11-02

### Changed

- Thunderstore and Nexus Mods may now review the mod files: the license names their package review as an exception.

## [2.1.2] - 2026-11-02

### Fixed

- Works on Schedule I 0.4.7.
- Errors in the background now show up in the log instead of failing quietly.

## [2.1.1] - 2026-08-04

### Fixed

- TightBeam costs almost nothing while your flashlight is off. It was recomposing the beam and carrying
  the light around behind the camera on every frame, for a light nobody could see.

## [2.1.0] - 2026-08-01

### Fixed
- Works on Schedule I 0.4.6f11. Stay on 2.0.0 if you are still playing 0.4.5f2.

## [2.0.0] - 2026-07-26

Co-op.

### Added
- **Other players' flashlights are TightBeam cones too.** Aimed where they are actually looking, pitch
  included, instead of the small vanilla point light. Their own focus, brightness and colour come across
  live, so a beam looks the same from every seat.
- **Late joiners see the lights that are already on.** The base game never tells a joining player about a
  flashlight that was switched on before they arrived; TightBeam carries that state itself.
- Players without the mod still get a cone, drawn from your own default settings. Turn that off with
  `RemoteBeamsForUnmoddedPlayers` if you would rather see their vanilla light.
- Blink, flicker and pulse carry across, so a mod that dims or flickers your beam now reads correctly to
  everyone else instead of only to you.
- Performance controls for a full lobby: `MaxRemoteBeams` (default 4), `RemoteBeamMaxDistance`,
  frustum culling, and `RemoteShadowNearest` (default 0 - only your own beam casts shadows). Sized for
  lobbies well past the stock four players, since other mods raise that cap a long way.
- Sharing rides a part of the Steam lobby the game itself never reads or writes, so a player without
  TightBeam has nothing running on their machine because of you. Needs a Steam lobby: on a direct connect
  or a dedicated server you still get correctly aimed cones, just with your own default settings.
- **Modder API v2**: read the other players' beams - who has one, its shape and colour, where it starts
  and which way it points. Deliberately read-only: every player owns their own beam, so you drive the
  local one as before and it replicates by itself.

### Changed
- The transient effects now run from one shared implementation, so a flicker you see on someone else's
  beam has the same strength and rate as the one they see. It runs from each machine's own clock, so the
  noise is offset in phase rather than sample-for-sample identical - which is not something an eye can
  pick up on a flickering light.

### Notes
- Existing mods built against the v1 API keep working unchanged; the API only gained members.
- Single-player behaviour is unchanged - nothing is sent and no extra work runs.

## [1.0.0] - 2026-07-02

Initial release.

### Added
- A proper, limited-range handheld flashlight: one spotlight that follows the camera with a small
  hand-held offset and survives scene loads.
- **Focus control on ALT + mouse wheel** - a single axis from a wide near-flood to a tight far-throw,
  driving both range and cone angle. Velocity-sensitive: slow scrolling makes fine steps, a fast flick
  races the beam to the nearest extreme, and the displayed beam eases in smoothly.
- On/off follows the game's own flashlight (your flashlight key) as the single source of truth, so the beam
  is always in sync and can never drift; TightBeam dims the vanilla point light and shows its own cone.
- Brightness stays within a hard floor and ceiling and is driven by mods via the API - no player brightness keys.
- Soft shadows and a cool-white default tint, both configurable, plus configurable range/angle
  endpoints, colour, start-on and full key rebinding (MelonPreferences under `[TightBeam]`).
- **Cross-mod control API** (`TightBeam.Api` / the `Beam` shim): on/off, intensity, range, colour,
  Blink/Flicker/Pulse, fire-and-forget temporary overrides and a scoped per-field override stack. A safe
  no-op when TightBeam is absent, so consumer mods need no hard dependency.
- Keeps the game's own equipped-flashlight and phone lamp in sync when a mod override holds the beam
  dark, so blackout effects read correctly.
- Hotbar ALT+scroll guard so adjusting focus never cycles your hotbar slot.
