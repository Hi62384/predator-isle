# Sky and inventory visual reference overhaul

The approved design targets are realistic blue skies with a luminous sun,
three-dimensional-looking cumulus, cirrus, silver linings and cloud-shadow
light shafts, and a dark translucent three-panel survival inventory.

The inventory is still presentation-only. The equipment illustration is a
neutral stand-in for the future full-body player model. No example knife,
food, gear, simulated durability or survival values are inserted into live
storage. Unimplemented navigation, item filters, search and actions are
disabled rather than pretending to work. The three existing health,
stamina and armor display values and Tab/Esc/number/wheel rules are preserved.

The sky and inventory validation workflows capture the actual production
shader and controls (both 1280x720 and 1536x1024 inventory layouts) and
exercise the original movement/input regressions. Image quality and GPU
frame times still require visual review on real hardware.

The day/night graphics change is a separate ongoing branch. The new shader
include takes the solar direction and quality budget explicitly, to allow
reuse from that branch without modifying its celestial timeline or night
sky. If integrating the branches, retain its stars, moon, meteors and
dynamic sun uniforms, declare sky_cloud_shafts, replace its old cloud layer
and solar disk with the shared helper functions, and rerun both workflows.
