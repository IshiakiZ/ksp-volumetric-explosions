Explosions as a small simulation of fire, smoke and dust, drawn as a true volume and lit by the sun, the sky and the fire.

**0.14.3 is still a prerelease, and the main download:** fire and smoke worked out as moving air, the ground lit as the fire sends it, blasts bigger by the size setting, big parts broken into big pieces, and, new in 0.14.3, a new splash for a blast at sea, a land blast's earth thrown as clods, lighter rocket smoke that lies on the ground, and fewer stalls. It has run on few computers yet (one Windows PC with one graphics card here, and some players'), so it may still have bugs: please say what you see, good or bad, on [GitHub](https://github.com/IshiakiZ/ksp-volumetric-explosions/issues) or here.

![A rocket blown up on its pad as it lights: the fireball rising into black smoke, burning pieces flying out trailing smoke](https://raw.githubusercontent.com/IshiakiZ/ksp-volumetric-explosions/main/src/VolumetricExplosions/img/volumetric-explosions.gif)

![The same by night: the fireball lights the pad as it rolls up into dark smoke](https://raw.githubusercontent.com/IshiakiZ/ksp-volumetric-explosions/main/src/VolumetricExplosions/img/volumetric-explosions-fireball.gif)

![4.5 tonnes of TNT a metre under the sea: its water thrown up as a white column of jets that falls back as rain, a ring of foam spreading round it](https://raw.githubusercontent.com/IshiakiZ/ksp-volumetric-explosions/main/src/VolumetricExplosions/img/volumetric-explosions-sea.gif)

![Five of this mod's, each beside the photograph it was set against (NASA's, the U.S. Navy's and the Buster-Jangle Dog test's): a launch by day and by night, a rocket falling back on its pad, a blast under the sea and a nuclear cloud](https://raw.githubusercontent.com/IshiakiZ/ksp-volumetric-explosions/main/src/VolumetricExplosions/img/explosions-beside-the-real.jpg)

* **Fire and smoke worked out as moving air** (0.13.0): on Windows with Direct3D 11, a blast's fireball, cloud and fire, a rocket's smoke and launch cloud and the smoke of wrecks are a fluid worked out on the graphics card, as finely as the card can run (`auto` times it). Elsewhere they are particles, as before.
* **Blasts at sea thrown as drops** (0.14.0): a blast in or at the sea throws its water up as drops in the simulated air, as high as its charge throws them, and they fall back as rain round a ring of foam. Where the air's windows meet, a seam has a cloud's edge, not a straight line; the smoke's picture is drawn with programs made ahead of time, and every flight timed for 0.13.0 runs as fast or faster.
* **A new splash at sea** (0.14.3): a blast at sea's water is drawn as itself, every parcel of it as flakes, so its jets, crown and falling drops each show, white in the sun; nothing animated, all of it following the water's flight. The white water round it is fed by the blast's own falling water.
* **Lighter rocket smoke** (0.14.3): burning fuel's soot as measured, a kerosene trail pale until high up and white where it condenses, smoke lying on the ground where it is carried over lower land, and no green fire left on the pad.
* **The ground lit as the fire sends it** (0.14.1): the light a blast throws round it is measured from the fire as drawn, each way down by itself, so a pad under black smoke stays in its shadow and the ground no longer turns yellow by day.
* **What blew up decides the look:** fuel, solid propellant, a battery; and where: thin air, a vacuum, night.
* **Smoke that behaves like smoke:** it rises and rolls, drifts on the wind, lies on the ground and goes round buildings.
* **Shock fronts, pieces, burn marks,** shadows under the smoke, and fires that burn on where fuel was spilt.
* **Set beside the real thing:** launch clouds, crashes, fuel fires, the nuke and blasts at sea, each against photographs and film of real ones; blasts that bring the space centre's buildings down.
* **With BD Armory:** its shells, rockets, missiles and bombs go off as this mod's, each sized by its explosive; its fires, missile trails, gun smoke, flares and smoke screens are volumes too; and its nukes are a nuclear explosion, flash to mushroom cloud. A key flips between these and BD Armory's own.
* **The air** that [Rocket Smoke](https://spacedock.info/mod/4681/Rocket%20Smoke)'s smoke is made in; [Engine Flames](https://spacedock.info/mod/4680/Engine%20Flames)' flames are drawn by the particle engine.

For KSP 1.12.x. Needs no other mod.

**Works on:** Windows 11 (Direct3D 11): this version made and tried, on one graphics card (an NVIDIA RTX 4080 SUPER, at 1280 x 720 to 2560 x 1440: the simulated air costs about as much at each size), not on a laptop or any other card. Fire and smoke worked out as moving air (`simulated_air`) runs on Windows with the game's Direct3D 11. On OpenGL (a Mac, Linux, or a Windows game started with `-force-glcore`) and on any card that cannot run it, the mod makes its fire and smoke as particles, as 0.12.0 did; that path is untried since 0.12.0 on OpenGL and Linux has never been run.

More pictures, every setting and how it works: [on GitHub](https://github.com/IshiakiZ/ksp-volumetric-explosions).
