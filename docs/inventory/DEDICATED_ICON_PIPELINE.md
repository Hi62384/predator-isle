# Dedicated inventory icon pipeline

The resource inventory has seven types: Wood, Stone, IronOre, Iron, Fiber, Rope and Leather.

Author original RGBA illustrations at 192×192 or 256×256 pixels, tightly framed with a transparent background, consistent three-quarter lighting and realistic material detail. Store the canonical files in `res://assets/inventory/icons/` using lowercase snake-case resource names (for example `iron_ore.png`). Do not use viewport captures of dropped item geometry.

The runtime icon resolver first looks for a dedicated file and loads it once through Godot's resource cache. During asset migration, the legacy viewport render remains as a fallback for icons without an authored file, so the UI never displays a missing-icon placeholder. After all seven icons are supplied and tested, remove that fallback.

All UI consumers should resolve icon textures through one cache. Validate recognizable silhouettes at 32 px and 48 px, alpha channel bleed, premultiplied-alpha fringes, aspect ratio, and texture import filtering. Avoid regenerating thumbnails per inventory refresh.
