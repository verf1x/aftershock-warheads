## Development

The game loads the single script in Assets/entity. Edit `Source/*.cs` and run `node build-addon.cjs` to rebuild it. The model and sound generators use Node and ffmpeg on the developer machine. Run `node models.cjs` for the airframes, `node blast-meshes.cjs` for the fire and debris meshes and `node sounds.cjs` for the launch and rumble tracks. The editor compiles the assets.

## Releases

The first numbered release is v1.0.0. Increase the patch number for fixes, the minor number for new features, or the major number for incompatible changes.

1. Change `VERSION` (for example, `1.0.1`) and add `releases/1.0.1.md` with the release notes.
2. Run `node build-addon.cjs` and `node tools/check.cjs`. Commit the generated Workshop text and script along with the changes.
3. Push or merge to `main`. GitHub Actions checks the generated files, entity references, models and balance. If the version is new, the workflow tags the tested commit and publishes a GitHub Release. Existing releases stay unchanged. Pull requests only run checks.

GitHub publishes source snapshots. Run the in-game tests below and use the s&box Workshop Publisher for the playable build. Update item 3857899629 with the matching `Workshop-EN.txt` only after that build is live. Keep the Steam login on the publishing machine.

## Blast balance

`Source/BlastProfile.cs` sets radius, damage and push at spawn. The old prefab values are defaults. Run `check-balance.txt` to check loaded profiles, family ordering and paired variants. The build rejects missing or duplicate entries.

The numbers are gameplay settings. We group variants by payload and compress the scale to fit Sandbox maps. Variable yields, prototypes and fictional variants use one fixed preset each. The salted versions share their parent’s initial blast. The radiological device uses a small conventional blast with local contamination. The M390 produces a smoke marker.

The [USAF JDAM fact sheet](https://www.af.mil/About-Us/Fact-Sheets/Display/Article/104572/joint-direct-attack-munition-gbu-313238/) and [BOLT-117 museum entry](https://www.nationalmuseum.af.mil/Visit/Museum-Exhibits/Fact-Sheets/Display/Article/196016/texas-instruments-bolt-117-laser-guided-bomb/) describe the bombs under the guidance kits. The [IAEA overview](https://www-pub.iaea.org/MTCD/Publications/PDF/EPR-Medical_T_2011/PDF/FrequentlyAskedQuestionsFAQs.pdf#page=3) explains the distinction between radiological and nuclear events.

## Smoke

`AWBlastWave` moves the plume along world +X. The shader moves the upper layers faster and stretches the smoke as it thins. This wind is local to the effect. It doesn't move props or change the fallout zone.

Up to four plumes use ray marching at once. Extra blasts use drifting sprites until they dissipate. Dust and sparks use particles, and flying shards are cosmetic. Run `node plume-noise.cjs` to regenerate the noise texture used by `aw_plume.shader`.

The shader reads the opaque depth buffer and stops each ray at the nearest wall or prop. To check occlusion, put a wall between the camera and a distant blast so it hides half the plume. The visible half should end at the edge of the wall. Dust that has already reached the camera side of the wall can still be visible.

Run `check-smoke.txt` in a fresh test session to check that all 73 items load the material and start drifting. The test clears the effects between blasts. To check the full animation, watch an Mk 83 for five seconds and a Mark-3 for thirty seconds from a fixed camera.

## Tests

The `check-*.txt` files contain individual sbox-cli run_csharp tests. Use a disposable Sandbox play session. The tests spawn objects and trigger explosions. The flight test launches all 11 rockets horizontally. Compare the signed forward speed in game units per second to flight-gmod.txt. Its columns are entity, game time since activation, forward speed, displacement and vertical speed. The GMod baseline used gm_flatgrass with the installed GWarheads archive mounted in isolation and the original rocket scripts. Timing varies by physics tick.

Run `check-first-impact.txt` on Flatgrass to drop all 73 items. The test reduces blast damage and range to isolate the drops. Expect 53 first-contact detonations and 20 items that stay intact. The game checks the bomb's speed just before contact, so a rebound no longer masks the impact. Unlike the original advanced bombs, these can go off on the first hard hit without arming.

Run `check-fps.txt` on Flatgrass to measure six Mk-82 effects and one and four Mark-3 effects. The test starts the waves directly to isolate them from the initial damage and debris. Compare runs with the same window focus, frame cap, map and camera. The particle counter includes nearly transparent particles.

Run `check-nuclear-frames.txt` in a disposable Flatgrass session after spawn protection ends. The default test detonates four Mark-3s. Change count to 8 for a larger burst. The test gives only the bomb props extra health so a neighboring blast cannot erase a bomb before it fires. Check that the active wave count matches. The player can die and respawn during the test. The timer measures wall time between scene updates, including the first detonation. The row at -1 is the idle baseline. Each subsequent row counts frames over 16.67 ms in a one-second interval. Compare first and repeat runs separately.

Run `check-fallout-range.txt` after spawn protection ends. It overlaps two zones, moves out of the damaging core and speeds up the rest of the test. Check that health stops dropping, grain disappears at 30 game seconds and the zone expires at 60. To test real deaths and respawns, run `check-fallout.txt` near the Flatgrass spawn and stay near ground zero.

## Visual references

Original game meshes, with proportions adjusted for Sandbox. Variants share family silhouettes. No photos, GMA files or third-party game models are included.

- [Fat Man casing, National Museum of the Pacific War](https://www.pacificwarmuseum.org/visit/exhibits/artifacts/bomb-casing)
- [HVAR, National Museum of the US Air Force](https://www.nationalmuseum.af.mil/Visit/Museum-Exhibits/Fact-Sheets/Display/Article/196091/5-inch-hvar/)
- [Sparrow I, Cradle of Aviation Museum](https://www.williammaloney.com/Aviation/CradleOfAviationMuseum/Rockets/pages/02SperrySparrowIMissile.htm)
- [Tsar Bomba exhibit](https://www.rtl.fr/actu/international/guerre-en-ukraine-qu-est-ce-que-la-tsar-bomba-7900129558)
- [B61](https://en.wikipedia.org/wiki/B61_nuclear_bomb), [Mark 5](https://en.wikipedia.org/wiki/Mark_5_nuclear_bomb), [Mark 21](https://en.wikipedia.org/wiki/Mark_21_nuclear_bomb), [MOAB](https://en.wikipedia.org/wiki/GBU-43/B_MOAB), [Tiny Tim](https://en.wikipedia.org/wiki/Tiny_Tim_(rocket)), [Tallboy](https://en.wikipedia.org/wiki/Tallboy_(bomb)) and [Grand Slam](https://en.wikipedia.org/wiki/Grand_Slam_(bomb)) photo references.

The shock wave affects physics props. Fixed map geometry stays in place. The custom camera effects and remote were tested on the host in single player.
