<img src="Workshop-Modern.jpg" alt="Aftershock Warheads cover" align="right" width="180">

# Aftershock Warheads

[Latest release](https://github.com/verf1x/sbox-aftershock-warheads/releases/latest) · [Build checks](https://github.com/verf1x/sbox-aftershock-warheads/actions/workflows/release.yml)

85 bombs, rockets and other explosives for Sandbox in s&box. An unofficial remake of [Dub’s GWarheads](https://steamcommunity.com/sharedfiles/filedetails/?id=2533054539).

Version 1.1.0 includes the 19 spawnable items from [Gredwitch Base](https://steamcommunity.com/sharedfiles/filedetails/?id=3861567377). Seven use existing Aftershock entries. The other twelve use models from [Gredwitch’s Base](https://steamcommunity.com/sharedfiles/filedetails/?id=1131455085), timings from the original prefabs and Aftershock effects. Another 66 models come from GWarheads. Seven objects keep their Aftershock models because the archives refer to external assets. No additional downloads are required.

[Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3857899629) · [Report a bug](https://github.com/verf1x/sbox-aftershock-warheads/issues/new?template=bug.yml) · [Development and tests](docs/development.md)

<br clear="right">

![85 spawnable items in Aftershock Warheads](Gallery/06-85-items.jpg)

## Play

Subscribe on Steam, enable **Aftershock Warheads** and start a new **Sandbox** session on any map. Hold **Q** and open **Entities → Aftershock Warheads**. The addon includes its own models and sounds.

| Item | Controls |
| --- | --- |
| Impact bomb | Drop it from a height or throw it at a wall. A hard hit triggers it automatically. |
| Rocket | Aim with the physics gun. Right-click to freeze it, release both mouse buttons, then point at the rocket and press **E**. |
| AW Detonator (host only) | Open **Q → Tools → AW Detonator**. Right-click each charge to link it. Left-click to fire the group. Press **R** to clear the links. |
| Timed sequence | Crouch and right-click to add a second of delay before linking a charge. The display wraps back to zero after 30 seconds. |

Shock waves can break welds and throw frozen props. Map geometry stays intact. Nuclear fallout lasts a minute and can kill you again if you respawn near the blast. Move away until the Geiger counter quiets down.

## Screenshots

![Mark-3 mushroom cloud drifting over Construct](Gallery/05-Mark-3.jpg)

<p>
  <img src="Gallery/02-AIM-9.jpg" alt="AIM-9 hitting stacked crates" width="49%">
  <img src="Gallery/03-Mk82-salvo.jpg" alt="Three Mk-82 bombs going off on Construct" width="49%">
  <br>
  <img src="Gallery/01-B61.jpg" alt="B61 blast above the city" width="49%">
  <img src="Gallery/04-Mk83.jpg" alt="Mk-83 explosion by the lake" width="49%">
</p>

## Troubleshooting

**Missing from the menu?** Try a fresh single-player game in the standard Sandbox mode with only Aftershock Warheads enabled. You can use Flatgrass for a quick test.

**Bombs spawn but nothing happens?** Try dropping a Mk-82 from high up. For rockets, let go of the physics gun controls before pressing **E**. If it still fails, [open an issue](https://github.com/verf1x/sbox-aftershock-warheads/issues/new/choose) with the map, item name and what happened.

## Source and credits

Edit the C# files in [Source](Source) and run `node build-addon.cjs` to rebuild the script. Open `aftershock_warheads.sbproj` in the s&box editor to compile the assets. See the [development notes](docs/development.md) for the in-game tests.

Original code is available under the [MIT license](LICENSE). The license covers code only. The models, artwork, screenshots and audio are separate.

- [Dub and the GWarheads contributors](https://steamcommunity.com/sharedfiles/filedetails/?id=2533054539) created the original Garry’s Mod addon.
- [Kenney](https://kenney.nl/assets/smoke-particles) made the [smoke sprites](Assets/awfx/license.txt) (CC0).
- [cookies+policy](https://freesound.org/people/cookies%2Bpolicy/sounds/555921/) recorded the [Geiger counter clicks](Assets/awfx/credits.txt) (CC0).
