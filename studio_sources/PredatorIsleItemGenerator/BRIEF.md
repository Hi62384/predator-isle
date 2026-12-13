# PREDATOR ISLE — UNIVERSAL PROCEDURAL ITEM, WEAPON, ARMOR & EQUIPMENT GENERATOR

## PRIMARY OBJECTIVE

Create a complete standalone Godot 4 application that can procedurally generate, assemble, customize, texture, preview, save, and export the craftable equipment and items used in Predator Isle.

Predator Isle is a realistic multiplayer survival-horror game set on a planet containing ordinary wildlife, dangerous alien organisms, abandoned human technology, and unusual energy crystals.

The crafting system should allow players to construct equipment using resources gathered from the environment.

Rather than having separate items such as Stone Axe, Iron Axe, and Titanium Axe, there should be a universal Axe Blueprint that accepts compatible materials and adjustable construction parameters.

The resulting item's appearance and gameplay properties must reflect the selected materials, components, dimensions, and design.

The generator must be able to create everything from primitive survival equipment to manufactured technological devices and fictional crystal-powered equipment.

### Important design requirements

1. Simple items should support extensive procedural customization.
2. Handcrafted firearms should support controlled customization of their visible components and gameplay properties.
3. Manufactured firearms should generally retain recognizable premade designs.
4. Armor must be organized into complete matching equipment sets.
5. Every item must have appropriate components, materials, parameters, and optional attachments.
6. Procedural geometry must appear convincing and properly constructed.
7. Material properties must influence item appearance and calculated gameplay statistics.
8. Different designs must produce genuinely different 3D models.
9. The system must remain efficient enough for eventual integration into a multiplayer survival game.
10. The application must provide a complete interactive 3D item viewer and customization interface.

Build the actual working Godot project, not merely a system design.

---

# PART 1 — GENERATION METHODS

Implement three methods of item generation.

## Method A — Fully procedural

Generate the object's geometry from a blueprint and its construction parameters.

Examples:

- Axes
- Hatchets
- Pickaxes
- Spears
- Clubs
- Simple knives
- Swords
- Hammers
- Staffs
- Simple shields
- Cooking pots
- Basic structural supports

Use algorithms such as:

- Profile extrusion
- Curve-based mesh generation
- Cross-section lofting
- Surface deformation
- Noise
- Bevel generation
- Procedural wrapping
- Shape grammars
- Parametric geometry construction

Do not use a small number of finished models and pretend that selecting between them is procedural generation.

## Method B — Hybrid

Combine procedurally generated geometry with reusable Blender-made components.

Examples:

- Bows
- Crossbows
- Improvised firearms
- Armor sets
- Backpacks
- Clothing
- Shields with manufactured fittings
- Camping equipment
- Tents
- Boats
- Mechanical traps
- Modular furniture
- Building components

The procedural system determines dimensions, materials, arrangement, and compatible components.

The premade components provide distinctive geometry that is difficult or unnecessary to generate algorithmically.

## Method C — Premade

Load a fixed model or predefined assembly from Blender.

Examples:

- Manufactured firearms
- Electronic equipment
- Radios
- Medical devices
- Scientific scanners
- Military technology
- Industrial machinery
- Crystal research equipment

Premade objects may still support:

- Different finishes
- Material variations
- Wear and damage
- Cosmetic attachments
- Separate moving parts
- Approved interchangeable accessories
- Condition and durability

However, they must not be completely reconstructed procedurally unless a specific blueprint calls for that.

---

# PART 2 — UNIVERSAL BLUEPRINT SYSTEM

Every item must originate from a blueprint definition.

The blueprint describes what the object is and what is required to construct it.

Each blueprint must define:

- Unique blueprint ID
- Display name
- Item category
- Generation method
- Required components
- Optional components
- Compatible materials
- Adjustable parameters
- Attachment sockets
- Structural constraints
- Default dimensions
- Geometry-generation rules
- Material-generation rules
- Relevant gameplay statistics
- Supported animations or moving components
- Required crafting capabilities
- Allowed resource quantities
- Export and save information

## Component system

Each required component must have a defined purpose.

For example:

AXE BLUEPRINT

Required:
- Handle
- Axehead
- Connection

Optional:
- Grip covering
- Handle reinforcement
- Carrying loop
- Protective sheath

Each component must support material selection where appropriate.

An axe handle could use wood, bamboo, bone, metal, or another compatible material.

An axehead could use stone, suitable metals, or other materials supported by the blueprint.

The appearance should change accordingly.

## Component reuse

Do not create separate implementations for components that are fundamentally equivalent.

For example:

The same shaft generator should support:
- Axe handles
- Hammer handles
- Pickaxe handles
- Spear shafts
- Staffs
- Shovel shafts
- Fishing rod foundations where appropriate

The same cutting-blade generator should support:
- Knives
- Daggers
- Machetes
- Swords
- Other compatible blade-based items

The same fabric-panel system should support:
- Clothing
- Armor underlayers
- Bags
- Tents
- Protective covers

Use shared geometry-generation functions wherever possible.

---

# PART 3 — UNIVERSAL MATERIAL SYSTEM

Create a material library containing resources relevant to Predator Isle.

## Organic and natural materials

Include:

- Softwood
- Hardwood
- Bamboo
- Bone
- Horn
- Leather
- Hide
- Plant fiber
- Woven rope
- Cotton-like textile
- Heavy fabric
- Wool-like insulation
- Resin
- Rubber
- Chitin
- Fungal fiber
- Alien biological tissue

## Stone and mineral materials

Include:

- Stone
- Flint
- Chert
- Obsidian
- Granite
- Basalt
- Limestone
- Quartz
- Ceramic
- Glass

## Metals and manufactured materials

Include:

- Copper
- Bronze
- Iron
- Steel
- Stainless steel
- Aluminum
- Titanium alloy
- Nickel-containing alloy
- Manufactured polymer
- Synthetic composite
- Rubberized composite

Include suitable properties for more specialized manufactured materials where needed.

## Fictional crystal materials

Support:

- All established colored crystal types
- Rainbow/Prismatic Crystal
- Processed crystal components
- Crystal-containing manufactured materials

Do not hardcode arbitrary crystal powers.

Create configurable crystal definitions so their properties can be established and changed later.

## Material properties

Each material definition should include appropriate values for:

- Density
- Hardness
- Strength
- Toughness
- Elasticity
- Flexibility
- Wear resistance
- Heat resistance
- Corrosion resistance
- Insulation
- Water resistance
- Weight
- Appearance profile
- Availability
- Processing requirements

Not all properties apply to every material.

Use physically informed relative values where appropriate, but expose balancing multipliers for gameplay.

Different materials must have real tradeoffs.

Do not use a simplistic rule where rarer materials are always superior.

## Visual materials

Each material must have suitable appearance information:

- Base colors
- Roughness
- Metallic response
- Normal detail
- Surface grain
- Wear patterns
- Edge damage
- Dirt accumulation
- Material-specific variations

Wood should have directional grain.

Bamboo should have its characteristic segmented structure.

Stone should have irregular fracture patterns.

Metal should have appropriate highlights and surface finishes.

Leather should display subtle surface grain and folds.

Fabric should have woven or fibrous detail.

Materials must remain coherent when applied to procedurally generated geometry.

---

# PART 4 — PROCEDURAL GEOMETRY FOUNDATION

Create reusable procedural modeling algorithms.

## 4.1 Curved shafts and handles

Support:

- Adjustable length
- Adjustable thickness
- Tapering
- Curvature
- Nonuniform cross-sections
- Organic irregularity
- Material-specific profiles
- Grip areas
- Attachment regions

Use generated curves and cross-section lofting.

Avoid uniformly cylindrical handles unless the selected design specifically requires that shape.

## 4.2 Blade and tool-head profiles

Support:

- Variable length
- Variable width
- Thickness profiles
- Controlled curvature
- Edge geometry
- Rounded or angular transitions
- Bevels
- Material-appropriate surface irregularity

Different blueprints should provide different allowable shape families.

Do not allow arbitrary geometry changes that make the item visually nonsensical.

## 4.3 Flexible material geometry

Create procedural systems for:

- Rope
- Straps
- Wrapping
- Fabric panels
- Leather panels
- Membranes
- Flexible cords
- Soft containers

Support material-specific thickness and appearance.

## 4.4 Connections and fittings

Connections should be visually credible.

A handle must appear properly connected to a toolhead.

Armor panels must connect to their carrier.

Backpack straps must connect to the bag body.

A tent's covering must connect to its support structure.

Do not simply overlap meshes without considering how the finished object is constructed.

## 4.5 Surface finishing

Apply procedural wear appropriately:

- Scratches
- Dents
- Chipped edges
- Surface discoloration
- Rust
- Dirt
- Fraying
- Cracks
- Weathering
- Burn marks
- Material deterioration

Damage must be related to the material and item type.

Avoid applying random noise uniformly across the entire object.

---

# PART 5 — MELEE WEAPON BLUEPRINTS

Implement all the following.

| Blueprint | Required components | Important parameters |
|---|---|---|
| Knife | Blade, handle, connection | Blade length, width, profile, grip size |
| Dagger | Blade, grip, connection | Length, symmetry, width, grip size |
| Machete | Long blade, grip | Blade length, curvature, width, mass |
| Sword | Blade, grip, connection | Length, blade profile, balance |
| Axe | Handle, head, connection | Length, head size, profile |
| Hatchet | Short handle, compact head | Handle size, head dimensions |
| Club | Main striking body | Length, thickness, overall mass |
| Mace | Shaft, striking head | Length, head dimensions |
| Hammer weapon | Handle, striking head | Handle size, head shape, mass |
| Spear | Shaft, point, connection | Shaft length, point profile |
| Staff | Long shaft | Length, thickness, curvature |
| Improvised melee weapon | Base object, compatible additions | Size, mass, balance |

Support optional:

- Grip coverings
- Lanyards
- Handguards
- Pommel pieces
- Carrying straps
- Sheaths
- Compatible reinforcement
- Decorative material finishes

Use one shared underlying geometry system wherever possible.

---

# PART 6 — HARVESTING AND UTILITY TOOLS

Implement:

- Pickaxe
- Mining hammer
- Shovel
- Hoe
- Sickle
- Scythe
- Hand saw
- Chisel
- Woodworking plane
- Wrench
- Pliers
- Portable drill
- Multi-tool
- Harvesting basket
- Ore collection container
- Excavation brush

For each blueprint, define:

- Required components
- Compatible materials
- Adjustable dimensions
- Optional accessories
- Visual geometry rules
- Relevant gameplay properties
- Repairable components

Tools should have task-specific properties.

Examples:

- Mining effectiveness
- Chopping effectiveness
- Harvesting efficiency
- Durability
- Weight
- Handling
- Wear resistance

A heavier tool should not automatically be better.

Equipment should have appropriate tradeoffs.

---

# PART 7 — HANDCRAFTED FIREARMS

This section is important.

Some handmade and improvised firearms should support greater customization than ordinary manufactured firearms.

However, preserve the distinction between game abstractions and real-world firearm engineering.

Implement visual customization and fictional gameplay-stat modeling, not real-world construction instructions, mechanical tolerances, pressure calculations, or operational modification procedures.

## 7.1 Customizable handmade firearm blueprints

Include:

- Pipe Pistol
- Scrap Revolver
- Single-Shot Survival Rifle
- Scrap Shotgun
- Musket
- Blunderbuss

These should use hybrid procedural generation.

## 7.2 Customizable visual components

Depending on the blueprint, support:

- Main body/housing
- Grip
- Stock
- Fore-end
- External barrel housing
- Protective coverings
- Exterior fittings
- Sight assemblies
- Carrying strap
- Decorative reinforcement
- Surface finish

Each component should have appropriate visual variation.

For example:

A handmade survival firearm could have:
- A rough wooden stock
- A short or long external barrel appearance
- Crude-looking metal surfaces
- Different grip shapes
- Visible wrapping
- Scratched or weathered materials

But these should remain fictional game-asset variations based on approved blueprint configurations.

## 7.3 Player-adjustable parameters

Support:

- Overall size class
- Exterior barrel length appearance
- Grip length
- Grip thickness
- Stock size
- Stock shape
- Visual material selection
- Surface wear
- Finish
- Balance category
- Handling category
- Reliability rating
- Durability rating

These are gameplay properties.

Do not attempt detailed real-world firearm engineering calculations.

Gameplay statistics can be derived from predefined item-design curves and balancing data.

## 7.4 Visual construction quality

Improvised firearms must look handmade.

Use:

- Irregular but plausible exterior surfaces
- Scratches
- Surface wear
- Rough finishes
- Inconsistent noncritical exterior shapes
- Visible construction materials
- Slightly imperfect cosmetic alignment

Avoid exaggerated cartoon scrap designs.

Do not generate firearm components that intersect or appear disconnected.

## 7.5 Separate animated components

Where appropriate, premade component hierarchies may contain independently animated:

- Triggers
- Hammers
- Slides
- Cylinders
- Bolts
- Pumps
- Charging handles
- Magazines
- Hinges

These are visual animation components.

They are not unrestricted mechanical construction modules.

Keep pivots and transforms consistent for Godot animation.

---

# PART 8 — MANUFACTURED FIREARMS

Manufactured firearms should generally use premade Blender models.

Include the following fixed-model definitions:

### Pistols
- Glock 17
- Glock 19
- M1911
- Beretta M9
- Desert Eagle
- FN Five-seveN

### Revolvers
- Smith & Wesson Model 686
- Colt Python
- Ruger Super Redhawk
- Snub-Nose Revolver

### Shotguns
- Double-Barrel Shotgun
- Sawed-Off Double Barrel
- Remington 870
- Mossberg 500
- Benelli M4

### Rifles
- Bolt-Action Hunting Rifle
- Lee-Enfield
- Winchester Lever-Action Rifle
- Single-Shot Break-Action Rifle
- M14
- Dragunov SVD
- AWM Sniper Rifle

### Submachine guns
- MP5
- Uzi
- MAC-10

### Military rifles
- AKM
- M16A4
- FAL
- G36

For manufactured firearms:

- Load the assigned model.
- Preserve its primary geometry.
- Allow compatible cosmetic changes.
- Allow condition and wear variations.
- Support approved accessories where applicable.
- Support reload and movement animation pivots.

Do not procedurally reconstruct manufactured firearm mechanisms.

If a premade model is missing, show it as missing in the asset browser instead of creating a misleading placeholder.

---

# PART 9 — ARMOR MUST BE GENERATED AS COMPLETE MATCHING SETS

This is a critical design requirement.

Do not treat armor as unrelated plates randomly attached to the character.

Armor must be constructed as coherent equipment sets.

For example:

PADDED ARMOR SET

Includes:
- Padded torso garment
- Matching padded arm protection
- Matching padded leg protection
- Matching gloves or hand coverings
- Matching footwear
- Optional matching head protection

The torso itself must also be a complete, properly fitted armor assembly.

A padded torso must not consist of a single floating chest pad.

It needs the full compatible torso construction, including its front, back, sides, securing system, underlying garment, and appropriate transitions.

The set should share:

- Material palette
- Construction method
- Visual design
- Padding/plate style
- Fastening style
- Technology level

Armor pieces may have individual damage and condition data, but they must belong to a coordinated set blueprint.

The generator should produce the entire set together.

## 9.1 Required armor sets

Implement the following complete armor families.

### Set 1 — Cloth / fiber armor

Components:
- Torso garment
- Arm covering
- Leg covering
- Hand covering
- Footwear
- Optional hood

Parameters:
- Fabric thickness
- Coverage
- Fit
- Layer count
- Material
- Insulation

### Set 2 — Padded armor

Components:
- Full padded torso assembly
- Padded arm protection
- Padded leg protection
- Padded gloves
- Padded boots
- Optional padded hood/helmet

Parameters:
- Padding thickness
- Padding distribution
- Fabric composition
- Coverage
- Bulk
- Fit
- Weight

### Set 3 — Leather armor

Components:
- Leather torso armor
- Arm guards
- Leg guards
- Gloves
- Boots
- Optional leather head protection

Parameters:
- Leather thickness
- Panel coverage
- Strap placement
- Flexibility
- Fit
- Reinforcement

### Set 4 — Bone / chitin armor

Components:
- Base garment
- Bone/chitin torso plates
- Shoulder guards
- Arm guards
- Leg guards
- Hand protection
- Foot protection
- Matching helmet

Parameters:
- Plate size
- Plate shape
- Plate coverage
- Overlap
- Underlayer thickness
- Weight
- Flexibility

### Set 5 — Metal-plated armor

Components:
- Protective underlayer
- Torso plates
- Back protection
- Shoulder plates
- Arm plates
- Leg plates
- Gauntlets
- Boots
- Helmet

Parameters:
- Material
- Plate thickness
- Coverage
- Segment count
- Weight
- Joint clearance
- Fit

### Set 6 — Lightweight manufactured armor

Components:
- Fabric carrier
- Flexible protective layers
- Compatible rigid protective inserts
- Arm/leg protection
- Gloves
- Boots
- Helmet

Parameters:
- Protection coverage
- Material class
- Weight
- Carrier size
- Flexibility
- Equipment capacity

### Set 7 — Heavy manufactured armor

Components:
- Reinforced body carrier
- Multiple protective assemblies
- Heavy torso armor
- Arm armor
- Leg armor
- Gauntlets
- Protective boots
- Helmet
- Optional faceguard

Parameters:
- Protection coverage
- Weight
- Mobility
- Panel layout
- Reinforcement
- Equipment capacity

### Set 8 — Cold-weather protective set

Components:
- Insulated torso clothing
- Insulated trousers
- Gloves
- Boots
- Head covering
- Outer weather protection

Parameters:
- Insulation
- Breathability
- Water resistance
- Weight
- Fit

### Set 9 — Chemical/contamination protective set

Components:
- Protective torso garment
- Matching protective limbs
- Gloves
- Boots
- Hood
- Compatible respirator/face protection
- Appropriate seals

Parameters:
- Coverage
- Seal integrity
- Compatible filtration
- Mobility
- Weight

### Set 10 — Radiation protection set

Components:
- Protective clothing
- Relevant shielding components
- Head protection
- Gloves
- Boots
- Monitoring device

Parameters:
- Coverage
- Shielding configuration
- Weight
- Mobility

Protection must depend on the nature of exposure. Do not treat the set as universal radiation immunity.

### Set 11 — Cave exploration set

Components:
- Durable torso outfit
- Reinforced limbs
- Gloves
- Boots
- Helmet
- Mounting points for exploration equipment

Parameters:
- Abrasion protection
- Insulation
- Mobility
- Equipment capacity

### Set 12 — Diving set

Components:
- Diving garment
- Hand/foot coverings
- Compatible breathing-equipment mount
- Buoyancy-equipment interface
- Face protection

Parameters:
- Fit
- Thermal insulation
- Buoyancy
- Equipment compatibility

### Set 13 — Crystal-field protection set

Components:
- Specialized torso protection
- Compatible limb protection
- Helmet
- Gloves
- Boots
- Crystal-compatible technology modules

Parameters:
- Fictional crystal-field resistance
- Energy capacity
- Weight
- Coverage

### Set 14 — Alien contamination protection set

Components:
- Sealed protective torso
- Sealed arm and leg components
- Gloves
- Boots
- Head/face protection
- Environmental monitoring system

Parameters:
- Seal integrity
- Biological exposure protection
- Coverage
- Filtration
- Durability
- Weight

## 9.2 Armor geometry generation

Use a shared humanoid body reference mesh or mannequin.

Armor must conform to this body.

For each armor set:

1. Generate or load the body reference.
2. Establish armor coverage regions.
3. Generate the underlayer.
4. Generate protective layers.
5. Generate straps and fasteners.
6. Generate joint transitions.
7. Generate compatible head/hand/foot protection.
8. Apply consistent materials.
9. Validate that armor components do not clip through the body or each other.
10. Display the completed set.

Do not create armor as rigid plates floating around a mannequin.

The result should look like actual wearable equipment.

## 9.3 Armor customization

Allow:

- Material selection
- Set size
- Coverage
- Layer thickness
- Panel distribution
- Padding
- Weight
- Color
- Weathering
- Optional compatible modules

Maintain visual cohesion throughout the set.

## 9.4 Armor preview

Display the armor on a humanoid mannequin.

Allow:

- Full-set view
- Front view
- Back view
- Side view
- Individual-piece isolation
- Wireframe
- Material inspection
- Coverage visualization

Provide simple mannequin pose options to inspect joint clearance.

## 9.5 Set assembly validation

A set should only be marked complete when its required pieces and their internal assemblies are present.

Partial sets may be previewed during editing, but must be clearly identified as incomplete.

Individual pieces can be saved and potentially equipped separately later, but the generator's primary creation workflow must produce a complete matching set.

---

# PART 10 — SHIELDS AND PROTECTIVE EQUIPMENT

Include:

- Buckler
- Round shield
- Rectangular shield
- Heavy protective shield

Components:

- Shield body
- Handle or grip
- Retention system
- Optional reinforcement
- Optional covering

Parameters:

- Height
- Width
- Thickness
- Weight
- Material
- Coverage
- Curvature

Attachments:

- Grip wraps
- Carrying straps
- Additional protective panels
- Light mounts where compatible

---

# PART 11 — BACKPACKS AND STORAGE EQUIPMENT

Implement:

- Small pouch
- Tool belt
- Satchel
- Small backpack
- Expedition backpack
- Heavy cargo pack
- Medical bag
- Quiver
- Weapon sheath
- Holster
- Waterskin
- Canteen
- Water carrier
- Storage case
- Resource basket
- Ore container

## Components

Use combinations of:

- Main storage body
- Internal compartments
- Straps
- Frames
- Lids
- Fasteners
- Carry handles
- Mounting points

## Parameters

Support:

- Volume
- Size
- Shape
- Strap arrangement
- Material
- Weight
- Reinforcement
- Number of compartments
- Exterior storage capacity

## Attachments

Examples:

- Additional pouches
- Bottle holders
- Bedroll straps
- Tool holders
- Rope mounts
- Flashlight holders
- Waterproof covers
- Cargo extensions

The 3D model must visibly change when attachments are added.

---

# PART 12 — SURVIVAL EQUIPMENT

Implement:

- Torch
- Lantern
- Fire-starting kit
- Cooking pot
- Frying pan
- Kettle
- Portable stove
- Cooking stand
- Drying rack
- Sleeping mat
- Bedroll
- Tent
- Tarp shelter
- Hammock
- Water collector
- Waterskin
- Canteen
- Filter bottle
- Water purifier
- Food container
- Preservation container
- Food preparation kit

Simple objects should be procedural or hybrid.

Manufactured devices should be premade.

Support appropriate dimensions, capacity, materials, and attachments.

---

# PART 13 — MEDICAL EQUIPMENT

Implement:

- Bandage
- Wound dressing
- Splint
- First-aid kit
- Medical pouch
- Herbal poultice item
- Prepared antiseptic dressing
- Insect repellent container
- Advanced medical device

Use appropriate fixed or hybrid assets.

These items do not need unrestricted procedural geometry.

Support inventory stackability and appropriate quantity/condition metadata.

---

# PART 14 — HUNTING, FISHING, AND TRAPPING

Implement:

- Bow
- Crossbow
- Slingshot
- Hand sling
- Throwing spear
- Fishing rod
- Fishing net
- Fishing spear
- Harpoon
- Fish trap
- Hunting net
- Small-animal cage trap
- Snare
- Bait container
- Tripwire alarm
- Defensive barrier trap

Support compatible components, visual variation, and gameplay metadata.

Do not implement detailed real-world trap-construction instructions; provide game-level assembly definitions and representations.

---

# PART 15 — EXPLORATION AND TRANSPORTATION

Implement:

- Rope
- Rope ladder
- Climbing harness
- Climbing anchor kit
- Grappling device
- Climbing footwear
- Portable ladder
- Portable winch
- Cave marker
- Surveying tool
- Flotation vest
- Swimming fins
- Dive mask
- Breathing equipment
- Raft
- Canoe
- Rowboat
- Small sailboat
- Oar
- Paddle
- Handcart
- Sled
- Snowshoes
- Portable stretcher

Use procedural geometry for simple constructions.

Use hybrid assemblies for boats, carts, ladders, and flexible equipment.

Use premade components for complex mechanical devices.

---

# PART 16 — ELECTRONICS AND LIGHTING

Implement:

- Flashlight
- Headlamp
- Lantern
- Portable floodlight
- Light stake
- Area light beacon
- Cave light marker
- Battery pack
- Power distribution box
- Portable generator
- Solar power unit
- Cable assembly
- Radio
- Portable receiver
- Motion alarm
- Surveillance camera
- Air-quality monitor
- Radiation detector
- Field research scanner
- Navigation device

These should generally be premade or hybrid objects.

Allow compatible batteries, accessories, housings, and visual finishes.

Do not attempt to procedurally generate complex electronic circuitry.

---

# PART 17 — ALIEN COUNTERMEASURES AND CRYSTAL TECHNOLOGY

Include:

- High-intensity defensive lamp
- Portable light barrier
- Automated defensive spotlight
- Protective light perimeter modules
- Hive activity detector
- Alien contamination detector
- Portable biological containment unit
- Crystal housing
- Crystal power cell
- Crystal-powered lamp
- Crystal detector
- Resonance scanner
- Crystal containment case
- Crystal extraction tool
- Crystal research apparatus
- Crystal field stabilizer
- Crystal-assisted protective module
- Portable crystal beacon
- Prismatic research device

These should use premade manufactured components combined with configurable fictional crystal modules.

Support:

- Crystal type
- Power requirements
- Compatible module slots
- Visual effects
- Equipment size
- Technology level
- Energy capacity
- Operating mode
- Condition

Do not invent permanent canon properties for the crystals.

Make their effects configurable through material and equipment definitions.

---

# PART 18 — BUILDING COMPONENTS

Include:

- Foundation
- Floor
- Wall
- Roof
- Door
- Window
- Stairs
- Ramp
- Pillar
- Post
- Fence
- Gate
- Barricade
- Bridge module
- Dock module
- Storage shelf
- Storage chest
- Planter
- Crop bed
- Watchtower module

Use structural component generation.

Allow materials, dimensions, reinforcement, and optional functional attachments.

Building pieces must connect using compatible dimensions and attachment interfaces.

Do not generate huge finished structures where modular construction is more appropriate.

---

# PART 19 — CRAFTING AND PROCESSING STATIONS

Include:

- Basic workbench
- Woodworking bench
- Stoneworking station
- Forge
- Anvil station
- Metalworking bench
- Sewing station
- Leatherworking station
- Armor assembly bench
- Cooking station
- Food preservation station
- Water purification station
- Chemistry laboratory
- Electronics bench
- Crystal research station
- Medical station
- Salvage station
- Resource processing station

Use premade or hybrid geometry.

Each station should expose a crafting-capability profile.

For example, a basic workbench can support simple assembly, while an advanced manufacturing station supports more precise manufactured components.

Do not base the entire system on arbitrary crafting tiers alone.

---

# PART 20 — CONSUMABLES AND AMMUNITION

Implement standardized definitions for:

- Cooked meat
- Cooked fish
- Prepared vegetable meals
- Mixed stew
- Roasted vegetables
- Preserved food
- Dried meat
- Dried fish
- Herbal drinks
- Boiled water
- Filtered water
- Portable rations
- Arrows
- Crossbow bolts
- Sling projectiles
- Standard manufactured firearm ammunition
- Shotgun ammunition
- Fictional specialized ammunition

Consumable items should primarily use preset meshes, procedural quantity variation, and standardized inventory data.

Do not overcomplicate them with unrestricted geometry editing.

---

# PART 21 — OPTIONAL ATTACHMENT SYSTEM

Create a standardized attachment socket system.

Examples:

- Grip socket
- Handle socket
- Head socket
- Blade socket
- Strap socket
- Belt socket
- Shoulder socket
- Torso socket
- Helmet socket
- Backpack socket
- Tool socket
- Container socket
- Lighting socket
- Battery socket
- Sensor socket
- Structural socket
- Crystal socket

Each attachment slot must specify:

- Compatible attachment categories
- Allowed size
- Mounting transform
- Orientation
- Weight limits where relevant
- Compatible item classes
- Relevant gameplay modifiers

The attachment system must validate compatibility.

Do not allow unrelated components to attach arbitrarily.

---

# PART 22 — STAT CALCULATION SYSTEM

Item properties must be derived from their construction.

Examples:

## Weapons

Calculate appropriate gameplay values for:

- Mass
- Balance
- Handling
- Reach
- Durability
- Wear
- Attack effectiveness
- Stamina demands

## Armor

Calculate:

- Physical coverage
- Protection
- Weight
- Durability
- Mobility
- Temperature resistance
- Water resistance
- Biological exposure protection
- Noise

## Backpacks

Calculate:

- Storage volume
- Mass
- Carrying capacity
- Weight distribution
- Durability

## Tools

Calculate:

- Task effectiveness
- Durability
- Handling
- Weight
- Wear

## Electronics

Calculate:

- Power consumption
- Battery capacity
- Operating duration
- Effective range class
- Condition
- Heat or environmental limitations where applicable

Use simplified gameplay models informed by materials and geometry.

Do not attempt a computationally expensive physics simulation for every item.

Recalculate relevant statistics when components change.

---

# PART 23 — COMPLETE GODOT APPLICATION

Build a clean interactive desktop application.

## Interface layout

Use three main areas.

### Left — Item selection

Provide:

- Item categories
- Blueprint list
- Search
- Generation method filter
- Favorite/recent blueprints where practical

### Center — 3D viewer

Display the selected item.

Support:

- Orbit
- Zoom
- Pan
- Camera reset
- Textured view
- Clay view
- Wireframe view
- Attachment point visualization

For armor, use a humanoid mannequin.

For equipment that requires multiple related parts, show the assembled object or complete set.

### Right — Customization

Provide:

- Required components
- Material selectors
- Size controls
- Geometry parameters
- Optional attachments
- Color/material variation
- Construction quality
- Condition/wear
- Generated gameplay stats

Only display parameters relevant to the selected blueprint.

Do not show hundreds of unnecessary controls for a simple item.

## Generation controls

Include:

- Seed field
- Randomize Seed
- Generate
- Regenerate
- Reset to Default
- Save
- Load
- Export

Changing a parameter should update the preview.

For expensive geometry changes, use debounced regeneration or an explicit update action.

Keep the UI responsive.

---

# PART 24 — PROCEDURAL MODEL EXPORT

Support exporting generated equipment.

At minimum, provide:

- Saved procedural item configuration
- Godot-compatible mesh/scene representation
- Material references
- Component hierarchy
- Attachment transforms
- Collision metadata where applicable

Support GLB export when feasible.

For armor, export:

- All completed armor pieces
- Correct body-relative transforms
- Materials
- Attachment metadata
- Rigging/bind information if implemented

For animated mechanical props, preserve appropriate part separation and animation pivots.

Do not merge moving parts into one mesh if doing so prevents their intended animation.

---

# PART 25 — MULTIPLAYER-READY DATA

The eventual game is multiplayer.

Design the generated item format so the same item can be reconstructed on different clients.

Use deterministic item data containing:

- Blueprint ID
- Item seed
- Component identifiers
- Material identifiers
- Parameters
- Attachments
- Quality
- Condition
- Relevant configuration versions

The server should eventually be authoritative for gameplay statistics, item ownership, inventory state, crafting validity, and damage.

The generated visual mesh can be reconstructed or cached locally.

Do not require transmitting full 3D mesh data for every item if the same result can be reconstructed deterministically.

---

# PART 26 — PERFORMANCE

Generation should be quick.

Use:

- Shared geometry generators
- Reusable mesh components
- Mesh caching
- Shared materials
- Background generation for expensive tasks
- Appropriate polygon budgets
- Efficient mesh construction
- LOD support where useful

Do not create unique geometry for every identical standard item.

Premade manufactured items should load quickly from cached assets.

Simple procedural objects should generate quickly.

Armor sets and complex hybrid items may take longer, but should not freeze the interface.

Track generation times.

---

# PART 27 — PROJECT ARCHITECTURE

Use a modular architecture resembling:

```text
PredatorIsleItemGenerator/
│
├── project.godot
│
├── scenes/
│   ├── Main.tscn
│   ├── ItemViewer.tscn
│   ├── ArmorViewer.tscn
│   └── ItemPreview.tscn
│
├── scripts/
│   ├── blueprints/
│   │   ├── BlueprintRegistry.gd
│   │   ├── ItemBlueprint.gd
│   │   └── ComponentDefinition.gd
│   │
│   ├── generation/
│   │   ├── ItemGenerator.gd
│   │   ├── ComponentGenerator.gd
│   │   ├── ProceduralGeometry.gd
│   │   ├── HybridAssembly.gd
│   │   └── PremadeAssetLoader.gd
│   │
│   ├── equipment/
│   │   ├── WeaponGenerator.gd
│   │   ├── HandmadeFirearmGenerator.gd
│   │   ├── ArmorSetGenerator.gd
│   │   ├── ToolGenerator.gd
│   │   ├── StorageGenerator.gd
│   │   └── EquipmentGenerator.gd
│   │
│   ├── materials/
│   │   ├── MaterialLibrary.gd
│   │   └── MaterialGenerator.gd
│   │
│   ├── attachments/
│   │   ├── AttachmentDefinition.gd
│   │   └── AttachmentSystem.gd
│   │
│   ├── stats/
│   │   └── ItemStatCalculator.gd
│   │
│   ├── ui/
│   │   ├── BlueprintBrowser.gd
│   │   ├── ItemCustomizer.gd
│   │   └── ViewerController.gd
│   │
│   └── persistence/
│       ├── ItemSerializer.gd
│       └── ItemExporter.gd
│
├── definitions/
│   ├── blueprints/
│   ├── components/
│   ├── materials/
│   └── attachments/
│
├── assets/
│   ├── blender/
│   ├── modular/
│   ├── manufactured/
│   ├── materials/
│   └── shaders/
│
├── tests/
└── README.md
```

This structure is illustrative.

Improve it where appropriate, but keep blueprint definitions separate from geometry generation, equipment rules, rendering, and user interface code.

---

# PART 28 — TESTING REQUIREMENTS

Test every major category.

## Procedural weapons

Verify that changing dimensions and materials actually changes the mesh.

Test:
- Axe
- Knife
- Spear
- Sword
- Pickaxe

## Handmade firearms

Verify:
- Different compatible configurations
- Different stock/grip appearances
- Material variations
- Correct component connections
- Separate animation-ready moving parts
- Valid gameplay statistics

Do not test or simulate real-world weapon construction.

## Armor sets

Generate every required complete armor set.

Verify:
- All required pieces exist
- Components fit the mannequin
- Front/back/side coverage is appropriate
- Matching material style
- No floating armor plates
- No major clipping
- Proper joint clearance
- Correct equipment statistics

Test several body proportions.

## Storage equipment

Test:
- Small bag
- Expedition backpack
- Tool belt
- Water container

Verify dimensions, capacity, attachments, and materials.

## Manufactured items

Verify premade models load correctly.

Missing models must be reported instead of silently replaced with fake geometry.

## Save/load

Save and reload representative items.

The reconstructed item must preserve the same:

- Geometry
- Materials
- Components
- Parameters
- Attachments
- Statistics

## Visual tests

Inspect the items from multiple camera angles.

Check for:

- Disconnected components
- Incorrect pivots
- Floating attachments
- Clipping
- Stretched textures
- Incorrect scaling
- Poor geometry
- Primitive-looking shapes
- Unrealistic material boundaries
- Excessive polygon counts

Measure generation performance.

---

# PART 29 — FINAL ACCEPTANCE CRITERIA

The application is complete only when:

- [ ] Godot project launches correctly.
- [ ] All blueprint categories are registered.
- [ ] Fully procedural item generation works.
- [ ] Hybrid item assembly works.
- [ ] Premade item loading works.
- [ ] Handmade firearms support configurable visual components and game properties.
- [ ] Manufactured firearms use assigned premade models.
- [ ] Complete armor sets can be generated.
- [ ] Armor fits the mannequin.
- [ ] Armor components form coherent wearable assemblies.
- [ ] Materials affect geometry and appearance where appropriate.
- [ ] Attachments visibly appear on equipment.
- [ ] Item parameters visibly affect geometry.
- [ ] Gameplay properties update based on construction.
- [ ] Seeded generation is deterministic.
- [ ] Item save/load works.
- [ ] 3D viewer works.
- [ ] Armor viewer works.
- [ ] Supported exports work.
- [ ] Mesh generation and rendering performance are acceptable.
- [ ] Multiple examples have been visually inspected.
- [ ] Important geometry problems have been corrected.
- [ ] Documentation explains how to add blueprints, materials, components, and premade assets.

For definitions whose required premade assets do not exist, distinguish a registered blueprint from a fully available and tested item.

Do not mark an item visually complete if its required geometry is missing.

---

# FINAL INSTRUCTION

Build the entire standalone Predator Isle procedural item generator as a functioning Godot 4 project.

The system must support:

- Fully procedural equipment
- Hybrid equipment
- Premade manufactured equipment
- Customizable handmade firearms
- Complete matching armor sets
- Reusable materials
- Reusable components
- Optional attachments
- Adjustable dimensions
- Calculated gameplay properties
- Interactive 3D previews
- Save/load
- Export
- Deterministic generation
- Future multiplayer integration

Do not substitute a gallery of static models for a procedural crafting system.

Do not produce armor as disconnected protective plates.

Do not make every firearm an unrestricted procedural construction.

Do not ignore material properties.

Do not create one separate geometry generator for every individual blueprint.

Create a universal framework that allows additional item definitions to be introduced easily.

**The ultimate objective is to make Predator Isle's equipment feel genuinely constructed from the materials players gather, with physical appearances and gameplay characteristics that reflect how each item was designed.**

Implement, test, inspect, and improve the actual project rather than stopping at an architectural proposal.
