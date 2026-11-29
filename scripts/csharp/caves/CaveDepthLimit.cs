using Godot;

namespace PredatorIsle.Caves;

/// <summary>Positive limits are legacy local depth distances. Negative limits
/// encode an absolute world-Y floor. A signed limit crosses existing provider
/// APIs without changing their argument count or losing the coordinate frame.</summary>
internal static class CaveDepthLimit
{
    internal static double FromSettings(Resource settings) =>
        settings is SharedCaveSettings {use_absolute_world_floor:true} shared
            ? shared.minimum_world_y : settings.Get("maximum_depth_metres").AsDouble();

    internal static double LowerFloor(double surface,double limit,double margin=0) =>
        (limit < 0 ? limit : surface-limit)+margin;

    internal static double Violation(double surface,double y,double limit) =>
        limit < 0 ? limit-y : (surface-y)-limit;

    internal static double Reserve(double limit,double reserve) =>
        limit < 0 ? limit+reserve : limit-reserve;
}
