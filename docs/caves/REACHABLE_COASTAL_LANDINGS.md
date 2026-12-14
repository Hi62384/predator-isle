# Reachable coastal cave landings

The focused actual-world validation at 5253fdd failed for seed 39636828, region (-4,8). It rejected all sampled access routes (873 forward slope envelope, 636 wet daylight, 239 unreachable dry bands). The other fixed actual-world region and synthetic fixture passed. This is an implementation checkpoint, not a verified repair of that seed.

The new last-resort search determines the entire reachable set of dry floor intervals before choosing the room's floor, intersects every terminal landing station at one common height, and selects a representable endpoint within the original chamber footprint, depth, roof and slope envelopes. It then runs the original fixed-endpoint solver and all existing final support, external access and daylight checks. No route is published without a connected interior reach. Existing successful search cohorts are unchanged. The added cohort is limited to 16 sites, 16 headings and five run lengths. Layout version is bumped to reject outdated cached layouts.

The existing native failure fixture is unchanged. Added regression cases exercise a reachable alternate landing, a flat landing, a too-low room interval and a submerged mouth. Actual Godot C# build, full native survey, generated cache rebuild/publication and rendered evidence remain required.
