using Godot;
using System;

namespace PredatorIsle.Animals;

public enum AnimalBody { Quadruped, Primate, Bird, Serpent, Turtle, Arthropod }
public enum AnimalRegionPattern { None, Saddle, DarkLegs, DorsalStripe, CrossBands }
public sealed record AnimalPattern(string Name, string File, AnimalRegionPattern Region=AnimalRegionPattern.None);
public sealed record AnimalSpecies(string Name, string Model, AnimalBody Body, float ReferenceSize,
    float ReferenceMass, float ReferenceSpeed, bool Horns, Color DarkTone, Color LightTone, AnimalPattern[] Patterns)
{
    public string ModelPath => "res://models/animals/" + Model + ".blend";
    public string TexturePath(int index) => "res://models/animals/textures/" + Patterns[index].File;
}

/// <summary>Existing authored assets only. Size is the longest resting dimension, not shoulder height.
/// Reference masses and speeds are game-design estimates, not biological measurements.</summary>
public static class AnimalCatalog
{
    private static readonly Color Charcoal = new(.53f,.55f,.57f);
    private static readonly Color Earth = new(.58f,.51f,.44f);
    private static readonly Color Warm = new(1f,.96f,.89f);
    private static readonly Color Cool = new(.94f,.97f,1f);
    private static readonly Color Arctic = new(.82f,.80f,.74f);
    private static AnimalPattern[] Patterns(AnimalBody body,params string[] filenames)
    {
        if(filenames.Length==0)
            return body==AnimalBody.Arthropod?
                new AnimalPattern[]{new("Imported original",""),new("Subtle dorsal stripe","",AnimalRegionPattern.DorsalStripe),
                    new("Muted dorsal bands","",AnimalRegionPattern.CrossBands)}:
                new AnimalPattern[]{new("Imported original",""),new("Dark back mantle","",AnimalRegionPattern.Saddle),
                    new("Dark lower limbs","",AnimalRegionPattern.DarkLegs)};
        var result = new AnimalPattern[filenames.Length + 1];
        result[0] = new("Imported original", "");
        for (int i=0;i<filenames.Length;i++)
            result[i+1] = new(filenames[i].Replace(".png","").Replace("_"," "), filenames[i]);
        return result;
    }
    private static AnimalSpecies S(string name,string file,AnimalBody body,float size,float mass,float speed,
        bool horns=false,Color? dark=null,Color? light=null,params string[] patterns)
        => new(name,file,body,size,mass,speed,horns,dark??Earth,light??Warm,Patterns(body,patterns));

    public static readonly AnimalSpecies[] All =
    {
        S("Forest wolf","Realistic_Wolf",AnimalBody.Quadruped,1.65f,40,15,false,Charcoal,Cool,
            "Gray_Timber_Albedo.png","Charcoal_Albedo.png","Russet_Timber_Albedo.png","Silver_Guard_Albedo.png"),
        S("Polar wolf","Realistic_Polar_Wolf",AnimalBody.Quadruped,1.65f,45,14,false,Arctic,Cool,
            "Pale_Arctic_Albedo.png","Warm_Summer_White_Albedo.png","Winter_Ivory_Albedo.png","Winter_Silver_Albedo.png"),
        S("Coyote","Realistic_Coyote",AnimalBody.Quadruped,1.35f,14,17,false,Earth,Warm,
            "Prairie_Grizzled_Albedo.png","Desert_Pale_Albedo.png","Eastern_Dark_Saddle_Albedo.png","Red_Flanked_Albedo.png","Cream_Ruff_Albedo.png"),
        S("Red fox","Realistic_Fox",AnimalBody.Quadruped,1.1f,6,12,false,Earth,Warm,
            "Classic_Red_Albedo.png","Dark_Cross_Morph_Albedo.png","Silver_Morph_Albedo.png","Pale_Red_Albedo.png","Broad_White_Bib_Albedo.png"),
        S("White-tailed deer","White_Tailed_Deer",AnimalBody.Quadruped,2.0f,75,18,true,Earth,Warm,
            "Deer_Dark_woodland.png","Deer_Pale_sand.png","Deer_Piebald.png","Deer_Summer_chestnut.png","Deer_Winter_silver.png"),
        S("Moose","Moose",AnimalBody.Quadruped,2.9f,480,12,true,Earth,Warm,
            "Moose_Autumn_dark_mantle.png","Moose_Late_winter_mottled.png","Moose_Mature_dark_mane.png","Moose_Silver_winter_shoulder.png","Moose_Summer_rubbed_flanks.png"),
        S("American bison","Predator_Isle_American_Bison",AnimalBody.Quadruped,3.2f,680,14,true,Earth,Warm,
            "Bison_Autumn_ochre_cape.png","Bison_Dust_wallowed_back.png","Bison_Spring_patchy_molt.png","Bison_Summer_rubbed_flank.png","Bison_Winter_dark_wool.png"),
        S("White rhinoceros","Predator_Isle_White_Rhinoceros",AnimalBody.Quadruped,4.0f,2200,12,true,Charcoal,Warm,
            "Rhino_Hide_0_DryGrey_BaseColor.png","Rhino_Hide_1_PaleDust_BaseColor.png","Rhino_Hide_2_WetWallow_BaseColor.png","Rhino_Hide_3_DriedOchreMud_BaseColor.png","Rhino_Hide_4_ScarredDust_BaseColor.png"),
        S("African elephant","Predator_Isle_African_Elephant",AnimalBody.Quadruped,6.0f,5000,7,true,Charcoal,Warm,
            "Elephant_Hide_0_DrySavanna_BaseColor.png","Elephant_Hide_1_RedDust_BaseColor.png","Elephant_Hide_2_AlkaliDust_BaseColor.png","Elephant_Hide_3_WetMud_BaseColor.png","Elephant_Hide_4_DriedMud_BaseColor.png"),
        S("Black bear","Black_Bear_Realistic",AnimalBody.Quadruped,1.9f,130,11,false,Charcoal,Warm,
            "BlackBear_01_JetBlack_TanMuzzle_ShortFurR4_BaseColor.png","BlackBear_02_Black_ChestBlaze_ShortFurR4_BaseColor.png","BlackBear_03_SunBleached_Shoulders_ShortFurR4_BaseColor.png","BlackBear_04_Cinnamon_DarkLimbs_ShortFurR4_BaseColor.png","BlackBear_05_Chocolate_DarkSaddle_ShortFurR4_BaseColor.png"),
        S("Brown bear","BrownBear_Realistic_GameAsset",AnimalBody.Quadruped,2.5f,350,12),
        S("Polar bear","Polar_Bear_Realistic",AnimalBody.Quadruped,2.8f,450,10,false,Arctic,Cool,
            "PolarBear_U1_01_Fresh_Winter_BaseColor.png","PolarBear_U1_02_Mature_Cream_BaseColor.png","PolarBear_U1_03_After_Swim_BaseColor.png","PolarBear_U1_04_Spring_Moult_BaseColor.png","PolarBear_U1_05_Coastal_Staining_BaseColor.png"),
        S("Wild boar","Boar_Game_Ready",AnimalBody.Quadruped,1.5f,95,11,true,Earth,Warm,
            "Boar_N035_BaseColor_2K.png","Boar_N054_dry_earth_BaseColor_2K.png","Boar_N054_grizzled_BaseColor_2K.png","Boar_N056_V2_flank_mottle_BaseColor_2K.png","Boar_N056_V2_shoulder_mantle_BaseColor_2K.png"),
        S("Hog","Hog_Game_Ready",AnimalBody.Quadruped,1.55f,120,8,false,Earth,Warm,
            "Hog_LOD0_Coat0_BaseColor.png","Hog_LOD0_Coat1_BaseColor.png","Hog_LOD0_Coat2_BaseColor.png","Hog_LOD0_Coat3_BaseColor.png","Hog_LOD0_Coat4_BaseColor.png"),
        S("Cougar","Cougar_Game_Ready",AnimalBody.Quadruped,2.1f,65,19,false,Earth,Warm,
            "Cougar_BaseColor_2048.png","Cougar_BaseColor_cool_gray_brown_2048.png","Cougar_BaseColor_dark_buff_2048.png","Cougar_BaseColor_pale_sand_2048.png","Cougar_BaseColor_warm_russet_2048.png"),
        S("Panther","Panther_Game_Ready",AnimalBody.Quadruped,2.0f,65,17,false,Charcoal,Cool,
            "Panther_Coat_1_Fine_broken_rosettes_1024.png","Panther_Coat_2_Broad_merged_rosettes_1024.png","Panther_Coat_3_Dense_irregular_rosettes_1024.png","Panther_Coat_4_Sparse_open_rosettes_1024.png","Panther_Coat_5_Mixed_asymmetric_rosettes_1024.png"),
        S("Lion","Realistic_Lion",AnimalBody.Quadruped,2.9f,185,18),
        S("Tiger","Tiger_Game_Ready",AnimalBody.Quadruped,3.0f,220,17,false,Earth,Warm,"Tiger_BaseColor_2048.png"),
        S("Raccoon","Raccoon_Realistic_GameReady",AnimalBody.Quadruped,.85f,8,6,false,Charcoal,Warm,
            "Raccoon_BaseColor_2048.png","Raccoon_Warm_Saddle_BaseColor_2048.png"),
        S("Wolverine","Wolverine",AnimalBody.Quadruped,1.05f,14,9,false,Earth,Warm,
            "Wolverine_Coat_1_Muted_Golden_Narrow_Flank.png","Wolverine_Coat_2_Pale_Rump_Horseshoe.png","Wolverine_Coat_3_Dark_Broken_Flank.png","Wolverine_Coat_4_Broad_Shoulder_Pale_Mantle.png","Wolverine_Coat_5_Uneven_Cream_Lateral_Band.png"),
        S("Rabbit","rabbit_RUNTIME_STRONG_PATTERNS",AnimalBody.Quadruped,.45f,2,12,false,Earth,Warm,
            "rabbit_albedo_v06.png","Rabbit_01_Chocolate_Saddle.png","Rabbit_02_Broken_Piebald.png","Rabbit_03_Dark_Points.png","Rabbit_04_Ochre_Harlequin.png"),
        S("Chimpanzee","Chimpanzee_PredatorIsle_GameReady",AnimalBody.Primate,1.4f,55,7,false,Charcoal,Warm,
            "Chimpanzee_01_Dark_Adult_Pale_Chin_BaseColor.png","Chimpanzee_02_Freckled_Ochre_Muzzle_BaseColor.png","Chimpanzee_03_Asymmetric_Skin_Mottling_BaseColor.png","Chimpanzee_04_Grizzled_Chin_Temples_BaseColor.png","Chimpanzee_05_Receding_Hairline_Dark_Muzzle_BaseColor.png"),
        S("Gorilla","Gorilla_Silverback_Predator_Isle_NATIVE",AnimalBody.Primate,1.75f,160,7,false,Charcoal,Warm,
            "Gorilla_01_Mature_Broad_Saddle_BaseColor.png","Gorilla_02_Dark_Narrow_Saddle_BaseColor.png","Gorilla_03_Older_Silver_Hips_BaseColor.png","Gorilla_04_Asymmetric_Saddle_BaseColor.png","Gorilla_05_Warm_Crown_Gray_Fringe_BaseColor.png"),
        S("Wild turkey","Wild_Turkey",AnimalBody.Bird,1.2f,8,8,false,Earth,Warm,
            "Turkey_Eastern_BaseColor.png","Turkey_Goulds_BaseColor.png","Turkey_Merriams_BaseColor.png","Turkey_Osceola_BaseColor.png","Turkey_Rio_Grande_BaseColor.png"),
        S("Nile crocodile","Nile_Crocodile_GameReady",AnimalBody.Quadruped,4.2f,300,6,false,Earth,Warm,
            "Crocodile_Ash_Narrow_Tail_Bands.png","Crocodile_Dark_Mature_Diffuse.png","Crocodile_Olive_Broken_Speckle.png"),
        S("Komodo dragon","Komodo_Dragon",AnimalBody.Quadruped,2.6f,70,5,false,Earth,Warm,
            "Komodo_AshEarth_BaseColor.png","Komodo_CharcoalSpeckled_BaseColor.png","Komodo_EarthOchre_BaseColor.png","Komodo_OliveBrokenBands_BaseColor.png","Komodo_RustReticulate_BaseColor.png"),
        S("Painted turtle","EasternPaintedTurtle_LOW_POLY_STRONG_PATTERNS",AnimalBody.Turtle,.26f,.6f,.4f,false,Earth,Warm,
            "Turtle_BaseColor.png","Turtle_01_Ochre_Scute_Shields.png","Turtle_02_Pale_Edge_Network.png","Turtle_03_Broken_Growth_Arcs.png","Turtle_04_Axial_Stripe_Islands.png"),
        S("Corn snake","CornSnake_FIVE_PATTERNS",AnimalBody.Serpent,1.2f,.55f,2,false,Earth,Warm,
            "Game_Cornsnake_Albedo.png","CornSnake_01_Longitudinal_Stripes.png","CornSnake_02_Pale_Dorsal_Windows.png","CornSnake_03_Alternating_Oblique_Blocks.png","CornSnake_04_Quiet_Copper_Dorsum.png"),
        S("King cobra","king_cobra_GAME_READY_FIVE_PATTERNS",AnimalBody.Serpent,3.7f,6,3,false,Earth,Warm,
            "King_Cobra_BaseColor.png","KingCobra_01_Pale_Midbody_Field.png","KingCobra_02_Grouped_Pale_Bands.png","KingCobra_03_Oblique_Chevron_Rows.png","KingCobra_04_Pale_Lateral_Tracks.png"),
        S("Western diamondback","western_diamondback_GAME_READY_FIVE_PATTERNS",AnimalBody.Serpent,1.4f,1.5f,2,false,Earth,Warm,
            "western_diamondback_albedo.png","Rattlesnake_01_Angular_Dorsal_Chain.png","Rattlesnake_02_Paired_Lateral_Rows.png","Rattlesnake_03_Grouped_Transverse_Saddles.png","Rattlesnake_04_Reduced_Dorsal_Marking.png"),
        S("Giant centipede","Centipede_Giant_Physical_Feeding_Mouth_v6",AnimalBody.Arthropod,1.0f,2,4,false,Earth,Warm,
            "Centipede_BaseColor.png","Centipede_01_Amber_Dorsal_Ribbon.png","Centipede_02_Contrasting_Plate_Zones.png","Centipede_03_Pale_Flank_Dashes.png","Centipede_04_Rust_Forebody.png"),
        S("Cockroach","Cockroach_Two_Scales_Five_Patterns_All_LOD_Mandibles_v2",AnimalBody.Arthropod,.55f,.8f,5,false,Earth,Warm,
            "Cockroach_BaseColor_Pattern0.png","Cockroach_01_Pale_Wing_Margins.png","Cockroach_02_Broken_Crossbands.png","Cockroach_03_Longitudinal_Wing_Panels.png","Cockroach_04_Dark_Distal_Mantle.png"),
        S("Dragonfly","Dragonfly_Two_Scales_Five_Patterns_All_LOD_Mandibles",AnimalBody.Arthropod,.75f,.4f,10,false,Earth,Warm,
            "Dragonfly_BaseColor.png","Dragonfly_BaseColor_Amber_Panels.png","Dragonfly_BaseColor_Copper_Bands.png","Dragonfly_BaseColor_Lichen_Mottle.png","Dragonfly_BaseColor_Reed_Stripes.png"),
        S("Mosquito","Mosquito_GIANT_GAME_READY",AnimalBody.Arthropod,.6f,.3f,6,false,Earth,Warm,
            "Mosquito_BaseColor_SpecularRGBA.png","Mosquito_Broad_Rings_BaseColorSpec.png","Mosquito_Broken_Saddles_BaseColorSpec.png","Mosquito_Dorsal_Spear_BaseColorSpec.png","Mosquito_Twin_Tracks_BaseColorSpec.png"),
        S("Cellar spider","Giant_Cellar_Spider_Pholcus_GameReady",AnimalBody.Arthropod,.9f,.5f,4),
        S("Wolf spider","WolfSpider_Five_Patterns_All_LOD_Fangs",AnimalBody.Arthropod,.85f,1.2f,5,false,Earth,Warm,
            "WolfSpider_BaseColor_Groom.png","WolfSpider_01_Stripe_Chevrons.png","WolfSpider_02_Broken_Folium.png","WolfSpider_03_Pale_Side_Ribbons.png","WolfSpider_04_Dark_Anterior_Mantle.png")
    };
}

public readonly record struct AnimalRecipe(int Seed,float Size,float Condition,float Limbs,float Horns,int Pattern,float Tone,
    float HealthMultiplier,float SpeedMultiplier,float StaminaMultiplier)
{
    public static AnimalRecipe Default(AnimalSpecies s) => new(0,s.ReferenceSize,1,1,1,0,0,1,1,1);
    private static float Bound(float value,float fallback,float min,float max) =>
        float.IsFinite(value) ? Math.Clamp(value,min,max) : fallback;
    public AnimalRecipe Constrained(AnimalSpecies s)
    {
        float min = s.Body is AnimalBody.Turtle or AnimalBody.Arthropod ? .9f : .8f;
        float max = s.Body is AnimalBody.Turtle or AnimalBody.Arthropod ? 1.12f : 1.25f;
        return new(Seed,Bound(Size,s.ReferenceSize,s.ReferenceSize*.5f,s.ReferenceSize*1.8f),
            Bound(Condition,1,min,max),s.Body==AnimalBody.Serpent?1:Bound(Limbs,1,.85f,1.15f),s.Horns?Bound(Horns,1,.7f,1.3f):1,
            Math.Clamp(Pattern,0,s.Patterns.Length-1),Bound(Tone,0,-1,1),
            Bound(HealthMultiplier,1,.5f,2),Bound(SpeedMultiplier,1,.5f,2),Bound(StaminaMultiplier,1,.5f,2));
    }
    public static AnimalRecipe Randomized(AnimalSpecies s,int seed)
    {
        // Fixed integer generator; independent of engine/global RNG and platform.
        uint state = unchecked((uint)seed) ^ 0xA2D39B7Fu;
        float Next()
        {
            // Avalanche neighboring seeds before consuming high 24 bits.
            uint z=state=unchecked(state+0x9E3779B9u);
            z=unchecked((z^(z>>16))*0x85EBCA6Bu);
            z=unchecked((z^(z>>13))*0xC2B2AE35u);
            z^=z>>16;
            return (z >> 8) / 16777216f;
        }
        return new AnimalRecipe(seed,s.ReferenceSize*(.85f+.30f*Next()),.87f+.29f*Next(),
            .89f+.22f*Next(),.78f+.44f*Next(),(int)(Next()*s.Patterns.Length),Next()*2-1,
            .9f+.2f*Next(),.9f+.2f*Next(),.9f+.2f*Next()).Constrained(s);
    }
    public Color Tint(AnimalSpecies s) => Tone < 0 ? Colors.White.Lerp(s.DarkTone,-Tone) : Colors.White.Lerp(s.LightTone,Tone);
    public AnimalStats Stats(AnimalSpecies s)
    {
        var r=Constrained(s);
        float ratio=r.Size/s.ReferenceSize;
        float mass=s.ReferenceMass*ratio*ratio*ratio*(.55f+.45f*r.Condition*r.Condition);
        float strength=MathF.Pow(ratio,2)*r.Condition;
        float health=100*MathF.Pow(ratio,2.25f)*r.HealthMultiplier;
        float speed=s.ReferenceSpeed*MathF.Pow(ratio,.22f)*r.SpeedMultiplier*r.Limbs/MathF.Sqrt(r.Condition);
        float stamina=100*MathF.Pow(ratio,.25f)*r.StaminaMultiplier/MathF.Sqrt(r.Condition);
        return new(mass,health,strength,speed,stamina);
    }
}
public readonly record struct AnimalStats(float MassKg,float Health,float RelativeStrength,float SpeedMps,float Stamina);
