# CODEX TASK — PREDATOR ISLE PROCEDURAL ITEM GENERATOR COMPLETE OVERHAUL

## OBJECTIVE

Completely overhaul the existing Godot 4 procedural item generator for Predator Isle.

The current system needs a major improvement in:

- Visual realism
- Procedural geometry quality
- Item variety
- Component construction
- Material selection
- Design parameters
- Attachment support
- Armor generation
- Firearm models
- Generated mesh quality
- Texturing and materials
- Overall usability

The goal is a **high-quality, realistic procedural equipment generator** capable of creating many different-looking items from a relatively small number of blueprints.

This is an IMPLEMENTATION task. Modify the actual existing Godot project, implement the systems, test them, and fix problems.

Do not stop after writing a plan.

---

# 1. INSPECT THE EXISTING PROJECT FIRST

Before changing anything:

1. Inspect the existing project structure.
2. Identify the existing item generators.
3. Identify the blueprint, component, material, and attachment systems.
4. Inspect the current 3D viewer and customization interface.
5. Identify existing models, Blender assets, and procedural mesh algorithms.
6. Identify the causes of unrealistic or primitive-looking item geometry.
7. Check current save/load and export functionality.
8. Determine which systems can be reused and which require replacement.

Preserve useful functionality.

Replace systems that fundamentally prevent the required quality or flexibility.

Avoid maintaining two competing item-generation architectures.

Migrate existing valid item definitions to the improved system where practical.

---

# 2. CORE DESIGN PHILOSOPHY

## Fewer blueprints, far more variation

Implement:

- **32 customizable equipment blueprint families**
- **48 firearm definitions**
- A shared material library
- A reusable component system
- A separate attachment system
- Specialized procedural geometry generators
- Premade Blender model support
- Complete matching armor-set generation

A blueprint should represent a FAMILY of related items.

Examples:

AXE:
- Hatchet
- Felling axe
- Splitting axe
- Broad axe
- Bearded axe
- Battle axe
- Double-bit axe

BLADE WEAPON:
- Small knife
- Dagger
- Machete
- Shortsword
- Longsword
- Greatsword
- Curved sword

TRADITIONAL BOW:
- Primitive self bow
- Longbow
- Flatbow
- Asymmetric bow
- Reflex bow
- Recurve bow

SHIELD:
- Buckler
- Round shield
- Kite shield
- Heater shield
- Tower shield

These must actually have different geometry.

Do not generate one generic object and merely stretch it to imitate every variation.

---

# 3. THREE SEPARATE CONCEPTS

Every item must distinguish:

## A. Components

Parts used to construct the item.

Examples:
- Axehead
- Axe handle
- Handle-to-head connection
- Sword blade
- Sword grip
- Bow limbs
- Bowstring
- Armor protective panels
- Backpack bag body
- Gun barrel
- Gun receiver

Components can be required or optional.

Optional components still form part of the item's constructed design.

## B. Design parameters

Properties that determine geometry and functionality.

Examples:
- Axehead width
- Axe handle length
- Sword blade curvature
- Bow recurve depth
- Armor plate coverage
- Backpack volume
- Gun barrel length
- Gun barrel outer radius

Parameters should create meaningful differences.

Do not expose redundant controls that produce nearly identical results.

## C. Attachments

Independent equipment attached to a completed item.

Examples:
- Scope
- Flashlight
- Sling
- Bow magazine
- Crossbow bolt magazine
- Backpack pouch
- Tool sheath
- Helmet-mounted light

Attachments must have separate definitions, compatible sockets, and removable state.

**Do not combine attachments and construction components into the same category.**

---

# 4. UNIVERSAL MATERIAL LIBRARY

Create a shared data-driven material database.

## Metals and alloys

Include these 15 distinct material types:

1. Copper
2. Bronze
3. Brass
4. Iron
5. Steel
6. Spring steel
7. Tool steel
8. Stainless steel
9. Aluminum alloy
10. Titanium alloy
11. Tungsten
12. Tungsten carbide
13. Lead
14. Gold
15. Nickel superalloy

These must have meaningfully different properties and appearances.

Do not add dozens of alloys with negligible differences.

## Wood and plants

- Softwood
- Hardwood
- Dense hardwood
- Flexible wood
- Bamboo

## Stone

- Granite
- Basalt
- Sandstone
- Limestone
- Slate
- Quartzite
- Flint
- Obsidian

## Biological solids

- Bone
- Horn
- Antler
- Chitin
- Hardened alien tissue

## Cordage

- Primitive plant cord
- Braided natural rope
- Sinew cord
- Insect silk rope
- Synthetic rope
- Steel cable
- Alien fiber cord

String, twine, cord, and rope should generally be dimensions/forms of these materials rather than separate material IDs.

## Flexible materials

- Leather
- Rawhide
- Cloth
- Canvas
- Wool/felt
- Waterproof fabric
- Aramid fabric
- Natural rubber
- Synthetic rubber
- Foam
- Alien membrane

## Manufactured solids

- Hard polymer
- Flexible polymer
- Fiberglass composite
- Carbon-fiber composite
- Fired clay
- Structural ceramic
- Protective ceramic
- Glass
- Tempered glass

## Special materials

- Plant fiber
- Resin/adhesive
- Electronics
- Battery modules
- Colored Erythra crystals
- Rainbow/Prismatic Crystal
- Alien fibers
- Alien biological materials

Maintain separate resource definitions for coal, sulfur, gold ore, iron ore, copper ore, titanium ore, quartz, salt, and other gathered resources.

These do not all need to be selectable structural materials.

## Material properties

Each applicable material needs:

- Density
- Hardness
- Toughness
- Strength
- Stiffness
- Flexibility
- Wear resistance
- Heat resistance
- Corrosion resistance
- Appearance
- Processing quality requirements

Use plausible relative properties, with gameplay balancing where necessary.

Do not make rare materials automatically superior.

## Broad compatibility

Allow unusual component-material combinations.

For example, a sword blade can be made from:

- Wood
- Bone
- Horn
- Chitin
- Any supported stone
- Any supported metal
- Glass
- Ceramic
- Rigid composite
- Hardened alien tissue

However, inappropriate materials must cause realistic drawbacks.

Examples:

- Gold blades are heavy and soft.
- Glass blades are brittle.
- Stone blades have fracture limitations.
- Wood blades lack metal-like cutting characteristics.
- Tungsten is extremely dense and can be unsuitable for long impact-loaded blades.

Separate:

1. Geometrically constructible
2. Structurally viable
3. Functional for the intended use

An experimental item may be renderable without being effective or practical.

---

# 5. MULTI-PASS ITEM GENERATION PIPELINE

Replace simplistic one-pass geometry generation with a structured system.

## PASS 0 — Blueprint and design plan

Create a structured design description containing:

- Blueprint
- Shape profile
- Components
- Materials
- Dimensions
- Design parameters
- Attachments
- Construction style
- Seed

Validate compatibility.

## PASS 1 — Primary shape

Generate the overall object silhouette.

Examples:

- Axe handle and head proportions
- Sword blade profile
- Bow overall curvature
- Backpack body volume
- Armor silhouette

The silhouette should already clearly represent the selected design.

## PASS 2 — Structural component generation

Create the item's actual components.

Each component must have appropriate geometry, material boundaries, mounting points, and construction logic.

## PASS 3 — Component assembly

Connect the components.

Requirements:

- No disconnected parts
- No floating components
- No visible accidental seams
- No impossible mounting positions
- No excessive mesh intersections
- No arbitrary primitive shapes glued together

Use believable joins and construction.

## PASS 4 — Secondary geometry

Generate appropriate geometric details.

Examples:

- Wood grain relief
- Metal bevels
- Tool edge profiles
- Fabric folds
- Quilted armor padding
- Stitching
- Leather panel edges
- Bow limb transitions
- Backpack seams and pockets
- Surface reinforcement
- Fasteners

Detail should correspond to the item and materials.

## PASS 5 — Material/texturing

Apply materials based on the actual component geometry.

Different components must retain distinct material identities.

Do not apply one generic texture to the entire assembled item.

## PASS 6 — Attachments

Instantiate compatible attachments at their sockets.

Attachments should maintain correct orientation, scale, and visual connection.

## PASS 7 — Optimization and validation

Generate appropriate collision, mesh quality, LOD information where useful, save data, and exportable assets.

---

# 6. VISUAL QUALITY — HIGHEST PRIORITY

The existing generator must produce significantly more realistic results.

Avoid:

- Cartoon-like proportions
- Plastic-looking metal
- Perfectly smooth primitive objects
- Generic spheres and cylinders
- Overly thick edges
- Random lumps
- Extremely uniform geometry
- Floating attachments
- Poor material transitions
- Stretched textures
- Obviously fake mechanical assemblies
- Excessive random surface noise
- Repeated objects with only scale changes

## Geometry quality

Use specialized algorithms.

For example:

### Blades
- Proper tapering
- Distinct spine and edge geometry
- Variable cross-sections
- Smooth silhouette transitions
- Shape-profile-specific geometry

### Handles
- Nonuniform cross-sections
- Controlled tapering
- Ergonomic curvature
- Appropriate material grain
- Realistic connection to the working head

### Bows
- Continuous curved limb geometry
- Different limb cross-sections
- Properly integrated grip/riser
- Visually coherent strings
- Distinct self-bow and recurve profiles

### Armor
- Full wearable construction
- Properly fitted body regions
- Realistic thickness
- Appropriate panel overlap
- Connected straps and fasteners
- Natural fabric folds and padding

### Backpacks
- Proper soft-container shape
- Realistic straps
- Attached pockets
- Volume-aware geometry
- Appropriate surface seams

### Mechanical equipment
- Premade detailed functional modules
- Proper mounting
- Realistic exterior proportions
- Clearly separated moving parts when animated

## Materials

Use believable physically based shading.

Metal:
- Appropriate metallic response
- Material-specific roughness
- Subtle surface imperfections
- Nonuniform wear

Wood:
- Directional grain
- Appropriate roughness
- End-grain differences
- Material-appropriate deformation

Fabric:
- Fiber-like detail
- Weave patterns
- Seams
- Natural folds

Leather:
- Surface grain
- Thickness
- Edge treatment
- Natural bending

Stone:
- Fracture texture
- Roughness variation
- Appropriate edge shapes

Glass:
- Transparency
- Correct surface highlights
- Appropriate thickness

Do not compensate for poor geometry with excessive normal-map noise.

## Lighting and viewer

Provide realistic studio lighting, good shadows, ambient illumination, and a neutral background.

Make items readable from all angles.

---

# 7. COMPLETE CRAFTABLE BLUEPRINT CATALOG

Implement all 32 families below.

Each must support its listed design variations, components, materials, parameters, and attachments.

Use the shared material pools defined earlier.

## 1. Blade Weapon

Variations:
Knife, dagger, machete, shortsword, longsword, curved sword, greatsword.

Components:
- Blade — any rigid solid
- Handle — wood, bone, horn, metal, polymer, composite
- Connection — metal, resin, cordage

Optional components:
- Guard
- Pommel
- Grip wrap

Parameters:
- Blade length, width, thickness
- Curvature
- Taper
- Edge count
- Point shape
- Cross-section profile
- Handle length
- Guard profile
- Balance

Attachments:
- Sheath
- Lanyard
- Carrying strap

## 2. Axe

Variations:
Hatchet, felling axe, splitting axe, broad axe, bearded axe, battle axe, double-bit axe.

Components:
- Head — any rigid solid
- Handle — wood, bamboo, metal, composite
- Connection — cordage, leather, resin, metal fitting

Optional components:
- Second blade
- Blunt rear face
- Reinforcement
- Grip wrap

Parameters:
- Handle length, thickness, curvature
- Head width, height, thickness
- Edge curvature
- Beard depth
- Wedge shape
- Rear-head configuration
- Balance

Attachments:
- Head cover
- Carrying loop

## 3. Pickaxe

Variations:
Short mining pick, long pickaxe, double pick, pick-chisel.

Components:
- Head — suitable rigid solids
- Handle — wood, bamboo, metal, composite
- Connection — cordage, metal fitting

Optional components:
- Second working end
- Chisel end
- Grip

Parameters:
- Handle length
- Head span
- Point profile
- Point count
- Head angle
- Balance

Attachments:
- Head cover
- Carrying loop

## 4. Hammer / Club

Variations:
Club, mallet, utility hammer, warhammer, mace.

Components:
- Shaft/body — any structural solid
- Striking head — any rigid solid, when separate
- Connection — cordage, resin, metal fitting

Optional components:
- Second face
- Flanges
- Counterweight
- Grip

Parameters:
- Shaft length
- Head dimensions
- Head shape
- Face shape
- Flange count
- Balance

Attachments:
- Carry loop
- Tool holder

## 5. Spear / Staff

Variations:
Staff, short spear, long spear, broad-headed spear, polearm.

Components:
- Shaft — wood, bamboo, bone, metal, composite
- Grip — leather, cloth, cordage, rubber

Optional components:
- Point or blade — any rigid solid
- End cap
- Reinforcement

Parameters:
- Shaft length
- Diameter
- Taper
- Curvature
- Head size/profile
- Point presence
- Balance

Attachments:
- Point cover
- Sling

## 6. Digging Tool

Variations:
Digging stick, hoe, shovel, scoop, spade.

Components:
- Head — any rigid solid
- Shaft — wood, bamboo, metal, composite
- Connection — cordage, resin, fittings
- Grip — wood, polymer, rubber

Optional components:
- Auxiliary grip
- Footrest
- Reinforced edge

Parameters:
- Shaft length
- Head width/length
- Head angle
- Concavity
- Head shape
- Grip profile

Attachments:
- Carry strap
- Head cover

## 7. Traditional Bow

Variations:
Primitive self bow, longbow, flatbow, asymmetric bow, reflex bow, recurve bow.

Components:
- Flexible limbs — flexible wood, bamboo, engineered composites
- String — compatible cordage
- Grip — wood, horn, leather, polymer

Optional components:
- Separate riser
- Limb reinforcement
- Reinforced tips
- Arrow rest

Parameters:
- Bow length
- Limb thickness/width
- Limb taper
- Limb curvature
- Reflex/recurve depth
- Asymmetry
- Grip position
- Draw class

Attachments:
- Sight
- Stabilizer
- Quiver
- Arrow-feed magazine

## 8. Compound Bow

Variations:
Compact compound, hunting compound, long compound.

Components:
- Riser — aluminum alloy, titanium alloy, composites
- Limbs — engineered composite
- Cam modules — premade
- String/cables — manufactured cordage
- Grip — rubber, polymer, wood

Optional components:
- Cam guards
- Alternative compatible limb arrangement
- Grip panels

Parameters:
- Riser profile
- Axle-to-axle size class
- Limb arrangement
- Cam module preset
- Draw class
- Let-off class
- Grip position

Attachments:
- Sight
- Stabilizer
- Quiver
- Arrow-feed magazine

## 9. Traditional Crossbow

Variations:
Primitive, historical, compact, heavy, repeating.

Components:
- Stock — wood, bamboo, metal, polymer, composite
- Limbs — flexible wood, bamboo, composite
- String — suitable cordage
- Release assembly — premade

Optional components:
- Foregrip
- Lever reload module
- Crank reload module
- Stock padding

Parameters:
- Stock length/profile
- Limb span
- Limb curvature
- Grip position
- Draw class
- Reload mechanism preset

Attachments:
- Sight
- Sling
- Bolt magazine

## 10. Compound Crossbow

Variations:
Compact, hunting, heavy, repeating compound.

Components:
- Chassis — metal, composite, polymer
- Limbs — engineered composite
- Cams/cables — premade
- Release assembly — premade
- Grip — rubber/polymer

Optional components:
- Foregrip
- Stock padding
- Lever/crank reload assembly

Parameters:
- Chassis length
- Limb span
- Cam preset
- Stock profile
- Draw class
- Reload mechanism
- Overall weight

Attachments:
- Optic
- Sling
- Bolt magazine
- Light

### Bow/crossbow magazine requirements

Support specialized projectile-feed attachments.

Parameters:
- Magazine capacity
- External dimensions
- Magazine position
- Mass
- Compatible feed module

For bows, capacity examples may range from 2–6 arrows.

For crossbows, capacity examples may range from 2–12 bolts.

These are gameplay design ranges, not engineering specifications.

Distinguish:
- Ordinary quiver
- Actual projectile-feed magazine

A crossbow's lever-action reload mechanism is an optional built-in assembly, not a magazine attachment.

Use compatible premade mechanical modules and animation.

## 11. Arrow / Bolt

Components:
- Shaft — wood, bamboo, metal, composite
- Tip — any rigid solid
- Fletching — feathers, fabric, polymer
- Nock — wood, bone, polymer

Optional components:
- Shaft reinforcement
- Wrapping

Parameters:
- Length
- Diameter
- Tip shape
- Shaft taper
- Fletching size/count
- Mass

Attachments:
- None required

## 12. Shield

Variations:
Buckler, round, oval, kite, heater, rectangular, tower.

Components:
- Shield body — any rigid solid
- Backing — wood, metal, composite
- Grip — wood, leather, metal
- Straps — cordage, leather, manufactured webbing

Optional components:
- Rim
- Boss
- Reinforcement
- Padding
- Viewing opening

Parameters:
- Shape profile
- Height/width
- Thickness
- Curvature
- Rim/boss dimensions
- Grip position
- Coverage

Attachments:
- Carry sling
- Compatible light
- Emblem

---

# 8. COMPLETE ARMOR SET GENERATOR

Armor is generated as a complete matching set.

Every armor set includes:

- Torso
- Arms
- Hands
- Legs
- Feet
- Head protection

Every piece must visually belong to the same equipment family.

Individual pieces may be isolated, exported, repaired, or equipped separately.

The main generation workflow must create the full outfit.

## 13. Cloth / Padded Armor

Components:
- Torso garment — cloth, canvas, leather
- Arm and leg coverings — cloth, canvas, leather
- Padding — wool, felt, cloth, foam
- Gloves — cloth, leather
- Boots — leather, rubber, cloth
- Head covering — cloth, leather
- Fasteners — cordage, leather, metal

Optional components:
- Quilting
- Reinforced joints
- Insulation
- Hood

Parameters:
- Fit
- Garment length
- Padding thickness
- Quilt pattern
- Quilt spacing
- Coverage
- Layer count
- Collar/hood shape

Attachments:
- Belt
- Pouches
- Cloak

Variations:
Light cloth outfit, quilted armor, heavy padded armor, insulated outfit.

## 14. Leather Armor

Components:
- Base garment — leather, cloth
- Torso/limb panels — leather, rawhide, chitin, bone
- Gloves — leather, cloth
- Boots — leather, rubber
- Head protection — leather, rawhide
- Straps/fittings — leather, cordage, metal

Optional components:
- Hardened panels
- Padding
- Shoulder guards
- Joint reinforcement

Parameters:
- Panel thickness
- Panel shapes
- Overlap
- Torso coverage
- Strap arrangement
- Shoulder profile
- Limb coverage

Attachments:
- Pouches
- Belt
- Sheath
- Cloak

Variations:
Light hunter outfit, reinforced leather, layered leather, long-coat armor.

## 15. Bone / Chitin Armor

Components:
- Underlayer — cloth, canvas, leather
- Protective plates — bone, horn, antler, chitin, hardened hive tissue
- Gloves/boots — leather, cloth, rigid reinforcement
- Helmet — bone, horn, chitin
- Padding — felt, fur, foam
- Bindings — sinew, cordage, leather

Optional components:
- Extra shell layers
- Shoulder projections
- Neck protection

Parameters:
- Plate size/count
- Plate curvature
- Overlap
- Symmetry
- Coverage
- Joint gaps
- Silhouette

Attachments:
- Belt
- Pouches
- Cloak
- Light

Variations:
Bone armor, insect-shell armor, mixed scavenger armor, alien shell armor.

## 16. Rigid Plated Armor

Components:
- Underlayer — cloth, leather
- Protective plates — any rigid solid
- Padding — felt, cloth, foam
- Gloves/boots — leather plus protective plates
- Helmet — suitable rigid solid
- Straps/fittings — leather, webbing, metal

Optional components:
- Neck guard
- Articulated segments
- Extra shoulder plates
- Reinforcement

Parameters:
- Plate shape
- Thickness
- Count
- Coverage
- Segmentation
- Articulation
- Joint clearance
- Shoulder width

Attachments:
- Removable plates
- Pouches
- Lights

Variations:
Wood plate, stone plate, bronze, iron, steel, titanium, heavy segmented armor.

## 17. Technical Protection Armor

Components:
- Full-body suit — technical fabric, leather, waterproof textile
- Protective layers — metal, ceramic, composite, rubber
- Lining — felt, cloth, foam
- Gloves/boots — leather, rubber, polymer
- Helmet/hood — polymer, composite, metal, fabric
- Seals — rubber
- Protective systems — premade manufactured modules

Optional components:
- Rigid plates
- Insulation
- Respiratory interface
- Buoyancy modules
- Protective shielding
- Wiring

Parameters:
- Suit configuration
- Coverage
- Thickness
- Sealing
- Insulation
- Mobility
- Joint construction
- Helmet design

Attachments:
- Respirator
- Headlamp
- Battery
- Radio
- Detector
- Crystal module

Variations:
Tactical armor, heavy manufactured armor, cave outfit, cold-weather protection, diving equipment, chemical/biological protection, radiation-specific protection, alien-contamination protection.

Use different required modules for different protective configurations.

Do not make every suit magically resistant to every hazard.

---

# 9. SURVIVAL AND EXPLORATION ITEMS

## 18. Rope / Cordage

Components:
- Fibers — plant, sinew, insect silk, synthetic, alien fiber, steel wire
- Core — optional compatible fibers
- Finished ends — cordage, leather, resin, fittings

Parameters:
- Length
- Diameter
- Strand count
- Twist/braid pattern
- Core thickness
- Flexibility

Attachments:
- End fittings
- Storage reel

Variations:
String, twine, primitive rope, braided rope, sinew cord, insect silk rope, synthetic rope, cable.

## 19. Backpack / Bag

Components:
- Bag body — cloth, canvas, leather, waterproof fabric
- Straps — leather, cordage, webbing
- Backing — cloth, foam, composite
- Closure — cordage, leather, fittings

Optional components:
- Frame
- Extra pockets
- Padding
- Hip belt

Parameters:
- Height/width/depth
- Volume
- Compartments
- Strap positions
- Frame profile
- Closure type

Attachments:
- Extra pouches
- Bedroll
- Water carrier
- Tool holders

Variations:
Pouch, satchel, small backpack, expedition backpack, framed cargo pack.

## 20. Storage Container

Components:
- Container body — wood, bamboo, leather, cloth, ceramic, glass, metal, polymer
- Bottom — compatible material
- Rim/support — wood, metal, polymer
- Connections — cordage, resin, fittings

Optional components:
- Lid
- Hinges
- Handles
- Dividers
- Reinforcement

Parameters:
- Shape
- Length/width/height
- Wall thickness
- Opening size
- Lid type
- Capacity

Attachments:
- Lock
- Carrying straps
- Label

Variations:
Basket, box, crate, chest, barrel, equipment case.

## 21. Water Container

Components:
- Vessel — leather, ceramic, glass, metal, polymer
- Neck/opening — compatible material
- Closure — wood, metal, polymer
- Seal — rubber, resin
- Strap — cordage, leather

Optional components:
- Insulation
- Protective casing
- Flexible bladder

Parameters:
- Capacity
- Height/diameter
- Shape
- Opening size
- Wall thickness
- Rigidity

Attachments:
- Filter
- Sling
- Drinking cup

Variations:
Waterskin, bottle, canteen, flask, jug, large water carrier.

## 22. Shelter

Components:
- Cover — cloth, canvas, leather, waterproof fabric
- Supports — wood, bamboo, metal, composite
- Guy lines — cordage
- Anchors — wood, stone, metal
- Connectors — fittings, cordage

Optional components:
- Floor
- Inner lining
- Insect mesh
- Extra supports

Parameters:
- Shelter profile
- Length/width/height
- Roof slope
- Support layout
- Entrance count
- Wall coverage

Attachments:
- Lantern
- Storage pouch
- Rain collector

Variations:
Lean-to, tarp, A-frame tent, ridge tent, dome-style tent, large field tent.

## 23. Bedroll

Components:
- Sleeping surface — cloth, leather, wool, fur, foam
- Outer covering — canvas, leather, waterproof fabric
- Insulation — felt, fur, foam
- Storage straps — cordage, leather

Optional components:
- Groundsheet
- Pillow
- Hood

Parameters:
- Length/width
- Thickness
- Insulation
- Enclosure coverage
- Packed size

Attachments:
- Carry bag
- Extra groundsheet

Variations:
Sleeping mat, fur bedroll, padded bedroll, sleeping bag.

## 24. Torch

Components:
- Handle — wood, bamboo, bone, metal
- Light-bearing head — approved premade module
- Retaining structure — metal, ceramic
- Covering — cloth, cordage

Optional components:
- Handguard
- Protective head cage

Parameters:
- Length
- Head size
- Grip size
- Light-output class
- Burn duration

Attachments:
- Carry loop
- Wall bracket

Variations:
Small hand torch, large hand torch, wall torch.

## 25. Powered Light

Components:
- Housing — metal, polymer, composite
- Emitter — electronics
- Lens — glass, clear polymer
- Power — battery, compatible crystal
- Controls — electronics

Optional components:
- Reflector
- Secondary emitter
- Heat management

Parameters:
- Housing profile
- Size
- Emitter count
- Lens size
- Beam angle
- Brightness
- Power capacity

Attachments:
- Head strap
- Tripod
- Wall mount
- External battery
- Sensor

Variations:
Flashlight, headlamp, lantern, floodlight, defensive light.

## 26. Cooking Vessel

Components:
- Vessel — ceramic, iron, steel, stainless steel, copper, bronze, aluminum, titanium
- Handle — wood, metal, suitable heat-resistant polymer
- Base/rim — matching material

Optional components:
- Lid
- Spout
- Second handle
- Hanging bail

Parameters:
- Vessel shape
- Diameter
- Depth
- Wall thickness
- Capacity
- Handle placement

Attachments:
- Pot hanger
- Detachable handle
- Carry case

Variations:
Bowl, pot, pan, kettle, large cooking vessel.

## 27. Fishing Rod

Components:
- Rod — flexible wood, bamboo, fiberglass, carbon composite
- Line — fine cordage
- Grip — wood, rubber, polymer
- Guides/hook — premade components

Optional components:
- Reel
- Extra rod sections

Parameters:
- Length
- Taper
- Flexibility
- Section count
- Line capacity
- Reel position

Attachments:
- Reel
- Float
- Lure
- Weights

Variations:
Primitive pole, short rod, long rod, manufactured rod.

## 28. Trap

Components:
- Frame — wood, bamboo, metal, polymer
- Enclosure — rope, woven fabric, mesh
- Entrance/closure — premade module
- Supports — wood, metal
- Bait holder — compatible material

Optional components:
- Protective cover
- Reinforcement
- Camouflage

Parameters:
- Trap type
- Dimensions
- Entrance size class
- Mesh spacing
- Capacity
- Camouflage

Attachments:
- Bait holder
- Alarm
- Marker

Variations:
Fish trap, cage trap, net trap, alarm trap.

## 29. Raft / Primitive Watercraft

Components:
- Buoyant supports — wood, bamboo, flotation modules
- Cross-members — wood, metal
- Deck — wood, bamboo, composite
- Connections — cordage, metal fittings

Optional components:
- Seats
- Outriggers
- Canopy
- Cargo platform

Parameters:
- Watercraft profile
- Length/width
- Float count
- Deck area
- Buoyancy
- Stability
- Cargo capacity

Attachments:
- Paddle
- Anchor
- Storage box
- Lantern

Variations:
Log raft, bamboo raft, platform raft, outrigger raft, simple primitive boat.

---

# 10. CONSTRUCTION AND TECHNOLOGY

## 30. Building Module

Components:
- Frame — wood, bamboo, stone, metal, composite
- Panels — wood, stone, ceramic, glass, metal, polymer
- Connectors — cordage, resin, metal fittings
- Supports — wood, stone, metal

Optional components:
- Insulation
- Waterproofing
- Reinforcement
- Window sections
- Hinges

Parameters:
- Profile
- Length/width/height
- Thickness
- Slope
- Openings
- Frame spacing
- Snap points

Attachments:
- Light
- Shelf
- Storage
- Alarm
- Cable

Variations:
Foundation, wall, floor, roof, ramp, stairs, fence, door, gate, platform, bridge section.

## 31. Crafting / Processing Station

Components:
- Work surface — wood, stone, metal, composite
- Frame — wood, bamboo, metal
- Functional module — premade or simple procedural module
- Connections — wood, metal

Optional components:
- Drawers
- Shelves
- Vise
- Heating assembly
- Protective housing

Parameters:
- Station profile
- Dimensions
- Work height
- Module count
- Storage
- Processing capacity

Attachments:
- Light
- Measuring tool
- Storage bin
- Compatible machinery module

Variations:
Workbench, woodworking bench, sewing bench, armor bench, forge, anvil station, processing bench.

## 32. Electronic / Crystal Device

Components:
- Housing — metal, hard polymer, composite, ceramic
- Functional module — premade electronics or crystal research module
- Power — battery, compatible crystal
- Controls/display — electronics
- Connectors — premade

Optional components:
- Additional sensor
- Reinforced casing
- Second power interface
- Protective enclosure

Parameters:
- Device function
- Dimensions
- Module slots
- Power capacity
- Output class
- Sensor configuration
- Display size

Attachments:
- Battery
- Antenna
- Sensor
- Mounting bracket
- Crystal insert

Variations:
Radio, motion alarm, mineral scanner, crystal detector, crystal beacon, portable research equipment.

---

# 11. COMPLETE FIREARM LIBRARY — 48 GUNS

Include every firearm below.

## Handmade firearms — 6 customizable definitions

1. Pipe Pistol
2. Scrap Revolver
3. Single-Shot Survival Rifle
4. Scrap Shotgun
5. Musket
6. Blunderbuss

These should use hybrid game-asset construction.

### Handmade firearm components

- Receiver/main body
- Barrel assembly
- Grip
- Stock where applicable
- Fore-end where applicable
- Fixed premade moving-parts assembly
- Sights
- Compatible exterior fittings

### Materials

- Barrel/receiver exterior: model-compatible metal
- Stock: wood, polymer, compatible composite
- Grip: wood, bone, horn, leather, rubber, polymer
- Fore-end: wood, polymer, metal
- Decorative fittings: appropriate metal

### Important design parameters

- **Barrel exterior length**
- **Barrel outer radius**
- Barrel exterior profile
- Overall size class
- Receiver exterior silhouette
- Stock length
- Stock shape
- Grip dimensions
- Grip angle
- Fore-end shape
- Finish
- Wear
- Fictional handling/reliability rating

### Attachments

- Compatible sights
- Sling
- Holster
- External light
- Compatible cosmetic accessories

Use approved fictional nonfunctional core assemblies.

Do not implement real-world firearm fabrication calculations, mechanical tolerances, or unrestricted functional mechanism generation.

## Manufactured pistols — 6

7. Glock 17
8. Glock 19
9. M1911
10. Beretta M9
11. Desert Eagle
12. FN Five-seveN

## Revolvers — 4

13. Smith & Wesson Model 686
14. Colt Python
15. Ruger Super Redhawk
16. Snub-Nose Revolver

## Shotguns — 8

17. Double-Barrel Shotgun
18. Remington 870
19. Mossberg 500
20. Benelli M4
36. AA-12
37. SPAS-12
38. Saiga-12
48. KS-23

## Hunting, battle and precision rifles — 10

21. Bolt-Action Hunting Rifle
22. Lee-Enfield
23. Winchester Lever-Action Rifle
24. Single-Shot Break-Action Rifle
25. M14
26. Dragunov SVD
27. AWM Sniper Rifle
35. Barrett M82
42. FN SCAR-H
46. M1 Garand

## SMGs / PDWs — 6

28. MP5
29. Uzi
30. MAC-10
39. FN P90
40. HK MP7
41. KRISS Vector

## Military rifles / machine guns — 8

31. AKM
32. M16A4
33. FAL
34. G36
43. HK416
44. M249 SAW
45. M60
47. Steyr AUG

### Manufactured firearm modeling requirements

These are mostly premade Blender models.

Use the existing imported models when available.

Each manufactured firearm should preserve recognizable proportions and mechanical design.

Separate applicable animation parts:

- Trigger
- Hammer
- Slide
- Cylinder
- Bolt
- Pump
- Charging handle
- Magazine
- Lever
- Break-action hinge
- Other externally moving parts required for animation

### Firearm customization

Support only model-compatible variants.

Examples:

- Exterior finish
- Grip material
- Stock/furniture finish
- Wear and condition
- Compatible optic
- Sling
- Light
- Bipod where supported
- Approved magazine configuration

**Barrel length and outer radius should be explicit parameters in firearm definitions.**

For manufactured guns, these must correspond to authored model variants, rather than arbitrary resizing of functional geometry.

If a model does not support a variant, disable that option.

Do not invent nonexistent premade models.

If a model is missing, register the definition and report the missing asset.

---

# 12. COMPLETE ATTACHMENT SYSTEM

Build a separate attachment registry.

Attachment definitions should include:

- Attachment ID
- Category
- Compatible sockets
- Compatible item types
- Size requirements
- Mass
- Material
- Visual model
- Functional modifiers
- Required mounting interface

Categories:

- Sights
- Optics
- Lights
- Slings
- Holsters
- Sheaths
- Quivers
- Bow arrow-feed magazines
- Crossbow bolt magazines
- Stabilizers
- Bipods
- Pouches
- Water-carrier mounts
- Bedroll mounts
- Battery packs
- Sensors
- Crystal modules
- Carrying straps
- Tool holders
- Approved protective accessories

Attachments must appear correctly positioned in the 3D model.

No floating accessories.

No universal attachment compatibility.

---

# 13. DESIGN PROFILE SYSTEM

Every blueprint must support multiple meaningful shape profiles.

Create a data-driven profile registry.

For example:

AXE profiles:
- Hatchet
- Felling
- Splitting
- Broad
- Bearded
- Battle
- Double-bit

Each profile defines:

- Initial component configuration
- Default proportions
- Shape-generation rules
- Available parameters
- Optional components
- Material restrictions where necessary
- Attachment sockets

A profile is not simply a finished mesh.

Players should be able to modify its parameters to create new variations.

## Shape interpolation

Where possible, allow smooth variation between compatible profiles.

For example:

Axe beard depth:
- 0 = no beard
- Intermediate = moderately bearded
- Maximum = strongly extended bearded profile

However, don't force incompatible designs into the same continuous shape interpolation.

Sometimes discrete profile changes are appropriate.

---

# 14. COMPLETE ARMOR VIEWER

Provide a realistic humanoid mannequin with configurable body proportions.

Support:

- Front/back/side inspection
- Free camera orbit
- Complete-set preview
- Isolate individual pieces
- Show protective coverage
- Material editing
- Component editing
- Attachment editing

The armor must fit the mannequin.

Avoid:

- Floating plates
- Detached shoulder protection
- Intersecting torso pieces
- Oversized toy-like gloves
- Boots that don't align with feet
- Severe joint clipping
- Unnatural fabric tubes

If procedural cloth generation is too expensive, use a combination of reusable garment templates, deformation, and procedural surface geometry.

---

# 15. USER INTERFACE OVERHAUL

Create a clean professional interface.

## Left panel — Blueprint browser

- Categories
- Search
- Blueprint list
- Design profiles
- Generation method indicators

## Center — 3D preview

- Orbit
- Pan
- Zoom
- Auto framing
- Neutral background
- Realistic lighting
- Shadows
- Textured mode
- Clay mode
- Wireframe mode
- Component isolation

## Right panel — Item editor

Use separate tabs:

### Components
Select each structural component and its material.

### Design
Modify relevant geometry parameters.

### Attachments
Add/remove compatible accessories.

### Materials
Adjust permitted material appearances.

### Stats
Display calculated properties.

## Important UI rules

Only show parameters relevant to the current item.

Avoid dozens of meaningless sliders.

Provide sensible minimum/maximum values.

Show units.

Update the preview when parameters change.

Use cached or asynchronous generation where appropriate.

Include:

- Randomize Seed
- Generate
- Save Configuration
- Load Configuration
- Export
- Reset
- Generate Variation

---

# 16. STAT CALCULATION

Derive statistics from component materials and geometry.

Examples:

Weapons:
- Weight
- Reach
- Balance
- Durability
- Handling

Armor:
- Coverage
- Weight
- Protection
- Mobility
- Insulation
- Durability

Backpacks:
- Capacity
- Mass
- Storage volume
- Durability

Tools:
- Weight
- Durability
- Material effectiveness
- Handling

Powered equipment:
- Energy capacity
- Power consumption
- Operating duration
- Equipment functionality

Rope:
- Length
- Mass
- Flexibility
- Rated strength where applicable

A physically larger part generally requires more material.

A change in material should visibly change the model and appropriately affect derived properties.

Don't provide arbitrary player-editable sliders for derived stats.

---

# 17. PERFORMANCE

This system will eventually be integrated into Predator Isle.

Use:

- Deterministic seeds
- Mesh caching
- Shared procedural geometry utilities
- Reusable materials
- Reusable Blender components
- Efficient meshes
- Sensible polygon budgets
- Optional LODs
- Background processing where safe

Don't regenerate unchanged components.

If an item has five components and the user modifies one handle parameter, avoid unnecessarily rebuilding unrelated expensive parts.

Keep the viewer responsive.

---

# 18. SAVE, LOAD AND EXPORT

Save the complete item configuration:

- Blueprint ID
- Shape profile
- Seed
- Components
- Component materials
- Geometry parameters
- Optional components
- Attachments
- Condition
- Generated statistics

Ensure reconstruction produces the same object.

Support exporting:

- Godot scenes
- Meshes
- Materials
- GLB where practical
- Component hierarchy
- Animation pivots where applicable

For armor, export the complete set and body-relative transforms.

For manufactured firearms, preserve premade moving-part hierarchies.

---

# 19. VISUAL QUALITY TESTING

This is essential.

Do not consider an item complete simply because a mesh was generated successfully.

For every procedural blueprint, generate representative examples using multiple profiles, materials, and parameter combinations.

Inspect the actual rendered models.

## Required visual test examples

Generate at least:

### Blade weapon
- Small knife
- Large curved sword
- Long straight sword
- Unusual stone blade

### Axe
- Hatchet
- Felling axe
- Bearded battle axe
- Double-bit axe

### Traditional bow
- Primitive bow
- Longbow
- Strongly curved recurve bow

### Compound bow
- Compact compound bow
- Larger compound bow

### Crossbow
- Traditional crossbow
- Repeating crossbow with magazine and lever module
- Compound crossbow

### Armor
- Complete padded set
- Complete leather set
- Complete bone/chitin set
- Complete metal-plated set
- Complete technical protective set

### Other equipment
- Small backpack
- Large expedition backpack
- Rope
- Shield
- Storage container
- Tent
- Raft

### Guns
- Every available premade model must be visually checked.
- Missing models must be listed explicitly.

## Inspect for

- Unrealistic proportions
- Primitive-looking models
- Cartoon-like geometry
- Incorrect surface normals
- Stretched textures
- Plastic-looking metal
- Detached components
- Incomplete armor
- Floating attachments
- Incorrect material boundaries
- Poor silhouettes
- Geometry intersections
- Unexpected missing components
- Broken variation profiles

Fix the problems rather than merely reporting them.

Save representative preview renders or screenshots for inspection.

---

# 20. AUTOMATED TESTING

Add tests covering:

- Blueprint registration
- All 32 item families
- All 48 firearm definitions
- Material compatibility
- Component generation
- Optional components
- Attachment compatibility
- Parameter validation
- Deterministic generation
- Save/load
- Mesh integrity
- Normal orientation
- Collision generation
- Performance
- Armor-set completeness
- Model availability reporting

Test unusual material combinations.

Test parameter extremes.

Test invalid component configurations.

Test repeatedly switching between different item types in the viewer.

The application must not crash or leave stale geometry behind.

---

# 21. QUALITY GATES

Do not mark a procedural item as completed if it only uses primitive placeholder geometry.

For each generator family, require:

1. Valid generated geometry.
2. Distinct silhouettes across supported profiles.
3. Properly assembled components.
4. Appropriate material assignments.
5. Visible effects from important parameters.
6. Compatible attachment placement.
7. Acceptable performance.
8. Representative visual testing.

For premade assets:

1. Definition registered.
2. Exact model assigned.
3. Imported model verified.
4. Moving parts/pivots verified where applicable.
5. Materials verified.
6. Model preview tested.

If a premade asset is missing, report it as missing rather than pretending it exists.

---

# 22. IMPLEMENTATION PRIORITIES

Work in this order:

## Priority 1 — Repair the foundations

- Inspect existing code.
- Establish the shared blueprint architecture.
- Separate components and attachments.
- Implement the material library.
- Improve procedural mesh utilities.
- Fix the 3D viewer.

## Priority 2 — High-variation procedural items

Implement and visually verify:

- Blade weapon
- Axe
- Pickaxe
- Hammer/club
- Spear/staff
- Shield

These should demonstrate convincing procedural hard-surface geometry.

## Priority 3 — Bows and crossbows

Implement:

- Traditional bow
- Compound bow
- Traditional crossbow
- Compound crossbow
- Arrow/bolt
- Magazine attachments
- Compatible reload modules

## Priority 4 — Armor

Implement all five complete armor families.

Make the full-body geometry and fit a major priority.

## Priority 5 — Survival equipment

Implement all 12 survival/exploration families.

## Priority 6 — Construction and technology

Implement the three building/technology families.

## Priority 7 — Firearm integration

Register all 48 weapons.

Improve handmade firearm visual generation.

Import and validate all available manufactured models.

Preserve animation-ready moving parts.

## Priority 8 — Final visual polish and testing

Generate representative models.

Inspect renders.

Fix visual defects.

Benchmark.

Verify save/load/export.

---

# 23. FINAL DELIVERABLES

The final deliverable must include:

1. Updated working Godot project.
2. Universal blueprint system.
3. Universal component system.
4. Separate attachment system.
5. Expanded material library.
6. All 32 item blueprint definitions.
7. All 48 firearm definitions.
8. Improved procedural geometry generators.
9. Complete armor-set generator.
10. Bow/crossbow mechanical visual-module support.
11. Realistic material system.
12. Interactive item editor.
13. Save/load and export.
14. Automated tests.
15. Representative render examples.
16. Missing-asset report.
17. Performance results.
18. Documentation.

At completion, report:

- What was implemented.
- Which blueprints genuinely generate finished geometry.
- Which use premade assets.
- Which premade assets are missing.
- Which tests passed or failed.
- Which visual issues remain.
- Any limitations requiring future work.

Do not claim complete implementation if important features are missing.

---

# FINAL INSTRUCTIONS

**The priority is realistic, high-quality generated items with meaningful customization.**

Do not focus only on registering lots of item names.

A procedurally generated axe must actually look like a well-made axe.

A procedurally generated battle axe must look different from a hatchet.

A curved bow must have genuinely curved limbs.

A compound bow must have convincing manufactured components.

A crossbow magazine must be visibly integrated with its compatible model.

A complete armor set must look like a cohesive wearable outfit.

A metal tool must look like metal, not plastic.

Every component must look properly connected.

Every major design parameter must produce a visible and meaningful difference.

Build upon the existing Godot project and overhaul its systems where necessary.

**Implement the code, generate real models, inspect the results, correct problems, and produce a stable application suitable for eventually integrating into Predator Isle.**