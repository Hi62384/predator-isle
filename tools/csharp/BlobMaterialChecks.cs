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
        CheckMicroAtlas(require);
        CheckMixture(require);
        CheckBoundedSeat(require);
        CheckProjectionIntervals(require);
        var patterns=suppliedPatterns??BlobTissueLibrary.Build();
        int n=BlobTissueLibrary.Resolution,count=n*n;
        require(patterns.Sum(p=>(long)p.Length)<=6*1024*1024,"Shared tissue atlas exceeded its fixed CPU pixel budget");
        var relief=new double[BlobTissueLibrary.Families];
        for(int layer=0;layer<patterns.Length;layer++)
        {
            var pixels=patterns[layer];double meanX=0,meanY=0,amplitude=0,maxSlope=0,across=0,along=0;
            int wet=0,dry=0,furrows=0;
            for(int i=0;i<pixels.Length;i+=4)
            {
                double x=pixels[i]/127.5-1,y=pixels[i+1]/127.5-1;
                meanX+=x;meanY+=y;amplitude+=(Math.Abs(x)+Math.Abs(y))*.5;
                across+=Math.Abs(x);along+=Math.Abs(y);
                maxSlope=Math.Max(maxSlope,Math.Max(Math.Abs(x),Math.Abs(y)));
                if(pixels[i+3]>166)wet++;
                if(pixels[i+3]<38)dry++;
                if(pixels[i+3]>127)furrows++;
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
            if(layer%BlobTissueLibrary.Families==0)
            {
                require(across>along*1.25,$"Exterior tissue layer {layer} lost its longitudinal fold direction");
                require(furrows>count*.005&&furrows<count*.35,$"Exterior tissue layer {layer} has no narrow separated interbundle furrows");
            }
        }
        double folded=(relief[0]+relief[7])*.5;
        require(relief[2]<folded*.80,"Thin vascular membranes have the same bump relief as folded exterior tissue");
        require(relief[9]<folded*.95,"Liquid film inflates the normal field more than its folded substrate");
        Console.WriteLine($"BLOB_MATERIAL_RELIEF folded={folded:F4} membrane={relief[2]:F4} film={relief[9]:F4}");
    }

    private static void CheckMixture(Action<bool,string> require)
    {
        var a=new Vector2(0,.35f);var a2=new Vector2(3,.25f);
        var b=new Vector2(3,.75f);var b2=new Vector2(0,.25f);
        var c=new Vector2(3,.55f);var c2=new Vector2(0,.5f);
        var sample=BlobMaterialMix.Triangle(a,a2,b,b2,c,c2,new Vector3(.25f,.50f,.25f));
        require(sample.Primary.X==3&&sample.Secondary.X==0&&Math.Abs(sample.Secondary.Y-.4375f)<.00001f&&Math.Abs(sample.Primary.Y-.60f)<.00001f,
            "Triangle collar sampling did not blend real anatomical mixtures and wetness");
        var seam=BlobMaterialMix.Blend(new Vector2(5,.9f),new Vector2(5,0),sample.Primary,sample.Secondary,1);
        require(seam.Primary==sample.Primary&&seam.Secondary==sample.Secondary,"A fully seated root retained its unrelated material");
        var blend=BlobMaterialMix.Blend(a,a2,b,b2,.5f);
        require(Math.Abs(blend.Secondary.Y-.5f)<.00001f&&Math.Abs(blend.Primary.Y-.55f)<.00001f,"Transition material lost its intermediate mixture");
    }
    private static void CheckBoundedSeat(Action<bool,string> require)
    {
        using var data=new Godot.Collections.Dictionary
        {
            ["vertices"]=new[]{Vector3.Zero,Vector3.Right,Vector3.Up},
            ["normals"]=new[]{Vector3.Back,Vector3.Back,Vector3.Back},
            ["indices"]=new[]{0,1,2},
            ["feature_ids"]=new[]{0,0,0},
            ["colors"]=new[]{Colors.White,Colors.White,Colors.White},
            ["uvs"]=new[]{new Vector2(0,.5f),new Vector2(3,.7f),new Vector2(3,.6f)},
            ["uvs2"]=new[]{new Vector2(3,.25f),new Vector2(0,.25f),new Vector2(0,.5f)}
        };
        using var surface=new BlobSurfaceAttachments();surface.configure(data,1);
        foreach(var point in new[]{new Vector3(.2f,.2f,.1f),new Vector3(-.04f,.7f,0),new Vector3(.7f,.7f,-.1f),new Vector3(4,3,2)})
        {
            using var exact=surface.nearest(point);
            float distance=exact["distance"].AsSingle();
            using var within=surface.NearestWithin(point,distance+.001f);
            require(within.Count>0&&within["triangle"].AsInt32()==exact["triangle"].AsInt32()&&
                within["point"].AsVector3().DistanceTo(exact["point"].AsVector3())<.00001f&&
                within["material_uv2"].AsVector2()==exact["material_uv2"].AsVector2(),"Bounded collar query changed the exact supporting material");
            using var outside=surface.NearestWithin(point,distance*.5f);
            require(outside.Count==0,"Bounded collar query accepted a distant support");
        }
    }
    private static void CheckProjectionIntervals(Action<bool,string> require)
    {
        // Two closed slabs separated by an empty chamber: a module's collar
        // query must find the thin front slab rather than cross the void.
        var vertices=new List<Vector3>();var normals=new List<Vector3>();var indices=new List<int>();
        void Slab(float low,float high)
        {
            int first=vertices.Count;
            foreach(float z in new[]{low,high})foreach(var xy in new[]{new Vector2(-1,-1),new Vector2(1,-1),new Vector2(1,1),new Vector2(-1,1)})
            {vertices.Add(new Vector3(xy.X,xy.Y,z));normals.Add(new Vector3(xy.X,xy.Y,z==high?1:-1).Normalized());}
            foreach(int i in new[]{4,6,5,4,7,6,0,1,2,0,2,3,1,5,6,1,6,2,0,3,7,0,7,4,3,2,6,3,6,7,0,4,5,0,5,1})indices.Add(first+i);
        }
        Slab(-.8f,-.6f);Slab(.1f,.12f);
        using var mesh=new Godot.Collections.Dictionary
        {
            ["vertices"]=vertices.ToArray(),["normals"]=normals.ToArray(),["indices"]=indices.ToArray(),
            ["feature_ids"]=new int[vertices.Count],["colors"]=Enumerable.Repeat(Colors.White,vertices.Count).ToArray(),
            ["uvs"]=new Vector2[vertices.Count],["uvs2"]=new Vector2[vertices.Count]
        };
        var projection=new BlobModuleProjection(new BlobModuleProjection.Source(mesh),Vector3.Zero,Vector3.One,Basis.Identity);
        foreach(var point in new[]{Vector2.Zero,new Vector2(.1f,.2f),new Vector2(-.7f,.4f)})
        {
            require(projection.Interior(point,out var surface,out float rear)&&Math.Abs(surface.Z-.12f)<.00001f&&Math.Abs(rear-.1f)<.00001f,
                "Module projection crossed a hollow chamber or mistook a shared front edge for the rear skin");
        }
        require(!projection.Interior(new Vector2(1.2f,0),out _,out _),"Module projection invented support outside a thin body");
    }
    private static void CheckMicroAtlas(Action<bool,string> require)
    {
        var atlas=BlobTissueLibrary.BuildMicro();
        int n=BlobTissueLibrary.MicroResolution;
        require(n==512&&atlas.Length==2&&atlas.All(p=>p.Length==n*n*4)&&atlas.Sum(p=>p.Length)<=2*1024*1024,
            "Close-range tissue atlas lost its native resolution or bounded allocation");
        require(!atlas[0].SequenceEqual(atlas[1]),"Microstructure variants are identical");
        foreach(var pixels in atlas)
        {
            double slope=0;int recesses=0,contrast=0;
            for(int i=0;i<pixels.Length;i+=4)
            {
                double x=pixels[i]/127.5-1,y=pixels[i+1]/127.5-1;
                slope+=Math.Abs(x)+Math.Abs(y);
                if(pixels[i+3]>100)recesses++;
                if(pixels[i+2]<94||pixels[i+2]>162)contrast++;
            }
            require(slope/(n*n)>.035&&recesses>n*n/100&&contrast>n*n/100,"Microstructure is flat or lacks fine biological contrast");
            for(int c=0;c<4;c++)
            {
                double seam=0,interior=0;
                for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                {
                    int i=(y*n+x)*4+c;
                    if(x+1<n)interior+=Math.Abs(pixels[i]-pixels[i+4]);
                    if(y+1<n)interior+=Math.Abs(pixels[i]-pixels[i+n*4]);
                }
                for(int k=0;k<n;k++)
                {
                    seam+=Math.Abs(pixels[k*n*4+c]-pixels[(k*n+n-1)*4+c]);
                    seam+=Math.Abs(pixels[k*4+c]-pixels[((n-1)*n+k)*4+c]);
                }
                require(seam/(2*n)<=interior/(2*n*(n-1))*3.8+3.06,"Micro-tissue has a tile edge discontinuity");
            }
        }
    }
    internal static void CheckShaderControls(Action<bool,string> require)
    {
        string[] controls={"tissue_patterns","tissue_maps_ready","micro_tissue_patterns","micro_tissue_ready","hydration_level","tissue_unit","tissue_variant_seed","roughness_scale","vein_visibility","microdetail","fold_visibility","translucency","surface_phase","surface_scale","detail_quality"};
        foreach(string name in new[]{"blob_organism","blob_membrane","blob_veil"})
        {
            using var shader=GD.Load<Shader>($"res://shaders/{name}.gdshader");
            if(shader is null){require(false,$"Material shader {name} failed to load");continue;}
            var uniforms=new HashSet<string>(shader.GetShaderUniformList().Select(u=>u.AsGodotDictionary()["name"].AsString()));
            foreach(string control in controls)
                require(uniforms.Contains(control),$"Material shader {name} ignores the shared {control} control");
        }
    }

    internal static void CheckRuntimeBindings(BlobOrganism actor,Action<bool,string> require)
    {
        var dna=actor.anatomy["dna"].AsGodotDictionary();
        var controls=dna["controls"].AsGodotDictionary();
        float expectedFolds=dna["profile"].AsString()=="smooth_mimic"?0:Math.Clamp(controls["folds"].AsSingle(),0,1);
        require(actor.materials.Count>0,"A configured organism has no tissue materials");
        foreach(var material in actor.materials)
        {
            if(DisplayServer.GetName()!="headless")require(material.GetShaderParameter("micro_tissue_ready").AsBool(),"Material did not receive the close-range texture atlas");
            require(Math.Abs(material.GetShaderParameter("fold_visibility").AsSingle()-expectedFolds)<.0001f,"Tissue material does not honor smooth-profile or explicit fold visibility");
            foreach(var pair in new[]{("hydration_level","wetness"),("roughness_scale","roughness"),("vein_visibility","veins"),("microdetail","microdetail"),("translucency","translucency")})
                require(Math.Abs(material.GetShaderParameter(pair.Item1).AsSingle()-controls[pair.Item2].AsSingle())<.0001f,$"Tissue material lost the {pair.Item2} control binding");
        }
    }

    internal static void CheckRegionalFolds(Action<bool,string> require)
    {
        using var controls=new Godot.Collections.Dictionary
        {
            ["veins"]=1.0,["detail"]=1.0,["sacs"]=1.0,["lattice"]=1.0,["cavities"]=1.0,["folds"]=1.0
        };
        using var dna=new Godot.Collections.Dictionary{["size"]=1.0,["surface_phase"]=Vector3.Zero,["controls"]=controls};
        using var feature=new Godot.Collections.Dictionary
        {
            ["feature_type"]="primary_mass",["radii"]=Vector3.One,["center"]=Vector3.Zero,["fold_strength"]=1.0
        };
        using var features=new Godot.Collections.Array{feature};
        var field=new BlobRegionalSurface(dna,features);
        var folded=field.Sample(Vector3.Right);
        require(folded.W>.35f&&folded.Y==0&&folded.Z==0,"An anatomical fold lacks connective material or gains unrelated pores/pustules");
        require(field.Sample(Vector3.Right*4).W==0,"Connective material leaks beyond the folded lobe");
        controls["folds"]=0.0;
        require(new BlobRegionalSurface(dna,features).Sample(Vector3.Right).W==0,"Disabling folds leaves connective material on the lobe");
        controls["folds"]=1.0;controls["detail"]=0.0;
        require(new BlobRegionalSurface(dna,features).Sample(Vector3.Right).W==0,"Disabling detail leaves cosmetic fold material on the lobe");
        controls["detail"]=1.0;feature.Remove("fold_strength");
        require(new BlobRegionalSurface(dna,features).Sample(Vector3.Right).W==0,"An explicitly smooth lobe gains blanket connective material");
        feature["feature_type"]="porous_mantle";
        var porousField=new BlobRegionalSurface(dna,features);
        var border=porousField.Sample(Vector3.Right*1.45f);
        require(porousField.Sample(Vector3.Zero).Z>.8f&&border.Z==0&&border.W>.05f,"Porous pigment spills beyond its mantle or loses its broad connective border");
    }
}
