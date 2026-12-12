# Authored Long hair provenance

MakeHuman community system_assets `hair/long01`, locally available with this
project's downloaded asset corpus. The source .mhclo and .mhmat explicitly release
this asset under CC0 (September 2020); copyright holders listed are Data Collection
AB, Joel Palmius and Jonas Hauquier. See `long_SOURCE_LICENSE.mhclo` and the existing
MakeHuman asset provenance/CC0 license. No MakeHuman GPL application code is used.

`prepare_authored.py` compiles barycentric fitting references, UVs and topology.
Runtime fits the current morphed head, adjusts lower length and wave amplitude,
volume and alpha density. 4,108 triangles remain fixed at every distance, a low-cost
base mesh; the other procedural grooming and beard use the existing LOD system.
Unsupported procedural curl/part/frizz/zone settings are not exposed for Long.
The texture contains authored tonal highlights and is not a physically neutral
scanned albedo. This improves continuity, not a photorealism guarantee.
