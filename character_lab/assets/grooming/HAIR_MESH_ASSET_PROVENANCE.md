# Additional authored mesh hair provenance

`ponytail`, `braid`, and `coily` are compiled from the locally retained MakeHuman community system_assets `hair/ponytail01`, `hair/braid01`, and `hair/afro01`. Each source .mhclo explicitly records a CC0 release in September 2020, naming Data Collection AB, Joel Palmius and Jonas Hauquier. Corresponding source license headers are retained beside these assets. No MakeHuman GPL application code is included.

The project-authored prepare_authored.py parses OBJ geometry and barycentric fitting data; build_hair_edit_topology.py preserves UVs and adds midpoint sculpt samples. Existing Crop/Long topology IDs are byte-for-byte structurally unchanged. These assets contain authored/baked tonal highlights; they are not claimed to be neutral scanned albedo or full photorealism.

| Asset | Source asset | Source .mhclo SHA256 | Texture SHA256 |
|---|---|---|---|
| ponytail | ponytail01 | 97fc50b12bcb3b1c7b33edddd8d427a2604ffb06fe79b31132bf47f82d7afbac | dcb364300cac06ce8bef91b2f7c0970baf310898bbdd06b0c6b884ee9306eb97 |
| braid | braid01 | e350614dab32230c47d67e7747079b89859d36e62a890ca47890f068eca4f7a9 | 24c0d2a639f04704734c3e38af97d110777c1b203e5a10c66a5c89563643a018 |
| coily | afro01 | 9977bd4507e2dd1408504b7a39a6f585ffa2d3ba3aa40ad4bdc2844884bbebb5 | dc0db7dd8a13802f02303ca7e49844b219e09db134471b7061538a8af8f7c7fb |
