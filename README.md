# Volumetric Explosions

The game's flat explosion sprites replaced by a small simulation of fire, smoke and dust, drawn as a true volume and
lit by the sun, the sky and the fire. It changes nothing but the look. From 0.13.0, on Windows with the game's
Direct3D 11, the fire and smoke are worked out as moving air on the graphics card
([the simulated air](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/The-simulated-air)); elsewhere they are made as particles,
as before.

![The Kerbal X blown up on its pad as it lights: the fireball lifts on its own heat into black smoke that stands in billows, burning pieces fly clear trailing smoke, and fire burns on where the fuel spilt](src/VolumetricExplosions/img/volumetric-explosions.gif)

![The Kerbal X blown up on its pad as it lights, two and a half seconds on: the game's own explosion, a small flash and a few grey puffs, and the same blast with this mod, a fireball over the pad turning to soot as its burning pieces fly](src/VolumetricExplosions/img/explosions-compare.jpg)

*Left: the game's own explosion. Right: the same blast with the mod.*

![The same by night: the fireball lights the pad as it rolls up into dark smoke, burning pieces arcing out of it](src/VolumetricExplosions/img/volumetric-explosions-fireball.gif)

![The Kerbal X fallen back on its pad by night: it bursts into flame, embers flying, and burns on, lighting the smoke that climbs from it](src/VolumetricExplosions/img/volumetric-explosions-fire.gif)

![4.5 tonnes of TNT a metre under the sea: its water thrown up as a white column of jets and a crown of drops that fall back as rain, a ring of foam spreading on the sea round its foot](src/VolumetricExplosions/img/volumetric-explosions-sea.gif)

![Five of this mod's, each beside the photograph it was set against: a launch by day and by night, a rocket falling back on its pad, a blast under the sea and a nuclear cloud](src/VolumetricExplosions/img/explosions-beside-the-real.jpg)

*Left, this mod; right, what it was set against: NASA's photographs of a Space Shuttle lifting off by day (2007) and by
night (2000) and of Antares falling back on its pad (2014), the U.S. Navy's of USS Jackson's shock trial (2016), and the
Buster-Jangle Dog test (Nevada, 1951), a U.S. government photograph. The launches are the game's own shuttle, the
Dynawing, with Engine Flames and Rocket Smoke, the rocket falling back with Fragmentation too; the blast under the sea is
4.5 tonnes of TNT a metre down, the USS Jackson's own charge, its water thrown as drops in the simulated air (0.14.0);
the nuclear cloud is BD Armory's 1.5 kilotons, three minutes on.*

For Kerbal Space Program 1.12.x. It needs no other mod, and works with [BD Armory](https://github.com/BrettRyland/BDArmory) (0.10.0).

## What you get

* **Fire and smoke worked out as moving air** (0.13.0): where the game draws with Direct3D 11, a blast's fireball, its
  cloud, its burning pieces and the fire it leaves, a rocket's smoke and launch cloud, and the smoke of wrecks are a
  fluid worked out on the graphics card, in windows of cells that stand where something happens or travel with a
  rocket. It is pushed by what burns in it, rises on its own heat, is mixed by eddies, carried by the wind and lies on
  the ground; a launch's steam boils off the pad and climbs as one warm body; a building coming down drives its dust
  out along the ground round its foot. `simulated_air_quality` says how finely it is worked out (`auto` as it comes:
  the graphics card is timed and the finest level it can run is taken). On OpenGL, and on a card too slow for it,
  everything is made as particles, as 0.12.0 made it. The points after this one were written of the particle engine;
  it still makes everything where the air does not run, and beside the air it draws a blast's sparks, pieces, shock
  front and burn marks. [More](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/The-simulated-air).
* **Blasts at sea thrown as drops** (0.14.0): in the simulated air a blast in or at the sea throws its water up as
  parcels of drops, as high as its charge throws them (50 kg of TNT half a metre down, 250 and 4,500 kg a metre
  down raise columns of 137, 219 and 514 m), and they fall back as rain round a ring of foam spreading on the sea. Each blast has its own jets; a
  small charge under the water no longer bursts as a fireball in the air too. Until 0.14.0 the particles made a blast
  under the water.
* **Where the air's windows meet** (0.14.0): the handover between two windows wanders in from the face in billows, so
  a seam has a cloud's edge, not a straight line; smoke is no longer lost through the top of a finer window, nor piled
  where the air leaves a window, and no false updraft stands where one window sits in another. A burst gas tank or spilt
  oxidiser makes a cold white fog that pours down and spreads along the ground, gone as it warms.
* **Cheaper and steadier** (0.14.0): the smoke's picture is drawn with programs made for it ahead of time, so the graphics
  driver no longer slows the first seconds of a flight building its own; every flight timed for 0.13.0 runs as fast or
  faster, a blow-up on the pad 1.6 to 2 times. A launch's smoke keeps about 0.9 of what its engines make in its first
  seconds, where 0.82.
* **The ground lit as the fire sends it** (0.14.1): the light a blast throws on the ground, the pad and the
  buildings round it is measured from the fire as drawn, straight down, 45 degrees down and level, and each way gets
  its own: a pad under the black cloud stays in its shadow while the ground off to the side is lit by the fire it
  can see. Until 0.14.1 the lamp sent every way alike and lit the ground yellow by day.
* **Big parts break into big pieces** (0.14.2): a part reaching more than 8 m from its middle, a long tank or a ship's
  hull, is cut into sections that together are all of it: across its length into slices with torn edges, or along it
  into strips where what was in it burst it. A section left hanging over the ground falls over as it drops. The wreckage
  of any part starts out lying the way the part lay (the game stands an exploding part upright just before it dies).
* **The size setting reaches the fireball** (0.14.2): `size` makes a blast's fireball and cloud in the simulated air
  bigger, not only its dust: at 3, about three times as wide and as tall.
* **A new splash at sea** (0.14.3): a blast at sea's water is drawn as itself, every parcel of it as flakes at the
  screen's own pixels, so the column's jets, crown and falling drops each show, white in the sun and blue-grey in its
  shade; the jets fray at their tops in the spray's small eddies, and the white water round the blast is fed by its own
  falling water and fades by itself. Nothing of it is animated: it all follows the water's flight.
* **A land blast throws its earth** (0.14.3): a crater's earth flies as clods in fingers, thin dark streaks fanning out
  of the fire and shedding their dust along the way.
* **Lighter rocket smoke** (0.14.3): burning fuel's soot as measured (a kerosene pool fire's 42 g a kilogram, where 75),
  a kerosene trail pale until high up and white where its water condenses on the soot, smoke carried over lower land
  lying on that land, and the pad's lamps the fire's colour every frame (no green fire left on the pad).
* **Fewer stalls** (0.14.3): the frame-rate guard reads the graphics card's own clock, where it made the processor wait
  for the card, and the smoke gives way when the card's memory runs short.
* **What blew up decides the look:** fuel gives an orange fireball and thick dark smoke, solid propellant a white
  flash and pale smoke, a battery a blue-white flash. So does where: thin air, a vacuum, night.
* **Smoke that behaves like smoke:** it rises and rolls, drifts on the wind, lies on the ground, goes round buildings
  and is pushed about by craft.
* **Shock fronts, pieces and burn marks,** shadows under the smoke, and fires that burn on where fuel was spilt; a big
  blast's front lifting a ring of dust off bare ground, pieces throwing up dust or spray where they land, burn marks
  as real ones look, lopsided and streaked with soot, no two alike (0.8.0).
* **BD Armory's explosions** (0.10.0): with BD Armory installed, its shells, rockets, missiles and bombs go off as this
  mod's, each sized by the explosive in it: a shell's dark puff that hangs where it burst, a bomb's flash, shock front and
  brown cloud of earth thrown up out of its crater. Its sound and its damage stay its own.
  [More](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/What-decides-how-an-explosion-looks#bd-armorys-explosions-0100).
* **BD Armory's fire and smoke** (0.10.0): a burning part's fire and its smoke, a holed tank's spray, a missile's flame and the
  trail it leaves hanging, rockets' trails, guns' smoke, the puff and sparks where a shot strikes, flares, smoke screens and
  chaff, drawn as volumes too; with [Natural Ocean](https://github.com/IshiakiZ/ksp-natural-ocean), its rounds' splashes into the sea. Alt-B
  (Option-B on a Mac) flips between these and BD Armory's own. Only the look is changed.
  [More](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/BD-Armory).
* **Embers** (0.10.0): a fire on the ground sends up glowing bits that drift on its heat, dim and go out.
* **A nuclear explosion** (0.10.0): the flash and the light it throws, a fireball that rises into a mushroom cloud standing
  for minutes, its stem of dust and the dust its blast lifts off the ground, and a scorch mark where it was near the ground,
  worked out from the physics of a real one and judged against photographs of the tests. Nothing in the stock game is a
  nuke: it goes off for BD Armory's.
* **Blasts bring buildings down** (0.12.0): a blast strong enough where a building of the space centre stands wrecks it
  as its front arrives: a nuclear explosion for hundreds of metres or kilometres round (20 kilotons between the pad and
  the assembly building leaves nine of the centre's 39 buildings standing), a big rocket going up on the pad within some
  tens of metres. The game's own collapse and repair; `blasts_raze = false` turns it off.
* **Sharper smoke, blacker soot** (0.12.0): a blast's smoke stands in billows, where it was soft as cotton wool; a
  fuel fire's soot is black over its fire; the burning pieces a blast throws are each a little fire at the head of a
  thin line of smoke, no two alike, as in NASA's photographs of Antares in 2014; and smoke that stays where it is is
  drawn at the screen's full size for as long as the game holds 50 frames a second (`sharp_when_fast`, `sharp_fps`), at
  half size on a machine that cannot.
* **Smoke that changes in every frame** (0.12.0, the particle engine): its smoke's grids are made anew some eight to
  twenty-five times a second, and each new one used to come in a step, so that in a game drawing many more frames than
  that a fire and its smoke had a frame rate of their own. The smoke, its billows, its light, its fire and its shadow on
  the ground now go over from each grid to the next. Counted on a burning wreck with a grid to every seven frames: an
  eighth of the moving picture stepped before, under a hundredth after. The simulated air (0.13.0) steps the windows
  where something burns, and the pad's and the rocket's own, up to 66 times a second and lights them each time; the
  rest take turns.
* **A crash is one fire** (0.12.0): a rocket that falls on the ground goes up tank by tank, a dozen blasts within a
  second. They are now one fireball, as wide and burning as long as all their fuel together makes it (67 tonnes: some
  ninety metres across, glowing for its first seconds, black smoke by seven, a column climbing after), where each was
  a small fireball of its own that flung the ones before it apart: scraps of flame and smoke in a ring three hundred
  metres wide. A big fire's smoke is as thick as a small one's (it was a brown fog the ground showed through), the
  shaded side of a cloud shows its billows by the sky's light, and the smoke round a fire is lit and shaded by it,
  billow by billow. Smoke drawn at half size, as a busy scene's is, is enlarged more keenly.
* **A crash's fire stays with the wreck** (0.12.0): the game's physics can throw a part at thousands of metres a
  second for the instant before it breaks (seen with a rocket moved hard while its launch clamps held it), and a blast
  took that for the wreck's speed: the sky over the crash was strewn with balls of fire for hundreds of metres. A
  breaking part now goes no faster than its craft can have been going, and a blast that went off under the ground (a
  part pushed through the runway) is put on the ground over it. Set beside NASA's crash test of an airliner in 1984:
  one fire that darkens and climbs as black smoke.
* **An empty part does not burn** (0.12.0): a part with nothing in it that breaks by striking something, or that the
  physics flings, throws up its pieces and dust and no fire; each went with a small bang of its own, and an emptied
  rocket slid along the runway went up in a wall of fire. Set beside NASA's drop of an empty helicopter airframe in
  2013: a little dust. The dust off the runway and the pads is pale concrete's, where it was near black. Metal struck
  or dragged along the ground throws orange sparks low and on ahead with the wreck, which can be seen from afar at
  night (they were cream, thrown up all round, and too fine to be seen from sixty metres).
* **Buildings come down in dust** (0.12.0): a building of the space centre that comes down, by a blast or by being
  struck, goes in grey dust at its foot, as tall as it stood and all along it, which hangs for half a minute; the
  game's own explosions a hundred metres wide, its fire and its black smoke over a building are taken away. Set beside
  NASA's photographs of the Cape's towers brought down.
* **Smoke has a surface** (0.12.0): young, thick smoke ends at a hard edge, lobe upon rounded lobe, as a real launch
  cloud and a fuel fire's black smoke do; it was a soft mound with a fringe one saw into. Thin trails, stray puffs and
  old smoke still thin away. Its domes are larger, with the small billows as a texture on them, and it is lit and shaded
  dome by dome; a fuel fireball is yellow at its heart and its smoke black; a nuclear explosion's cap is a crust of
  lobes on a ropy stem. A launch's cloud of steam climbs and stands for half a minute. Each judged against photographs:
  NASA's of launch clouds and of a jet-fuel fireball, and the Nevada tests'.
* **Smoke that pours has its billows** (0.12.0): the smoke streaming from an engine, and a fire's column, showed one
  lump of the billows all along the stream: a rocket's cloud on its pad was smooth and soft, combed into fibres outward
  from the pad. Its billows now lie along the stream as well as across it, and go out with the smoke. A rocket's pale
  smoke has a little more light and shade with them: grey under its billows, where it was white on white.
* **Launches set beside NASA's photographs** (0.12.0): steam boils up off the pad's deck round the rocket's base as well
  as out of the trench's ends, and the flame lights it from all along its length: by day the base stands in steam lit
  gold and orange, white further off, and by night the steam is cream where brightest and brown in shade, its far sides
  and clefts in shadow, and stays lit as the rocket climbs away, as in NASA's photographs of the Falcon 9 by night (it
  was white all over, the flame's light coming up weakly from down in the trench). The floodlights' light on the smoke
  is shaded by its billows, so no dark smoke shows through the light grey. A solid booster's column goes soft as it
  spreads; an engine's plume opens wide in thin air.
* **Rocket fire as a Falcon 9's** (0.12.0, with [Engine Flames](https://github.com/IshiakiZ/ksp-engine-flames)): a kerosene engine's flame
  is white at its core and orange round it, as in NASA's film of Demo-2, where it was white with a white glow; it glows
  on yellow and orange as it cools, and its far end boils.
* **Blasts at sea set beside the Navy's** (0.12.0): a blast at sea throws its water up in jets, fingers of spray
  streaking up out of its white dome, as in the Navy's photographs of its shock trials (it was a soft white ball); the
  streaks stay beside the column and fall there, and its mist runs out low along the water in a widening ring, as round
  the foot of the column in the Navy's film of the USS Jackson. A warhead's under the water sends its gas up through
  the dome, grey with its smoke.
* **Behind Blackrack's clouds** (0.12.0): beside his volumetric clouds, smoke that lies behind a cloud is hidden by it
  as the ground is (a far mushroom cloud stood in front of the cloud and haze that veiled the ground it stood on).
* **The bang when its sound gets to you:** the game's own bang, held back a second for every 340 metres. The mod makes
  no sound of its own (0.11.0: the bang it made from 0.8.0 to 0.10.0 is taken out).
* **Other mods' resources** count as the stock ones they are like, for what each is worth beside it (liquid hydrogen as
  fuel with a clear flame, liquid oxygen as oxidiser, argon as xenon, and so on): `PluginData/resources.cfg` lists all of
  the Community Resource Pack's. With RealBattery, a battery's charge counts for all it holds. (By Rjoande.)
* **Engines' flames and smoke,** with [Engine Flames](https://github.com/IshiakiZ/ksp-engine-flames) and
  [Rocket Smoke](https://github.com/IshiakiZ/ksp-rocket-smoke): Rocket Smoke 0.6.0 says each nozzle by what flows through it and the
  simulated air makes the smoke, the launch cloud and the trail; Engine Flames' flames are drawn by the particle engine.

## Install

Copy the `VolumetricExplosions` folder from the download into your KSP's `GameData`. To remove it, delete that folder.
(Windows' **Extract All** puts it in a folder named after the zip; since 0.14.2 it works from there too, but
`GameData/VolumetricExplosions` is its place.)

Fire and smoke worked out as moving air (`simulated_air`) runs on Windows with the game's Direct3D 11. On OpenGL (a Mac,
Linux, or a Windows game started with `-force-glcore`) and on any card that cannot run it, the mod makes its fire and
smoke as particles, as 0.12.0 did; that path is untried since 0.12.0 on OpenGL and Linux has never been run. `KSP.log`
says which as each flight starts, in a line beginning `[VolumetricExplosions]`.

This version's download carries the mod's own fast library for Windows. On a Mac and on Linux it does its heaviest sums
with its own code, slower; 0.9.0 is the last version made and tried on a Mac
([Installing](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/Installing)).

## Settings

In `GameData/VolumetricExplosions/PluginData/settings.cfg`: `simulated_air = false` for fire and smoke as particles
everywhere, and `simulated_air_quality` for how finely the air is worked out (`auto` as it comes, or `lowest`, `low`,
`medium`, `high`; 0.13.0, from the next flight); `quality` (0.2 light to 3 heavy), `size`, `smoke` (how
long it hangs), `wind`, `blasts_push = true` for blasts that push craft and break what they knock too hard (0.9.0; off as
it comes), `bdarmory = false` for BD Armory's own explosions and `armory = false` for the rest of its effects as it draws them (0.10.0), and `enabled = false` for the game's own explosions.
Since 0.10.0 they are on a page of Keystone's window too, where Keystone is installed (a change there is written into the
file), with the finer ones (among them how bright and how tall a fire's flames are, and how long engines' trails stay) in
its Advanced view. Where the simulated air runs, most of the older ones that set the smoke's look (`smoke`, `thick`,
`detail`, `volume` and others) act only on what the particle engine still makes.
[All of them](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/Settings), and which act on what.

## Good to know

* What it costs with the simulated air, on an NVIDIA RTX 4080 SUPER at 1280 x 720, in frames a second on average (with
  `simulated_air = false`, the particles, in brackets; 0.14.0): a Kerbal X's launch, its first 100 s, 43 at `high`, 78 at
  `medium`, 120 at `low` and 145 at `lowest` (115); the same rocket blown up on its pad 72, 139, 188 and 170 (74). At
  1920 x 1080 and 2560 x 1440 the air costs about as much as at 1280 x 720 (0.14.2: the launch at 34 to 36 at `high`, 62
  and 63 at `medium`, on a busier day). More on [what it costs](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/What-it-costs).
  A launch's first minute has short stutters, in the frames where the air's windows are made, merged or let go. Up to
  0.13.0 the first flight of a game could be slower than the next while the graphics driver made its own versions of the
  smoke's programs; from 0.14.0 they are made ahead of time.
  Below 30 frames a second the air falls behind the game's clock: at 20 its smoke moves at two thirds of the game's
  speed.
* The air's windows live in the graphics card's memory: about 210 MB each at `high`, 100 at `medium`, 32 at `low` and 15
  at `lowest`; a launch's first 100 s took up to 3.7 GB at `high` and 0.37 GB at `lowest` (measured on a 16 GB card, not
  on a small one). `auto` goes no finer than `medium` on a card with under 9,000 MB, or `low`
  under 5,000 MB.
* What the particles cost, where they make it (0.12.0's figures): a 4-tonne fuel fire filling half the view took the
  game from 79 frames a second to 56 at first and 70 to 75 once it was smoke (an Apple M5 Pro), and from 165 to 141 on
  an NVIDIA RTX 4080 SUPER, both at 1280 x 720. 0.12.0 on that card, among a dozen other mods: from 137 to 86 over the
  blast's first eight seconds and 79 over the next eight, where the build before these changes had 72 and 65. The space
  plane hangar coming down, seen whole from half a kilometre: from 63 frames a second to 50 to 53 for three seconds and
  55 to 59 after, where the game's own collapse kept 62 to 70.

## Works on

0.14.1: made and flown on the same PC and card; its download flown whole before release over the cost table's five
flights: the blast on the pad and the one at sea faster than 0.14.0's, the ground burst the same, the launch and the
missiles 12% slower (the missiles' already before anything was fired, the launch within its spread from one session
to the next).
0.14.0: made, flown and timed on the same PC and card as 0.13.0.
0.13.0: made and tried on Windows 11 with Direct3D 11, on one graphics card (an NVIDIA RTX 4080 SUPER at 1280 x 720),
not on a laptop or any other card; its levels' limits were set on that card made slower by drawing every pass several
times over. Its simulated air runs on Direct3D 11 only; on OpenGL (a Mac, Linux) everything is made as particles, untried
since 0.12.0.

Mac: tried up to 0.9.0. Windows 11 (Direct3D 11 and OpenGL): 0.8.0 tried (launches, crashes, the fire's mended light, the smoke standing at a fire); 0.9.0's fireball laid over two frames made and filmed there, its blasts that push tried there; 0.10.0's BD Armory explosions made and filmed there on OpenGL and Direct3D, its embers on OpenGL, its nuclear explosion on Direct3D; 0.11.0 and 0.12.0 made and filmed there on Direct3D. Its shaders' changes since 2026-10-26 have not been packed for OpenGL (a Mac, Linux), where 0.10.0 to 0.13.0 are untried. Linux: never run.

**More:** [the long description](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/The-long-description) (everything in full,
and what was tried on each system) and the rest of the [wiki](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki).

## Feedback

With Keystone 0.12.0 or later installed, its window has a **Send feedback** button (at the foot of the list of mods, and
**Feedback** on this mod's page there) that sends a bug, an idea or a question straight to the author's inbox, with the
mod's version and, if you leave it ticked, your setup. Or open an issue here.

## Licence

[CC BY 4.0](LICENSE): use it, change it and pass it on as you like, as long as you credit Ishiaki and link back here.
