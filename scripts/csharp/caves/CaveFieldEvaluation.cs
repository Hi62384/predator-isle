using Godot;
using System;
using System.Collections.Generic;
using D = Godot.Collections.Dictionary;
using static PredatorIsle.Caves.CaveField;

namespace PredatorIsle.Caves;

internal static class CaveFieldEvaluation
{
    // Erosion rounds the joins of independently formed volumes and retained
    // beds. Blend only the two nearest distances: unlike an accumulating
    // smooth union, its result is order-independent and the displacement is
    // bounded by width/4 regardless of how many formations overlap.
    internal const double NaturalFilletWidth = 2.0;
    internal const double NaturalFilletBound = NaturalFilletWidth * .25;
    private static double FilletMinimum(double a, double b)
    {
        if (!double.IsFinite(a) || !double.IsFinite(b)) return Math.Min(a, b);
        double h = Math.Max(NaturalFilletWidth - Math.Abs(a - b), 0);
        return Math.Min(a, b) - h * h / (4 * NaturalFilletWidth);
    }
    private static double FilletMaximum(double a, double b) => -FilletMinimum(-a, -b);
    /// <summary>Conservative sign-only evaluation for skipped GPU cubes.
    /// The exact projection and roof/depth tests are retained. Wall noise and
    /// style offsets have known bounded amplitudes. For the power arches
    /// (p >= 2), max(|x|,|y|) <= Lp <= Euclidean; a generous relative margin
    /// rejects uncertain near-surface arithmetic instead of trusting a GPU sign.
    /// Returns null whenever these bounds cannot determine the canonical sign.</summary>
    private static double VolumeDistance(Vector3 point,Vector3 a,Vector3 b,Vector2 radius,CaveErosionPlan.CrossSection section=default)
    {
        var scale=new Vector3(radius.X,radius.Y,radius.X);
        var q=(point-a)/scale;var axis=(b-a)/scale;
        return section.Distance(q,axis,Math.Min(radius.X,radius.Y));
    }

    internal static bool? CertifySign(CaveField f,Vector3 point,double ground,double? top=null)
    {
        if(!CaveField.SafePoint(point))return false;
        if(top.HasValue)
        {
            if(!double.IsFinite(top.Value))return false;
            if((float)(top.Value-point.Y)<0)
            {
                // Exposed finite walking benches may retain rock above
                // the unmodified terrain height. Use the canonical scalar.
                if(f.StratigraphyEnabled && f.TryGetBin(f.bin_cell(point),out var topFeatures))
                    foreach(int feature in topFeatures)if(f.Kinds[feature]==6)return null;
                return true;
            }
            if(f is PortalCaveField { RoundEntrance: true } &&
                top.Value - point.Y < PortalCaveField.EntranceFillet)return null;
        }
        if(!f.TryGetBin(f.bin_cell(point),out var features))return false;
        // Bound the complete CSG algebra: geological subtraction, ordinary
        // openings and protected support may share the same spatial bin.
        foreach(int feature in features)
            if(f.Kinds[feature] is 5 or 6 or 7 || f.Kinds[feature]==4 && f.Styles[feature]>=8||
                CavePassageProfile.RockArch(f.Kinds[feature],f.Styles[feature]))
                return CertifyGeologicalSign(f,point,ground,features);
        if(!double.IsFinite(ground))return false;
        double depth=ground-point.Y;
        double depthViolation=CaveDepthLimit.Violation(ground,point.Y,f.maximum_depth);
        if(depthViolation>=0)return false;
        const double margin=.0001;
        // Anything extremely close to a depth constraint takes the original
        // scalar path (including float-cast signed-zero behavior).
        bool closedAllowed=depth>f.minimum_roof;
        bool openingAllowed=f.opening_rock_cover<=0||depth>f.opening_rock_cover;
        if(!closedAllowed&&!openingAllowed)return false;
        bool floorReliefPossible=false;
        if(f.floor_relief.Count>0)
            foreach(int feature in features)
                if(f.Kinds[feature]==2&&Math.Abs((double)point.Y-f.Begins[feature].Y)<=5)
                {floorReliefPossible=true;break;}
        bool uncertain=false;
        foreach(int feature in features)
        {
            int kind=f.Kinds[feature];if(kind==3)return null;bool opening=kind==1;
            if(opening?!openingAllowed:!closedAllowed)continue;
            var a=f.Begins[feature];var b=f.Ends[feature];var size=f.Dimensions[feature];
            if(kind==4)
            {
                double d=VolumeDistance(point,a,b,size);
                if(d-.12>margin)continue;
                if(d+.12<-margin&&depthViolation < -margin&&depth-f.minimum_roof>margin)return true;
                uncertain=true;continue;
            }
            double floorY=a.Y,radius;
            if(kind==2)radius=new Vector2(point.X-a.X,point.Z-a.Z).Length();
            else
            {
                var ab=f.Directions[feature];var q=new Vector2(point.X-a.X,point.Z-a.Z);
                double along=q.Dot(ab)/f.SpanSquared[feature],t=Math.Clamp(along,0,1);
                radius=(q-ab*(float)t).Length();floorY=Lerp(a.Y,b.Y,along);
                if(f.continuous_route_floors)
                {
                    if(along<0&&double.IsFinite(f.EndpointGrades[feature*2]))
                        floorY=a.Y+along*f.SpanLength[feature]*f.EndpointGrades[feature*2];
                    else if(along>1&&double.IsFinite(f.EndpointGrades[feature*2+1]))
                        floorY=b.Y+(along-1)*f.SpanLength[feature]*f.EndpointGrades[feature*2+1];
                }
            }
            double y=point.Y-floorY;
            if(!double.IsFinite(y)||!double.IsFinite(radius)){uncertain=true;continue;}
            if(y<=0)continue; // the flat floor alone guarantees rock
            double radial=radius/size.X,vertical=(y-f.ArchCenter[feature])/f.ArchHeight[feature],
                scale=f.ArchScale[feature];
            if(!double.IsFinite(radial)||!double.IsFinite(vertical)||!double.IsFinite(scale)||scale<=0)
            {uncertain=true;continue;}
            int rawStyle=f.Styles[feature];
            int style=rawStyle%8;
            // Deformation only expands a closed geological sweep, by no
            // more than three metres in any coordinate. Keep the sign test
            // conservative even when it cannot resolve the boundary exactly.
            double deformation=rawStyle>=8?2.8*scale/Math.Max(size.X,f.ArchHeight[feature]):0;
            double lower,upper;
            if(style is 1 or 2 or 3 or 5)
            {
                double r=Math.Abs(radial),v=Math.Abs(vertical);
                // Loosen the mathematical norm bounds enough to cover
                // ordinary double pow/sqrt rounding at all supported sizes.
                double lo=Math.Max(r,v),hi=Math.Sqrt(r*r+v*v);
                lower=(lo-1)*scale-margin*(1+lo*scale);
                upper=(hi-1)*scale+margin*(1+hi*scale);
            }
            else
            {
                // Identical float-vector norm to the canonical evaluator.
                double arch=(new Vector2((float)radial,(float)vertical).Length()-1.0)*scale;
                lower=upper=arch;
            }
            double shift=style==7?.65:style==3?.24:(style is 2 or 4) ? .12 : 0;
            if(double.IsFinite(lower)&&lower-shift-.12-deformation>margin)continue;
            bool floorUnknown=kind==2&&floorReliefPossible;
            bool depthSafe=depthViolation < -margin&&
                (opening?f.opening_rock_cover<=0||depth-f.opening_rock_cover>margin:depth-f.minimum_roof>margin);
            if(!floorUnknown&&depthSafe&&y>margin&&double.IsFinite(upper)&&upper+.12<-margin)return true;
            uncertain=true;
        }
        return uncertain?null:false;
    }

    private static bool? CertifyGeologicalSign(CaveField f,Vector3 point,double ground,IReadOnlyList<int> features)
    {
        if(!double.IsFinite(ground))return false;
        const double margin=.0001;
        double low=Far,high=Far,rockLow=double.PositiveInfinity,rockHigh=double.PositiveInfinity,
            closedLow=Far,closedHigh=Far,openingLow=Far,openingHigh=Far,naturalOpeningLow=Far,naturalOpeningHigh=Far,support=double.NegativeInfinity;
        double sculptedLow=double.PositiveInfinity,sculptedHigh=double.PositiveInfinity;
        bool floorReliefPossible=false;
        if(f.floor_relief.Count>0)
            foreach(int feature in features)
                if(f.Kinds[feature]==2&&Math.Abs(point.Y-f.Begins[feature].Y)<=5){floorReliefPossible=true;break;}
        foreach(int feature in features)
        {
            int kind=f.Kinds[feature];if(kind==3)return null;
            var a=f.Begins[feature];var b=f.Ends[feature];var size=f.Dimensions[feature];
            bool sculptedVolume=CavePassageProfile.RockVolume(kind,f.Styles[feature]);
            bool natural=kind is 4 or 5 or 7 && f.Styles[feature]>=8&&!sculptedVolume;
            if(sculptedVolume)
            {
                double d=VolumeDistance(point,a,b,size);
                double sculptedSlack=Math.Min(size.X,size.Y)*CavePassageProfile.VolumeNoiseBound+.122;
                sculptedLow=Math.Min(sculptedLow,d-sculptedSlack);sculptedHigh=Math.Min(sculptedHigh,d+sculptedSlack);
                continue;
            }
            if(kind is not (4 or 5 or 7))
            {
                double radius,floor=a.Y;
                if(kind==2)radius=new Vector2(point.X-a.X,point.Z-a.Z).Length();
                else
                {
                    var q=new Vector2(point.X-a.X,point.Z-a.Z);var direction=f.Directions[feature];
                    double along=q.Dot(direction)/f.SpanSquared[feature];
                    radius=(q-direction*(float)Math.Clamp(along,0,1)).Length();floor=Lerp(a.Y,b.Y,along);
                    if(f.continuous_route_floors)
                    {
                        if(along<0&&double.IsFinite(f.EndpointGrades[feature*2]))floor=a.Y+along*f.SpanLength[feature]*f.EndpointGrades[feature*2];
                        else if(along>1&&double.IsFinite(f.EndpointGrades[feature*2+1]))floor=b.Y+(along-1)*f.SpanLength[feature]*f.EndpointGrades[feature*2+1];
                    }
                }
                double y=point.Y-floor;
                if(kind==6)support=Math.Max(support,-Math.Max(radius-size.X,Math.Max(y,-SupportThickness-y)));
                if(CavePassageProfile.Aperture(kind,f.Styles[feature]))
                {
                    bool room=CavePassageProfile.RockArch(kind,f.Styles[feature]);
                    CavePassageProfile.Bounds(radius,y,size,out double passageLow,out double passageHigh,room);
                    if(room)
                    {
                        if(kind==2&&floorReliefPossible)passageHigh=double.PositiveInfinity;
                        sculptedLow=Math.Min(sculptedLow,passageLow);sculptedHigh=Math.Min(sculptedHigh,passageHigh);
                    }
                    else{closedLow=Math.Min(closedLow,passageLow);closedHigh=Math.Min(closedHigh,passageHigh);}
                    continue;
                }
                double radial=radius/size.X,vertical=(y-f.ArchCenter[feature])/f.ArchHeight[feature],scale=f.ArchScale[feature];
                if(!double.IsFinite(radial)||!double.IsFinite(vertical)||!double.IsFinite(scale)||scale<=0)return null;
                int rawStyle=f.Styles[feature],style=rawStyle%8;
                double lower,upper;
                if(style is 1 or 2 or 3 or 5)
                {
                    double lo=Math.Max(Math.Abs(radial),Math.Abs(vertical)),hi=Math.Sqrt(radial*radial+vertical*vertical);
                    lower=(lo-1)*scale-margin*(1+lo*scale);upper=(hi-1)*scale+margin*(1+hi*scale);
                }
                else lower=upper=(new Vector2((float)radial,(float)vertical).Length()-1.0)*scale;
                double shift=style==7?.65:style==3?.24:(style is 2 or 4)?.12:0;
                double deformation=rawStyle>=8?2.8*scale/Math.Max(size.X,f.ArchHeight[feature]):0;
                double featureLow=Math.Max(-y,lower-shift-.12-deformation),featureHigh=Math.Max(-y,upper+.12);
                // Biome floor relief only adds rock, but its upper extent is
                // not estimated by this proof. Keep those near-floor samples
                // uncertain without disabling every mixed geological bin.
                if(kind==2&&floorReliefPossible)featureHigh=double.PositiveInfinity;
                if(kind==1){openingLow=Math.Min(openingLow,featureLow);openingHigh=Math.Min(openingHigh,featureHigh);}
                else{closedLow=Math.Min(closedLow,featureLow);closedHigh=Math.Min(closedHigh,featureHigh);}
                continue;
            }
            double distance=VolumeDistance(point,a,b,size,natural?f.GeologicalSections[feature]:default);
            // Scaled Euclidean distance is 1-Lipschitz; the warp has a proven
            // 3D displacement bound. Include wall modulation and float error.
            // Section validation permits a squared-normal error of .002.
            // Its maximum gradient is therefore below 1.001, not exactly 1.
            double slack=(natural?CaveGeologicalSurface.DistanceBound*1.001:0)+.12+.002;
            if(kind==5)
            {
                rockLow=Math.Min(rockLow,distance-slack);rockHigh=Math.Min(rockHigh,distance+slack);
            }
            else if(kind==7)
            {
                naturalOpeningLow=Math.Min(naturalOpeningLow,Math.Max(-Far,distance-slack));
                naturalOpeningHigh=Math.Min(naturalOpeningHigh,Math.Max(-Far,distance+slack));
            }
            else if(natural)
            {
                low=Math.Min(low,Math.Max(-Far,distance-slack));high=Math.Min(high,Math.Max(-Far,distance+slack));
            }
            else{closedLow=Math.Min(closedLow,distance-slack);closedHigh=Math.Min(closedHigh,distance+slack);}
        }
        // A nearest-two smooth union lowers either minimum by at most k/4;
        // smooth subtraction raises the final maximum by at most k/4.
        // Keep these intervals conservative without doing the expensive warp.
        low=Math.Max(-Far,low-NaturalFilletBound);
        rockLow-=NaturalFilletBound;
        low=Math.Max(low,-rockHigh);
        high=Math.Max(high,-rockLow)+(double.IsFinite(rockHigh)?NaturalFilletBound:0);
        double basal=CaveGeologicalSurface.BasalDistance(point,f.maximum_depth,f.GeologicalSeed);
        naturalOpeningLow=Math.Max(Math.Max(-Far,naturalOpeningLow-NaturalFilletBound),Math.Max(-rockHigh,basal));
        naturalOpeningHigh=Math.Max(naturalOpeningHigh,-rockLow)+(double.IsFinite(rockHigh)?NaturalFilletBound:0);
        naturalOpeningHigh=Math.Max(naturalOpeningHigh,basal);
        openingLow=Math.Min(openingLow,naturalOpeningLow);openingHigh=Math.Min(openingHigh,naturalOpeningHigh);
        low=Math.Max(low,basal);high=Math.Max(high,basal);
        if(f.StratigraphyEnabled)
        {
            double material=CaveStratigraphy.RetainedDistance(point,f.GeologicalSeed);
            low=Math.Max(low,material);high=Math.Max(high,material);
        }
        if(double.IsFinite(sculptedLow))
        {
            // Two nearest sculpted cavities and the connector merge may
            // lower the union by at most two bounded fillet offsets.
            closedLow=Math.Min(closedLow,sculptedLow-NaturalFilletBound)-NaturalFilletBound;
            closedHigh=Math.Min(closedHigh,sculptedHigh);
        }
        double depth=ground-point.Y,roof=f.minimum_roof-depth;
        closedLow=Math.Max(Math.Min(closedLow,low),roof);closedHigh=Math.Max(Math.Min(closedHigh,high),roof);
        if(f.opening_rock_cover>0)
        {openingLow=Math.Max(openingLow,f.opening_rock_cover-depth);openingHigh=Math.Max(openingHigh,f.opening_rock_cover-depth);}
        double boundary=Math.Max(support,CaveDepthLimit.Violation(ground,point.Y,f.maximum_depth));
        low=Math.Max(Math.Min(closedLow,openingLow),boundary);high=Math.Max(Math.Min(closedHigh,openingHigh),boundary);
        if(low>.0001)return false;
        if(high<-.0001)return true;
        return null;
    }

    // Negative values are open air. The rock separating the two levels
    // widens at the abutments and arches upward over the lower crossing.
    private static double Vault(Vector3 p,Vector3 floor,double span,out double retainedRock)
    {
        double angle=Math.Sin(floor.X*.031+floor.Z*.013)*Math.PI;
        double dx=p.X-floor.X,dz=p.Z-floor.Z;
        double x=dx*Math.Cos(angle)+dz*Math.Sin(angle),z=dz*Math.Cos(angle)-dx*Math.Sin(angle), y=p.Y-floor.Y;
        double phase=floor.X*.043;
        double shoulder=Math.Sin(z*.089+phase)*3.1+Math.Sin(x*.14+y*.16)*1.7;
        double r=Math.Sqrt(Math.Pow((x+shoulder)/(.84*span),2)+Math.Pow((z-3*Math.Sin(x*.073))/span,2));
        // A sloping perimeter bench climbs to both bridgeheads from the lower floor.
        double approach=Smooth(.38,.78,Math.Abs(x)/span);
        double ledge=(18+.055*x)*approach+7*Smooth(.55,.95,r)*(1-approach);
        ledge+=1.8*Math.Sin(z*.13+phase)*Smooth(.25,.75,r);
        double structure=Math.Sin(phase);
        // A stepped bedding plane makes a second walkable shelf in deeper bowls.
        if(structure>.35)ledge+=7*Smooth(.19,.54,z/span)*Smooth(.3,.72,r);
        double bed=ledge+2*Math.Sin(x*.12+phase)*Math.Cos(z*.074)+1.1*Math.Sin(z*.22);
        double roof=32+13*(1-r*r)+5*Math.Sin(x*.065+phase)+4*Math.Cos(z*.081);
        double flute=Math.Sin(x*.093-z*.11+y*.07+phase);
        double wall=(r-1)*span+3*Math.Sin(y*.25+x*.055)+2.2*Math.Cos(z*.21+y*.12)+3.6*flute*flute;
        roof-=3*Math.Abs(Math.Sin(x*.12+z*.07+phase))+2*Math.Sin(z*.19);
        double air=Math.Max(wall,Math.Max(bed-y,y-roof));
        double az=Math.Abs(x)/span;
        double axis=4*Math.Sin(x*.067+phase)+2.5*Math.Sin(x*.12+phase*.6);
        double deck=17+1.2*Math.Cos(x*.081)+x*.035;
        double soffit=deck-3.6-15*Math.Pow(Math.Min(1,az*1.5),2);
        double bank=Math.Abs(z-axis)-(3.3+6*az*az+1.1*Math.Cos(x*.17));
        double stone=Math.Max(bank,Math.Max(y-deck,soffit-y));
        if(structure>-.35 && structure<.35){
            // A buttress beneath the deck separates the two lower arches.
            double buttress=Math.Abs(x-5-2*Math.Sin(z*.13))-(3+5*Math.Pow(Math.Clamp((y-7)/13,-1,1),2));
            stone=Math.Min(stone,Math.Max(Math.Max(buttress,bank-2),y-deck));
        }else if(structure>=.35){
            // An oblique shelf splits off from the bridge and descends into the side wall.
            double run=Math.Clamp((x+17)/38,0,1);
            double fork=axis+run*run*27;
            double top=deck-6*run;
            double slab=Math.Max(Math.Abs(z-fork)-(3.4+2.8*run),Math.Max(y-top,top-4.8-y));
            stone=Math.Min(stone,Math.Max(slab,-18-x));
        }
        // Isolated remnants of the bedrock divide some chambers into aisles.
        // Their flared bases and crown merge with the bed and ceiling.
        int piers=(int)(1.5+1.49*Math.Sin(phase));
        for(int i=0;i<piers;i++){
            double px=span*(i==0 ? -.41 : .37)+2*Math.Sin(y*.09+phase);
            double pz=span*(i==0 ? .29 : -.32)+1.8*Math.Cos(y*.12+phase);
            double flare=4.2+6*Math.Pow(Math.Clamp(Math.Abs((y-19)/23),0,1),2);
            double pier=Math.Sqrt((x-px)*(x-px)*.72+(z-pz)*(z-pz)*1.55)-flare;
            stone=Math.Min(stone,pier);
        }
        retainedRock=Math.Min(-stone,-air);
        return Math.Max(air,-stone);
    }

    internal static double Evaluate(CaveField f,Vector3 point,ReadOnlySpan<int> features) => Evaluate(f,point,features,out _);

    // Even identifiers are void features; odd identifiers are their retained
    // rock/support constraints. Negative identifiers name world boundaries.
    // Meshing records this alongside the scalar to refine CSG crease crossings
    // without evaluating the field twice at every lattice point.
    internal static double Evaluate(CaveField f,Vector3 point,ReadOnlySpan<int> features,out int controller)
        => Evaluate(f,point,features,out controller,out _,out _);

    internal static double Evaluate(CaveField f,Vector3 point,ReadOnlySpan<int> features,out int controller,out double support,out int supportController)
    {
        controller=-1;support=double.NegativeInfinity;supportController=-1;
        int closedOwner=-1,geologicalOwner=-1,remnantOwner=-1,openingOwner=-1,naturalOpeningOwner=-1,retainedOwner=-1,supportOwner=-1;
        // Only an actual vault contributes a retained-rock constraint. A finite
        // sentinel flattened all ordinary deep chamber samples and normals.
        double closed = Far, geological = double.PositiveInfinity, secondGeological = double.PositiveInfinity,
            remnant = double.PositiveInfinity, secondRemnant = double.PositiveInfinity, opening = Far, floorOffset = 0,
            naturalOpening=double.PositiveInfinity,secondNaturalOpening=double.PositiveInfinity,
            retainedRock = double.NegativeInfinity, supportRock = double.NegativeInfinity;
        Vector3 deformed=default; bool hasDeformed=false;
        CavePassageProfile.Noise? passageNoise=null;
        double sculpted=double.PositiveInfinity,secondSculpted=double.PositiveInfinity;
        int sculptedOwner=-1;
        void MergeSculpted(double distance,int feature)
        {
            if(distance<sculpted){secondSculpted=sculpted;sculptedOwner=feature*2;}
            else secondSculpted=Math.Min(secondSculpted,distance);
            sculpted=Math.Min(sculpted,distance);
        }
        if (f.floor_relief.Count > 0)
            foreach (int feature in features)
                if (f.Kinds[feature] == 2 && Math.Abs((double)point.Y - f.Begins[feature].Y) <= 5)
                {
                    foreach (var pair in f.floor_relief) floorOffset = Math.Max(floorOffset, FloorRelief.Offset(f, point, pair.Value.AsDouble(), pair.Key.AsString()));
                    break;
                }
        double wall = Math.Sin(point.X * .71 + Math.Sin(point.Y * .23)) * Math.Sin(point.Z * .53 + point.Y * .41) * .12;
        foreach (int feature in features)
        {
            var a = f.Begins[feature]; var b = f.Ends[feature]; var size = f.Dimensions[feature]; double floorY = a.Y, radius;
            if(f.Kinds[feature]==3)
            {
                double vault=Vault(point,a,size.X,out var rock);
                if(vault<closed)closedOwner=feature*2;
                if(rock>retainedRock)retainedOwner=feature*2+1;
                closed=Math.Min(closed,vault);retainedRock=Math.Max(retainedRock,rock);continue;
            }
            if(f.Kinds[feature] is 4 or 5 or 7)
            {
                if(CavePassageProfile.RockVolume(f.Kinds[feature],f.Styles[feature]))
                {
                    double d=VolumeDistance(point,a,b,size)+wall;
                    if(f.PruneDistantFeatures&&d-Math.Min(size.X,size.Y)*CavePassageProfile.VolumeNoiseBound>=
                        Math.Max(closed,secondSculpted)+NaturalFilletWidth)continue;
                    passageNoise??=CavePassageProfile.At(point,f.GeologicalSeed);
                    MergeSculpted(d+CavePassageProfile.VolumeOffset(size,passageNoise.Value),feature);
                    continue;
                }
                bool natural=f.Styles[feature]>=8;
                if(natural && !hasDeformed){deformed=CaveGeologicalSurface.Warp(point,f.GeologicalSeed,f.StratigraphyEnabled);hasDeformed=true;}
                double distance=VolumeDistance(natural?deformed:point,a,b,size,natural?f.GeologicalSections[feature]:default)+wall;
                if(f.Kinds[feature]==5)
                {
                    if(distance<remnant){secondRemnant=remnant;remnantOwner=feature*2+1;}
                    else secondRemnant=Math.Min(secondRemnant,distance);
                    remnant=Math.Min(remnant,distance);
                }
                // A bounded negative band makes subtraction independent of omitted
                // distant remnants. Bounds include the complete positive band.
                else if(f.Kinds[feature]==7)
                {
                    distance=Math.Max(-Far,distance);
                    if(distance<naturalOpening){secondNaturalOpening=naturalOpening;naturalOpeningOwner=feature*2;}
                    else secondNaturalOpening=Math.Min(secondNaturalOpening,distance);
                    naturalOpening=Math.Min(naturalOpening,distance);
                }
                else if(natural)
                {
                    distance=Math.Max(-Far,distance);
                    if(distance<geological){secondGeological=geological;geologicalOwner=feature*2;}
                    else secondGeological=Math.Min(secondGeological,distance);
                    geological=Math.Min(geological,distance);
                }
                else
                {
                    if(distance<closed)closedOwner=feature*2;
                    closed=Math.Min(closed,distance);
                }
                continue;
            }
            if (f.Kinds[feature] == 2) radius = new Vector2(point.X - a.X, point.Z - a.Z).Length();
            else
            {
                var ab = f.Directions[feature]; var q = new Vector2(point.X - a.X, point.Z - a.Z); double along = q.Dot(ab) / f.SpanSquared[feature], t = Math.Clamp(along, 0, 1);
                radius = (q - ab * (float)t).Length(); floorY = Lerp(a.Y, b.Y, along);
                if (f.continuous_route_floors)
                {
                    if (along < 0 && double.IsFinite(f.EndpointGrades[feature * 2])) floorY = a.Y + along * f.SpanLength[feature] * f.EndpointGrades[feature * 2];
                    else if (along > 1 && double.IsFinite(f.EndpointGrades[feature * 2 + 1])) floorY = b.Y + (along - 1) * f.SpanLength[feature] * f.EndpointGrades[feature * 2 + 1];
                }
            }
            double y = point.Y - floorY;
            if(f.Kinds[feature]==6)
            {
                // Bounded retained support beneath an admitted walking
                // surface. This modifies only its narrow footprint; a route
                // cannot flatten the rest of a geological cavern.
                double stone=Math.Max(radius-size.X,Math.Max(y,-SupportThickness-y));
                if(-stone>supportRock)supportOwner=feature*2+1;
                supportRock=Math.Max(supportRock,-stone);
            }
            int rawStyle = f.Styles[feature];
            if(CavePassageProfile.Aperture(f.Kinds[feature],rawStyle))
            {
                bool room=CavePassageProfile.RockArch(f.Kinds[feature],rawStyle);
                CavePassageProfile.Bounds(radius,y,size,out double lower,out _,room);
                if(f.PruneDistantFeatures&&lower>=(room?Math.Max(closed,secondSculpted)+NaturalFilletWidth:closed))continue;
                passageNoise??=CavePassageProfile.At(point,f.GeologicalSeed);
                double passage=CavePassageProfile.Distance(radius,y,size,passageNoise.Value,room);
                if(room)
                {
                    if(f.Kinds[feature]==2&&floorOffset>0)passage=Math.Max(passage,-y+floorOffset);
                    MergeSculpted(passage,feature);
                }
                else
                {
                    if(passage<closed)closedOwner=feature*2;
                    closed=Math.Min(closed,passage);
                }
                continue;
            }
            int style = rawStyle%8;
            double deformationBound=rawStyle>=8?2.8*f.ArchScale[feature]/Math.Max(size.X,f.ArchHeight[feature]):0;
            double radial=radius/size.X,vertical=(y-f.ArchCenter[feature])/f.ArchHeight[feature];
            if(f.PruneDistantFeatures)
            {
                double best=f.Kinds[feature]==1?opening:closed;
                // Both the floor and a lower bound on the Lp arch must
                // improve the current union. All joints/folds and wall noise
                // are bounded; floor relief only increases the distance.
                if(-y>=best)continue;
                double norm=Math.Max(Math.Abs(radial),Math.Abs(vertical));
                double scale=f.ArchScale[feature];
                double slack=.001+.00001*(1+norm*scale);
                if(double.IsFinite(norm)&&(norm-1)*scale-.77-deformationBound-slack>=best)continue;
            }
            double arch;
            if (style is 1 or 2 or 3 or 5)
            {
                double exponent = style == 1 ? 4 : style == 2 ? 3.4 : style == 3 ? 2.8 : 2.5;
                arch = (Math.Pow(Math.Pow(Math.Abs(radial), exponent) + Math.Pow(Math.Abs(vertical), exponent), 1 / exponent) - 1) * f.ArchScale[feature];
            }
            else arch=(new Vector2((float)radial,(float)vertical).Length()-1.0)*f.ArchScale[feature];
            if (style is 2 or 3 or 4)
            {
                double joint = .5 + .5 * Math.Sin(point.Y * (style == 2 ? .61 : .19) + point.X * .013 + point.Z * .017);
                arch -= joint * (style == 3 ? .24 : .12) * Smooth(0, 1, y);
            }
            if (style == 7)
            {
                double phase = f.Kinds[feature] == 2 ? Math.Atan2((double)point.Z - a.Z, (double)point.X - a.X) * 9 : radius * .37 + point.X * .08 + point.Z * .11;
                double fold = .5 + .5 * Math.Sin(phase + y * .43 + Math.Sin(point.Y * .13) * .8); arch -= fold * fold * .65 * Smooth(1, 4, y);
            }
            double deformation=0;
            if(rawStyle>=8)
            {
                // Even the strongest permitted displacement cannot improve
                // this union; avoid evaluating noise for distant overlaps.
                double best=f.Kinds[feature]==1?opening:closed;
                if(f.PruneDistantFeatures && Math.Max(-y,arch+wall-deformationBound)>=best)continue;
                // Two oblique, slowly varying fields create coherent ledges
                // and recesses in the actual surface. The displacement fades
                // out at the protected floor; its bound is included in the
                // spatial index and sign/pruning calculations above.
                double broad=Math.Sin(point.X*.071+point.Y*.037+Math.Sin(point.Z*.029)*1.4)*
                    Math.Sin(point.Z*.057-point.Y*.041+Math.Sin(point.X*.021));
                double detail=Math.Sin(point.X*.21-point.Z*.13+point.Y*.17)*
                    Math.Sin(point.Z*.19+point.Y*.11);
                deformation=deformationBound*(.5+.35*broad+.15*detail)*Smooth(1,4,y);
            }
            double value = Math.Max(-y, arch + wall - deformation);
            if (floorOffset > 0 && f.Kinds[feature] == 2) value = Math.Max(value, -y + floorOffset);
            if(f.Kinds[feature]==1)
            {
                if(value<opening)openingOwner=feature*2;
                opening=Math.Min(opening,value);
            }
            else
            {
                if(value<closed)closedOwner=feature*2;
                closed=Math.Min(closed,value);
            }
        }
        geological=Math.Max(-Far,FilletMinimum(geological,secondGeological));
        remnant=FilletMinimum(remnant,secondRemnant);
        if(-remnant>geological)geologicalOwner=remnantOwner;
        geological=FilletMaximum(geological,-remnant);
        if(double.IsFinite(geological))
        {
            double basal=CaveGeologicalSurface.BasalDistance(point,f.maximum_depth,f.GeologicalSeed);
            if(basal>geological)geologicalOwner=-7;
            geological=Math.Max(geological,basal);
        }
        if(f.StratigraphyEnabled&&double.IsFinite(geological))
        {
            double material=CaveStratigraphy.RetainedDistance(point,f.GeologicalSeed);
            if(material>geological)geologicalOwner=-8;
            geological=Math.Max(geological,material);
        }
        naturalOpening=Math.Max(-Far,FilletMinimum(naturalOpening,secondNaturalOpening));
        if(-remnant>naturalOpening)naturalOpeningOwner=remnantOwner;
        naturalOpening=FilletMaximum(naturalOpening,-remnant);
        if(double.IsFinite(naturalOpening))
        {
            double basal=CaveGeologicalSurface.BasalDistance(point,f.maximum_depth,f.GeologicalSeed);
            if(basal>naturalOpening)naturalOpeningOwner=-7;
            naturalOpening=Math.Max(naturalOpening,basal);
        }
        if(naturalOpening<opening){opening=naturalOpening;openingOwner=naturalOpeningOwner;}
        if(double.IsFinite(sculpted))
        {
            double joined=FilletMinimum(sculpted,secondSculpted);
            if(joined<closed)closedOwner=sculptedOwner;
            closed=FilletMinimum(closed,joined);
        }
        if(geological<closed)closedOwner=geologicalOwner;
        closed=Math.Min(closed,geological);
        support=supportRock;supportController=supportOwner;
        if(Math.Min(closed,opening)>=Far)return Far;
        double ground=f.ground_height(point);if(!double.IsFinite(ground))return Far;
        double depth=ground-point.Y;
        if(f.opening_rock_cover>0)
        {
            double cover=f.opening_rock_cover-depth;
            if(cover>opening)openingOwner=-6;
            opening=Math.Max(opening,cover);
        }
        double roof=f.minimum_roof-depth;
        if(roof>closed)closedOwner=-2;
        closed=Math.Max(closed,roof);
        double result=Math.Min(closed,opening);
        controller=opening<closed?openingOwner:closedOwner;
        double boundary=CaveDepthLimit.Violation(ground,point.Y,f.maximum_depth);
        if(boundary>result)controller=-3;
        result=Math.Max(result,boundary);
        double rockConstraint=Math.Max(retainedRock,supportRock);
        if(rockConstraint>result)controller=supportRock>retainedRock?supportOwner:retainedOwner;
        result=Math.Max(rockConstraint,result);
        if(result>=Far)controller=-1;
        return Math.Min(Far,result);
    }
}

internal static class FloorRelief
{
    internal static double Wave(Vector3 point)
    {
        double x = point.X % 3840.0, z = point.Z % 3840.0; if (x < 0) x += 3840; if (z < 0) z += 3840;
        double phase = Math.Tau * (x * .6 + z * .8) / 24 + .4 * Math.Sin(Math.Tau * z / 96) * Math.Sin(Math.Tau * x / 120), u = .5 + .5 * Math.Sin(phase);
        return u * u * u * u;
    }
    internal static double Offset(CaveField f, Vector3 point, double strength, string biome)
    {
        if (strength <= 0 || !f.BiomeFields.TryGetValue(biome, out var field)) return 0;
        double admission = f.biome_admission(point); if (admission <= 0) return 0;
        double amount = 0, mask = 1;
        if (f.TryGetBin(f.bin_cell(point), out var features))
            foreach (int feature in features)
            {
                if(f.Kinds[feature] is 4 or 5 or 7)continue; // volumetric chimneys are not floor supports
                var a = f.Begins[feature]; var b = f.Ends[feature]; var q = new Vector2(point.X - a.X, point.Z - a.Z);
                double t = 0, distance = q.Length(), floorY = a.Y, width = f.Dimensions[feature].X;
                if (f.Kinds[feature] != 2)
                {
                    t = Math.Clamp(q.Dot(f.Directions[feature]) / f.SpanSquared[feature], 0, 1); distance = (q - f.Directions[feature] * (float)t).Length(); floorY = Lerp(a.Y, b.Y, t);
                }
                double vertical = 1 - Smooth(2, 4, Math.Abs(point.Y - floorY)); var weights = field[feature];
                double raw = Lerp(weights.X, weights.Y, t), support = 1 - Smooth(width * .6, width * .6 + 4, distance); amount = Math.Max(amount, raw * vertical * support);
                if (f.Kinds[feature] != 2) mask = Math.Min(mask, 1 - vertical + vertical * Smooth(width + 1, width + 4, distance));
            }
        foreach (var item in f._protected_shores)
        {
            var shore = item.AsGodotDictionary(); var center = shore["center"].AsVector3(); double radius = new Vector2(point.X - center.X, point.Z - center.Z).Length();
            double ring = Smooth(Num(shore, "inner") - 3, Num(shore, "inner"), radius) * (1 - Smooth(Num(shore, "outer"), Num(shore, "outer") + 3, radius));
            double vertical = Smooth(Num(shore, "low") - 4, Num(shore, "low"), point.Y) * (1 - Smooth(Num(shore, "high"), Num(shore, "high") + 4, point.Y)); mask = Math.Min(mask, 1 - ring * vertical);
        }
        return Wave(point) * Math.Clamp(strength, 0, 1) * Math.Clamp(amount, 0, 1) * Math.Clamp(mask, 0, 1) * admission;
    }
}
