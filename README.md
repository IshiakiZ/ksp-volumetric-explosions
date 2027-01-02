# Volumetric Explosions

Explosions with fire and smoke that are actually simulated on your graphics card.

<picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions.avif"><img alt="A rocket falling back on its launch pad" src="src/VolumetricExplosions/img/volumetric-explosions.webp"></picture>

**Download:** [0.15.5 (pre-release)](https://github.com/IshiakiZ/ksp-volumetric-explosions/releases/latest) · [SpaceDock](https://spacedock.info/mod/4669)

| Without my mods | With my mods |
| --- | --- |
| ![Without my mods](src/VolumetricExplosions/img/explosion-without.jpg) | ![With my mods](src/VolumetricExplosions/img/explosion-with.jpg) |

## What it does

* Fireballs turn into black smoke, and burning pieces fly out of them
* The smoke drifts in the wind, spreads along the ground and goes around buildings
* Liquid fuel, solid fuel and batteries all blow up differently
* You get splashes at sea, and craters and dirt flying up on land
* There are shock waves and burn marks, and fires that keep burning
* Big blasts can knock down the space center's buildings, and you can turn that off if you don't want it
* It works for BD Armory's shells, bombs, missiles and nukes too
* If you're far away, it takes longer for the bang to reach you

New in the 0.15 pre-releases:

* It's about 1.5 times faster on high
* When there's no air, you get a ball of gas and dust that flies apart
* There are new splashes, and engines blow spray off the water
* Smoke trails stay in one piece, and the trail from solid boosters is puffy like real smoke now

| At night | At sea | On the Mun |
| --- | --- | --- |
| <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-night.avif"><img alt="At night" src="src/VolumetricExplosions/img/volumetric-explosions-night.webp"></picture> | <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-sea.avif"><img alt="At sea" src="src/VolumetricExplosions/img/volumetric-explosions-sea.webp"></picture> | <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-mun.avif"><img alt="On the Mun" src="src/VolumetricExplosions/img/volumetric-explosions-mun.webp"></picture> |

| On the launch pad | On the pad at night | Falling back at night |
| --- | --- | --- |
| <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-pad.avif"><img alt="On the launch pad" src="src/VolumetricExplosions/img/volumetric-explosions-pad.webp"></picture> | <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-night-pad.avif"><img alt="On the pad at night" src="src/VolumetricExplosions/img/volumetric-explosions-night-pad.webp"></picture> | <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-night-fall.avif"><img alt="Falling back at night" src="src/VolumetricExplosions/img/volumetric-explosions-night-fall.webp"></picture> |

With BD Armory:

| A cruise missile | A nuke, four times as fast | A bomb at sea |
| --- | --- | --- |
| <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-missile.avif"><img alt="A cruise missile" src="src/VolumetricExplosions/img/volumetric-explosions-missile.webp"></picture> | <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-nuke.avif"><img alt="A nuke, four times as fast" src="src/VolumetricExplosions/img/volumetric-explosions-nuke.webp"></picture> | <picture><source type="image/avif" srcset="src/VolumetricExplosions/img/volumetric-explosions-bomb-sea.avif"><img alt="A bomb at sea" src="src/VolumetricExplosions/img/volumetric-explosions-bomb-sea.webp"></picture> |

*Filmed with the 0.15.0 pre-release and all eight of my mods on, with Scatterer, EVE and TUFX.*

Here's what they look like next to real ones:

![My mods on the left, real photos on the right](src/VolumetricExplosions/img/explosions-beside-the-real.jpg)

*My mods are on the left, and on the right are photos by NASA (Space Shuttle launches in 2007 and 2000, Antares in 2014) and the U.S. Navy (USS Jackson, 2016).*

And here they are moving: [a crash at sea next to the Navy's blast](src/VolumetricExplosions/img/sea-beside-uss-jackson.webp) · [a rocket falling back on its pad next to Antares](src/VolumetricExplosions/img/fall-back-beside-antares.webp)

## You need

* KSP 1.12.x
* Windows with DirectX 11 if you want the simulated smoke. On a Mac, Linux or OpenGL you get particles instead, and I haven't tried those lately
* You don't need any other mods, but [Keystone](https://github.com/IshiakiZ/ksp-keystone) adds a settings page, and [Rocket Smoke](https://github.com/IshiakiZ/ksp-rocket-smoke), [Engine Flames](https://github.com/IshiakiZ/ksp-engine-flames) and [Fragmentation](https://github.com/IshiakiZ/ksp-fragmentation) go really well with it

## Install

Put the `VolumetricExplosions` folder in `GameData`. If you want to remove the mod, just delete that folder.

## Speed

It's pretty heavy. On my RTX 4080 Super at 1080p, a Kerbal X launch with 0.14 ran at about 36 fps on high, 62 on medium and 80 on low, against 157 without the mods. It picks a level for your card, and you can change it.

In 0.15.0, a launch and a big blast use about 1.3 GB of graphics memory on high, 0.7 on medium and 0.2 on low. If your card's memory is almost full, new explosions use less of it so that the game doesn't crash.

## Settings

Press Alt+K if you have Keystone, or edit `GameData/VolumetricExplosions/PluginData/settings.cfg`. The wiki has a list of [all the settings](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki/Settings).

## Good to know

* I can only test on one PC (Windows 11 with an RTX 4080 Super), so tell me how it runs on yours.
* If you get under 30 fps, the smoke moves in slow motion.
* The first minute of a launch can stutter a little.
* Fuels from other mods are listed in `PluginData/resources.cfg`, and thanks to Rjoande for making that list.

## Feedback

Press **Feedback** on the mod's page in [Keystone](https://github.com/IshiakiZ/ksp-keystone), or [open an issue](https://github.com/IshiakiZ/ksp-volumetric-explosions/issues).

More in the [wiki](https://github.com/IshiakiZ/ksp-volumetric-explosions/wiki).

## License

[CC BY 4.0](LICENSE), so you can use it, change it and share it as long as you credit Ishiaki and link back here.
