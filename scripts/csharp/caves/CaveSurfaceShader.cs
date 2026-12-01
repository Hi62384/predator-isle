using Godot;
using System;
using System.Runtime.CompilerServices;
using System.Text;

namespace PredatorIsle.Caves;
public partial class CaveSurfaceShader : RefCounted
{
    public ShaderInclude Extensions { get; set; } = GD.Load<ShaderInclude>("res://shaders/biome_extensions.gdshaderinc");
    // Only called after the owning stream has stopped using this adapter.
    internal void ReleaseCachedReferences() => Extensions=null!;
    private static readonly (string Name, int Width)[] Layout = {
        ("geology_control",3),("jungle_control",3),("forest_control",3),("forest_ecology",3),("forest_geology",2),("savanna_control",3),("savanna_geology",3),("savanna_water",3),("savanna_surface",3),("swamp_control",3),("swamp_hydro",3),("swamp_land",3),("swamp_ecology",3),("mountain_control",3),("mountain_geology",3),("mountain_shape",3),("mountain_wet",1),("terrain_surface",2),("coast_control",3),("coast_sediment",1),("beach_control",2),("tropical_control",3),("badlands_control",2),("swamp_water_level",1),("UV.y",1),("COLOR",4) };
    private const string Begin = "\n geology_control=CUSTOM0.xyz;", End = "\n}\n// Shared jittered junctions";
    private const string SharedMarker = "cave_shared_terrain";
    private static readonly ConditionalWeakTable<Shader, Shader> SharedShaders = new();

    internal static Shader SharedTerrain(Shader original)
    {
        if (IsSharedTerrain(original)) return original;
        return SharedShaders.GetValue(original, source =>
        {
            using var adapter = new CaveSurfaceShader();
            string code = adapter.code(source.Code, true, true, false, true, true);
            if (code.Length == 0) return source;
            // The ordinary terrain shader already uses every available
            // varying location. Append depth to a spare lane.
            const string land = "varying vec3 swamp_land;";
            if (!code.Contains(land, StringComparison.Ordinal)) return source;
            code = adapter.CompactPayload(code)
                .Replace(land, "varying vec4 terrain_swamp_land;\n#define swamp_land terrain_swamp_land.xyz", StringComparison.Ordinal)
                .Replace("varying float cave_entry_depth;", "#define cave_entry_depth terrain_swamp_land.w", StringComparison.Ordinal);
            var shader = new Shader { Code = code };
            shader.SetMeta(SharedMarker, source);
            return shader;
        });
    }

    internal static bool IsSharedTerrain(Shader shader) => shader.HasMeta(SharedMarker);
    internal static Shader OriginalTerrain(Shader shader) =>
        IsSharedTerrain(shader) ? shader.GetMeta(SharedMarker).As<Shader>() : shader;
    public string load_texels()
    {
        var code = new StringBuilder("\n int surface_base=VERTEX_ID*17;\n");
        for (int i = 0; i < 17; i++) code.Append($" vec4 surface_p{i}=texelFetch(cave_surface_payload,ivec2((surface_base+{i})%1024,(surface_base+{i})/1024),0);\n");
        return code.ToString();
    }
    internal static string CompactTexels()
    {
        var code = new StringBuilder("\n int surface_base=VERTEX_ID*cave_surface_texels;\n int surface_offset=0;\n");
        for (int i = 0; i < CaveSurfacePayload.Texels; i++)
            code.Append($" vec4 surface_p{i}=vec4(0.0);\n if((cave_surface_texel_mask & {1 << i})!=0){{surface_p{i}=texelFetch(cave_surface_payload,ivec2((surface_base+surface_offset)%1024,(surface_base+surface_offset)/1024),0);surface_offset++;}}\n");
        return code.ToString();
    }
    internal const string CompactUniforms = "\nuniform int cave_surface_texel_mask=131071;\nuniform int cave_surface_texels=17;\n";
    internal string CompactCode(string original, bool parentSpace, bool entryTransition, bool hiveEntry, bool commonProjection)
    {
        return CompactPayload(code(original, parentSpace, entryTransition, hiveEntry, commonProjection));
    }

    private string CompactPayload(string result)
    {
        if (result.Length == 0) return result;
        return result.Replace(load_texels(), CompactTexels(), StringComparison.Ordinal)
            .Replace("uniform sampler2D cave_surface_payload:filter_nearest,repeat_disable;",
                "uniform sampler2D cave_surface_payload:filter_nearest,repeat_disable;" + CompactUniforms, StringComparison.Ordinal);
    }
    public string component(int index) => $"surface_p{index / 4}[{index % 4}]";
    public string uniforms() => uniforms(false, false, false);
    public string uniforms(bool parent_space) => uniforms(parent_space, false, false);
    public string uniforms(bool parent_space, bool entry_transition) => uniforms(parent_space, entry_transition, false);
    public string uniforms(bool parent_space, bool entry_transition, bool hive_entry)
    {
        string result = "\nuniform sampler2D cave_surface_payload:filter_nearest,repeat_disable;\n";
        if (parent_space) result += "uniform vec3 cave_parent_offset=vec3(0);\nuniform vec3 cave_parent_origin=vec3(0);\n";
        if (entry_transition) result += "varying float cave_entry_depth;\n" + (hive_entry ? "uniform bool cave_hive_entry_material=true;\n" : "#include \"res://shaders/cave_entry_rock.gdshaderinc\"\n");
        return result;
    }
    private static int Count(string source, string token)
    { int count = 0, start = 0; while ((start = source.IndexOf(token, start, StringComparison.Ordinal)) >= 0) { count++; start += token.Length; } return count; }
    public string code(string original) => code(original, false, false, false, false);
    public string code(string original, bool parent_space) => code(original, parent_space, false, false, false);
    public string code(string original, bool parent_space, bool entry_transition) => code(original, parent_space, entry_transition, false, false);
    public string code(string original, bool parent_space, bool entry_transition, bool hive_entry) => code(original, parent_space, entry_transition, hive_entry, false);
    public string code(string original, bool parent_space, bool entry_transition, bool hive_entry, bool common_projection)
        => code(original, parent_space, entry_transition, hive_entry, common_projection, false);
    private string code(string original, bool parent_space, bool entry_transition, bool hive_entry, bool common_projection,
        bool sharedTerrain)
    {
        original = original.ReplaceLineEndings("\n");
        if (Count(original, Begin) != 1 || Count(original, End) != 1) return "";
        int begin = original.IndexOf(Begin, StringComparison.Ordinal), end = original.IndexOf(End, begin, StringComparison.Ordinal);
        if (end <= begin) return "";
        var replacement = new StringBuilder(load_texels()); int offset = 0;
        // Entrance surface payloads retain the existing decoded 68-float
        // format. Their near canonical geometry supplies material slope;
        // ordinary ring terrain decodes its tagged UV2 control in vertex().
        if(original.Contains("#define terrain_material_normal_y",StringComparison.Ordinal))
            replacement.Append(" terrain_material_normal_y=-1.0;\n");
        foreach (var item in Layout)
        {
            // The all-biome terrain shader packs these vec3 values into spare
            // smooth W lanes to fit Vulkan's interpolator budget. Constructors
            // used for fragment access are not assignable vertex l-values.
            string[]? packed = item.Name switch
            {
                "tropical_control" when original.Contains("varying vec4 terrain_jungle_control_values;", StringComparison.Ordinal)
                    => new[] { "terrain_jungle_control_values.w", "terrain_forest_control_values.w", "terrain_savanna_control_values.w" },
                "mountain_shape" when original.Contains("varying vec4 terrain_savanna_geology_values;", StringComparison.Ordinal)
                    => new[] { "terrain_savanna_geology_values.w", "terrain_savanna_water_values.w", "terrain_savanna_surface_values.w" },
                "badlands_control" when original.Contains("varying vec4 terrain_forest_local_values;", StringComparison.Ordinal)
                    => new[] { "terrain_forest_values.w", "terrain_forest_local_values.w" },
                "swamp_ecology" when original.Contains("varying vec4 terrain_swamp_control_values;", StringComparison.Ordinal)
                    => new[] { "terrain_swamp_control_values.w", "", "terrain_swamp_hydro_values.w" },
                _ => null
            };
            if (packed is not null)
            {
                foreach (string lane in packed)
                {
                    string value = component(offset++);
                    if (lane.Length > 0) replacement.Append(' ').Append(lane).Append('=').Append(value).Append(";\n");
                }
                continue;
            }
            replacement.Append(' ').Append(item.Name).Append('='); if (item.Width > 1) replacement.Append("vec").Append(item.Width).Append('(');
            for (int i = 0; i < item.Width; i++) { if (i > 0) replacement.Append(','); replacement.Append(component(offset++)); }
            replacement.Append(item.Width > 1 ? ");\n" : ";\n");
        }
        if (offset != 67) throw new InvalidOperationException("Unexpected terrain surface payload layout");
        bool packedInterface = original.Contains("varying vec4 terrain_forest_local_values;", StringComparison.Ordinal);
        replacement.Append(" UV.x=swamp_water_level;forest_local_position=VERTEX").Append(parent_space ? "+cave_parent_offset" : "").Append(';');
        if (packedInterface) replacement.Append("COLOR=terrain_coast_values;UV2=terrain_surface;");
        else replacement.Append("forest_origin=").Append(parent_space ? "cave_parent_origin" : "MODEL_MATRIX[3].xyz").Append(';');
        replacement.Append('\n');
        if (entry_transition) replacement.Append(" cave_entry_depth=surface_p16.w;\n");
        string vertexUniforms = uniforms(parent_space, entry_transition, hive_entry);
        string input = replacement.ToString();
        if (sharedTerrain)
        {
            vertexUniforms += """
                uniform bool cave_surface_enabled=false;
                uniform bool cave_cut_enabled=false;
                uniform sampler2D cave_cut_mask:filter_nearest,repeat_disable;
                uniform vec2 cave_cut_tile_offset=vec2(0);
                """ + "\n";
            input = "\n if(cave_surface_enabled){\n" + input + "\n }else{\n cave_entry_depth=0.0;" +
                original[begin..end] + "\n }";
        }
        string result = original[..begin].Replace("void vertex() {", vertexUniforms + "\nvoid vertex() {", StringComparison.Ordinal) + input + original[end..];
        if (packedInterface && parent_space)
            result = result.Replace("vec3 forest_origin=MODEL_MATRIX[3].xyz;", sharedTerrain ?
                "vec3 forest_origin=cave_surface_enabled?cave_parent_origin:MODEL_MATRIX[3].xyz;" :
                "vec3 forest_origin=cave_parent_origin;", StringComparison.Ordinal);
        if (sharedTerrain)
            result = result.Replace("void fragment() {", """
                void fragment() {
                 if(cave_cut_enabled){
                  ivec2 cell=ivec2(floor(forest_local_position.xz/64.0+cave_cut_tile_offset));
                  if(all(greaterThanEqual(cell,ivec2(0)))&&all(lessThan(cell,textureSize(cave_cut_mask,0)))&&texelFetch(cave_cut_mask,cell,0).r>.5)discard;
                 }
                """, StringComparison.Ordinal);
        if (hive_entry && entry_transition)
        {
            string biology = Extensions.Code;
            const string coverage = "float coverage=family==3?feature*patch*(1.0-rock*.65):.65+feature*.35;";
            const string pigment = "color=mix(color,bio*.55,clamp(coverage,0.0,1.0));rough=tissue_rough;";
            const string relief = "if(abs(denominator)>.000001)gradient-=clamp((r1*dFdx(height)+r2*dFdy(height))/denominator,vec3(-.25),vec3(.25))*extension_normals[family]*fine;";
            const string include = "#include \"res://shaders/biome_extensions.gdshaderinc\"";
            if (Count(biology, coverage) != 1 || Count(biology, pigment) != 1 || Count(biology, relief) != 1 || Count(result, include) != 1) return "";
            biology = biology.Replace(coverage, coverage + "\n float cave_hive_amount=family==7 && cave_hive_entry_material?smoothstep(1.0,10.0,cave_entry_depth):0.0;coverage=mix(coverage,1.0,cave_hive_amount);", StringComparison.Ordinal);
            biology = biology.Replace(pigment, "color=mix(color,bio*mix(.55,.5,cave_hive_amount),clamp(coverage,0.0,1.0));rough=tissue_rough;", StringComparison.Ordinal);
            biology = biology.Replace(relief, "vec3 cave_hive_gradient=vec3(0);if(abs(denominator)>.000001)cave_hive_gradient=-clamp((r1*dFdx(height)+r2*dFdy(height))/denominator,vec3(-.25),vec3(.25))*extension_normals[family]*fine;gradient+=cave_hive_gradient;gradient=mix(gradient,cave_hive_gradient,cave_hive_amount);", StringComparison.Ordinal);
            result = result.Replace(include, biology, StringComparison.Ordinal);
        }
        if (entry_transition)
        {
            int final = result.LastIndexOf("\n}", StringComparison.Ordinal); if (final < 0) return "";
            string blend = hive_entry ? HiveBlend : RockBlend;
            if (sharedTerrain) blend = "\n if(cave_surface_enabled){\n" + blend + "\n }";
            result = result[..final] + blend + result[final..];
        }
        return common_projection ? CaveVertexProjection.Source(result) : result;
    }
    private const string RockBlend = "\n" + """
 if(debug_view==0 && ground_debug==0 && cliff_normal_debug==0){
  vec3 entry_position=forest_local_position+mod(forest_origin,vec3(3840.0));
  vec3 entry_dx=dFdx(entry_position),entry_dy=dFdy(entry_position);
  float wall_amount=(1.0-smoothstep(.25,.76,n.y))*smoothstep(.15,2.3,cave_entry_depth);
  float entry_amount=max(smoothstep(.5,8.0,cave_entry_depth),.94*wall_amount);
  if(entry_amount>.0001){
   vec3 entry_base,entry_mapped;float entry_rough;
   shade_cave_entry(entry_position,n,entry_dx,entry_dy,entry_base,entry_rough,entry_mapped);
   vec3 entry_previous=normalize((INV_VIEW_MATRIX*vec4(NORMAL,0)).xyz);
   ALBEDO=mix(ALBEDO,entry_base,entry_amount);ROUGHNESS=mix(ROUGHNESS,entry_rough,entry_amount);SPECULAR=mix(SPECULAR,.2,entry_amount);EMISSION=mix(EMISSION,cave_fill_light(entry_base,entry_mapped),entry_amount);
   AO=mix(AO,.08,entry_amount);AO_LIGHT_AFFECT=0.0;
   NORMAL=normalize((VIEW_MATRIX*vec4(normalize(mix(entry_previous,entry_mapped,entry_amount)),0)).xyz);
  }
 }
""" + "\n";
    private const string HiveBlend = "\n" + """
 if(debug_view==0 && ground_debug==0 && cliff_normal_debug==0){
  float entry_amount=smoothstep(1.0,10.0,cave_entry_depth);
  AO=mix(AO,.08,entry_amount);AO_LIGHT_AFFECT=0.0;EMISSION=mix(EMISSION,ALBEDO*(.72+.16*clamp(n.y,-1.0,1.0)),entry_amount);
 }
""" + "\n";
}
