# The light tables of BD Armory's trails

Volumetric Explosions draws BD Armory's missile, rocket and flare trails, and the soot of parts burning on a moving
craft, as tubes of smoke (`src/VolumetricExplosions/Fluid/Tubes.cs`, `trailprep.comp`, `trails.comp`). How a tube
scatters the sun's, the sky's and the ground's light is worked out once, by Monte Carlo, and read from two tables
shipped in the mod's `PluginData`:

- `src/VolumetricExplosions/Textures/tube_light.bin`: white smoke (single-scattering albedo 0.999).
- `src/VolumetricExplosions/Textures/tube_light_soot.bin`: soot (albedo 0.22, the same phase function).

The `.bin` files are ignored by git here (`*.bin`) and carried into the public repository by `tools/split/split.py`
(its `also` list). These two scripts make them again:

    pip install numpy numba
    python tools/tubes/tube_table.py build 2000000 0.999 15 out/tube_table.npz        # about 14 minutes
    python tools/tubes/tube_export.py out/tube_table.npz out/tube_light.bin
    python tools/tubes/tube_table.py build 2000000 0.22 15 out/tube_table_soot.npz    # about 3 minutes
    python tools/tubes/tube_export.py out/tube_table_soot.npz out/tube_light_soot.bin

Then copy the two `.bin` files into `src/VolumetricExplosions/Textures/`. `python tools/tubes/tube_table.py test` checks
how fine the grid of directions must be. The file layout ("TUB2") is described at the top of `tube_export.py`, and
`Tubes.cs` checks a table's grids against the shaders' before it uses one. Without the white table the trails go back
to the particle engine; without the soot table the soot trails, fire columns and dark puffs do; the log says which.
