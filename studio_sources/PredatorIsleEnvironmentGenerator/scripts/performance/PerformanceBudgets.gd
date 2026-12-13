extends RefCounted
## Project planning targets, not universal game-engine limits or destructive caps.
## Imported assets are measured but never silently decimated.
const MEDIUM_TRIANGLES = {"tree": 16000, "plant": 4000, "root_vine": 3000, "rock": 3000, "ore": 8000, "crystal": 4000, "cave": 8000, "fungus": 5000, "insect": 12000, "alien": 16000, "debris": 2000}
static func assess(definition: Dictionary, dna: Dictionary, triangles: int, surfaces: int) -> Dictionary:
	var family = str(definition.get("generator_family", ""))
	var target = int(MEDIUM_TRIANGLES.get(family, 16000))
	var quality = clampi(int(dna.get("quality", 1)), 0, 2)
	if quality == 0: target = maxi(500, target / 3)
	if quality == 2: target *= 2
	return {"triangle_target": target, "surface_target": 6, "triangles_over_target": triangles > target, "surfaces_over_target": surfaces > 6, "quality": quality, "scope": "Planning targets only; measure GPU cost in the actual game. Alpha overdraw, shadows, instances, texture memory and draw calls also matter."}
