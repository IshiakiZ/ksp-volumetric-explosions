**Still a prerelease, and the main download.** Volumetric Explosions 0.14.3 has run on few computers yet: one Windows PC with one graphics card here, and some players' since the prereleases of 2026-12-06. So it may still have bugs. It is the download SpaceDock gives and GitHub's latest release; if something goes wrong, say so on [its GitHub page](https://github.com/IshiakiZ/ksp-volumetric-explosions/issues) or with Keystone's **Send feedback**. It is [0.14.2](https://github.com/IshiakiZ/ksp-volumetric-explosions/releases/tag/v0.14.2) with what players and the owner asked for since: a new splash for a blast at sea, lighter rocket smoke, smoke that lies on the ground, and fewer stalls.

Install it by hand: put the `VolumetricExplosions` folder from the zip into GameData, over the one there. [Keystone 0.13.2](https://github.com/IshiakiZ/ksp-keystone/releases/tag/v0.13.2) offers it on the mod's page. Not on CKAN yet.

---

Needs no other mod. With [Fragmentation 0.9.0](https://github.com/IshiakiZ/ksp-fragmentation/releases/tag/v0.9.0), a part a weapon or heat destroys breaks into its own pieces, and BD Armory's rounds hole parts; with an older Fragmentation those parts leave this mod's wreckage, as before.

**New in 0.14.3:**

* **A new splash for a blast at sea.** The thrown water is drawn as itself: every parcel of it as flakes at the screen's
  own pixels, so the column's jets, crown and falling drops each show, white in the sun and blue-grey in its shade. It
  was drawn through the air's cells as a soft white bush. The jets fray at their tops in the spray's small eddies (no
  more round white balls), and the white water round the blast is fed by the blast's own falling water and fades by
  itself, where it was a disc timed by the clock. Nothing of it is animated: it all follows the water's flight. Drawn
  as flakes, the column costs about 5 ms a frame less here than drawn through the air's cells.
* **A blast on land throws its earth.** A crater's earth flies as clods in fingers that fan out of the fire as thin dark
  streaks, shedding their dust along the way, lit by the smoke's own light. It was jets of dusty air.
* **Lighter rocket smoke.** Burning fuel's soot is now as measured (a kerosene pool fire's 42 g a kilogram, where it
  was 75), so a pad crash's cloud is a lighter brown-grey, not dark grey with black streaks. A kerosene rocket's trail
  stays pale until high up (it turned black from 4 km), and where its water condenses it comes out white: the drops
  grow on the exhaust's soot, many and small.
* **Smoke lies on the ground.** Only fine windows of air looked for their ground; a coarse one stood on a level floor at
  the height where the smoke began, so smoke carried over lower land floated at that height. Every window now finds its
  own ground.
* **No green fire on the pad.** A kerosene engine's first half second is its igniter's green, and the lamps that light
  the pad and its cloud kept that colour as long as they lived. They now follow the fire's colour.
* **A climb's trail whole at every setting** and past 16 km, with no beads or gaps; at `low` and `lowest` it is drawn
  as a tube where the trail's cells are coarse.
* **Fewer stalls.** The frame-rate guard timed the smoke by making the processor wait for the graphics card, which
  stalled a frame or two every few seconds on a busy card; it now reads the card's own clock. When the card's memory
  runs short the smoke now gives way, where Windows moved the game's things off the card and frames ran 100 to 260 ms
  for seconds at `high`. Smoke the camera can't see is lit every fourth turn, and a blast's burst goes in whole at any
  frame rate.
* **Seams.** A crash's smoke column beside the pad is no longer cut straight at a window's face (issue 3), and where a
  blast's air meets the standing air they share their smoke and wind. A fireball's rim no longer glows white past its
  flame.
* **No old smoke in the new.** A fire no window of air holds (a fuel stain alight far from a crash) lays its soot as
  smoke tubes, where the old particle engine drew a grey-black blob beside the simulated smoke.
* **For other mods:** level 9 of its way in hands a part destroyed by a weapon, heat, pressure or too many g to a mod
  that breaks parts into pieces of its own, and level 10 tells it of each BD Armory round that strikes a part (as
  Fragmentation 0.9.0 does).

Since 0.12.0, the last full release, it brings the simulated air of the prereleases 0.13.0 to 0.14.2: fire and smoke
worked out as moving air on the graphics card, where the game runs on Direct3D 11. See
[0.14.2's notes](https://github.com/IshiakiZ/ksp-volumetric-explosions/releases/tag/v0.14.2) for all of it.

Known:
* A big part's sections are cut from its largest mesh only, and on the sea they lie on the water as on the ground.
* The white water round a blast at sea shows as a flat white ring at the column's foot at 2 to 3 s.
* Hitches: a launch's first windows of air are made in one frame at ignition (about 100 ms here); a trail window made
  or two merged costs a frame of 20 to 45 ms about once a second on the way up. Below 30 frames a second the air falls
  behind the game's clock.
* Engine flames (Engine Flames), re-entry plasma, sparks, flying pieces, shock fronts, the splashes of pieces and shells,
  BD Armory's small shells (under 1.5 kg of TNT) and its missiles' flames stay the particle engine's, by design.
* KSP Retooled (Unity 6): the version file now allows KSP up to 1.13.99, but nothing has been tried there.

Made and tried on Windows (Direct3D 11) only, on one graphics card. The simulated air has no OpenGL version: on a Mac or
Linux, or a Windows game started with OpenGL, everything is made as particles, as in 0.12.0, untried there since. The
download carries the mod's library for Windows only. Installing it over an older version puts `PluginData/settings.cfg`
back as it comes: set again anything you changed there or on Keystone's page.
