using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Blobs;

namespace PredatorIsle.Checks;

/// <summary>Atlas continuity, relief separation and the real material control contract.</summary>
internal static class BlobMaterialChecks
{
    internal static void Run(Action<bool,string> require,byte[][]? suppliedPatterns=null)
    {
        var patterns=suppliedPatterns??BlobTissueLibrary.Build();
        int n=BlobTissueLibrary.Resolution,count=n*n;
        require(patterns.Sum(p=>(long)p.Length)<=6*1024*1024,"Shared tissue atlas exceeded its fixed CPU pixel budget");
        var relief=new double[BlobTissueLibrary.Families];
        for(int layer=0;layer<patterns.Length;layer++)
        {
            var pixels=patterns[layer];double meanX=0,meanY=0,amplitude=0,maxSlope=0;
            int wet=0,dry=0;
            for(int i=0;i<pixels.Length;i+=4)
            {
                double x=pixels[i]/127.5-1,y=pixels[i+1]/127.5-1;
                meanX+=x;meanY+=y;amplitude+=(Math.Abs(x)+Math.Abs(y))*.5;
                maxSlope=Math.Max(maxSlope,Math.Max(Math.Abs(x),Math.Abs(y)));
                if(pixels[i+3]>166)wet++;
                if(pixels[i+3]<38)dry++;
            }
            require(maxSlope<=.85,$"Tissue layer {layer} contains an unbounded encoded slope");
            require(Math.Abs(meanX/count)<.035&&Math.Abs(meanY/count)<.035,$"Tissue layer {layer} has a directional normal bias");
            relief[layer%BlobTissueLibrary.Families]+=amplitude/count;
            // Compare the wrapped pixel step against ordinary neighboring
            // steps. This catches a discontinuous seam without demanding
            // identical edge pixels (they are one sample apart on a tile).
            for(int channel=0;channel<4;channel++)
            {
                double seam=0,interior=0;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    int i=(y*n+x)*4+channel;
                    if(x<n-1)interior+=Math.Abs(pixels[i]-pixels[i+4]);
                    if(y<n-1)interior+=Math.Abs(pixels[i]-pixels[i+n*4]);
                }
                for(int k=0;k<n;k++)
                {
                    seam+=Math.Abs(pixels[k*n*4+channel]-pixels[(k*n+n-1)*4+channel]);
                    seam+=Math.Abs(pixels[k*4+channel]-pixels[((n-1)*n+k)*4+channel]);
                }
                seam/=2*n*255.0;interior/=2*n*(n-1)*255.0;
                require(seam<=interior*3.8+.012,$"Tissue layer {layer}, channel {channel} has a visible wrap seam ({seam:F4} vs {interior:F4})");
            }
            if(layer%BlobTissueLibrary.Families==9)
                require(dry>count*.12&&wet>count*.01&&wet<count*.65,$"Liquid film layer {layer} does not distinguish exposed tissue from pooled mucus");
        }
        double folded=(relief[0]+relief[7])*.5;
        require(relief[2]<folded*.80,"Thin vascular membranes have the same bump relief as folded exterior tissue");
        require(relief[9]<folded*.95,"Liquid film inflates the normal field more than its folded substrate");
        Console.WriteLine($"BLOB_MATERIAL_RELIEF folded={folded:F4} membrane={relief[2]:F4} film={relief[9]:F4}");
    }

    internal static void CheckShaderControls(Action<bool,string> require)
    {
        string[] controls={"tissue_patterns","tissue_maps_ready","tissue_unit","tissue_variant_seed","roughness_scale","vein_visibility","microdetail","translucency","surface_phase","surface_scale","detail_quality"};
        foreach(string name in new[]{"blob_organism","blob_membrane","blob_veil"})
        {
            using var shader=GD.Load<Shader>($"res://shaders/{name}.gdshader");
            if(shader is null){require(false,$"Material shader {name} failed to load");continue;}
            var uniforms=new HashSet<string>(shader.GetShaderUniformList().Select(u=>u.AsGodotDictionary()["name"].AsString()));
            foreach(string control in controls)
                require(uniforms.Contains(control),$"Material shader {name} ignores the shared {control} control");
        }
    }
}
