using System;
using System.Collections.Generic;
using System.Numerics;

namespace PredatorIsle.Terrain;

/// <summary>
/// Portable, deterministic spectral gravity/capillary waves. A bounded CPU
/// worker evaluates Hermitian Fourier coefficients at their own dispersion
/// frequencies and performs three packed inverse FFTs per cascade. No Godot
/// or rendering API is used by the numerical solver.
/// </summary>
internal sealed class OceanSpectrumSolver
{
    internal readonly record struct Specification(int Size,double Period,double Cap,double SlopeRange,
        int Seed,int Low,int High,double Peak,double DirectionSpread);
    private static readonly Specification[] Specs=
    {
        new(64,307,.54,.44,437291,3,19,8,.95),
        new(128,137,.31,.65,791173,6,31,15,1.18),
        new(128,53,.18,.96,195179,8,43,24,1.38)
    };
    // Applied at the source, never to an already filtered fragment.
    internal static double ResolveWhitecapCoverage(double crest)
    {
        double t=Math.Clamp((crest-.48)/.40,0,1);
        return t*t*(3-2*t);
    }
    internal static int BandCount=>Specs.Length;
    internal static Specification Spec(int band)=>Specs[band];
    private readonly Band[] bands;
    internal OceanSpectrumSolver()
    {
        bands=new Band[BandCount];
        for(int i=0;i<bands.Length;i++)bands[i]=new Band(Specs[i]);
    }

    internal static int MipFloatCount(int n)
    {
        int total=0;
        for(int s=n;s>=1;s/=2)total+=4*s*s;
        return total;
    }
    internal static byte[][] AllocateFrame()
    {
        var frame=new byte[BandCount][];
        for(int i=0;i<frame.Length;i++)frame[i]=new byte[MipFloatCount(Specs[i].Size)*sizeof(float)];
        return frame;
    }

    internal void Compute(double time,byte[][] destination,byte[][]? orbitDestination=null)
    {
        if(!double.IsFinite(time))throw new ArgumentOutOfRangeException(nameof(time));
        if(destination.Length!=BandCount)throw new ArgumentException("Invalid spectrum destination.");
        if(orbitDestination is not null&&orbitDestination.Length!=BandCount)
            throw new ArgumentException("Invalid orbital destination.",nameof(orbitDestination));
        for(int i=0;i<bands.Length;i++)
            bands[i].Compute(time,destination[i],orbitDestination?[i]);
    }

    // An independent direct-mode sum at selected lattice points catches
    // transform normalization, conjugate pairing, sign and derivative bugs.
    internal double VerifyAgainstDirect(double time)
    {
        double maximum=0;
        foreach(var band in bands)maximum=Math.Max(maximum,band.VerifyAgainstDirect(time));
        return maximum;
    }

    private readonly record struct Mode(int Positive,int Negative,double Kx,double Kz,double K2,
        double Amplitude,double Phase,double Omega);

    private sealed class Band
    {
        private readonly Specification spec;
        private readonly Mode[] modes;
        private readonly Complex[] heightCurvature,slopes,horizontal;
        private readonly Complex[] roots;
        private readonly int[] reverse;
        // Adapted from the persistent whitecap accumulation in
        // 2Retr0/GodotOceanWaves assets/shaders/compute/fft_unpack.glsl (MIT).
        // Here the CPU FFT also advects the accumulated foam through its
        // periodic, world-anchored cascade instead of treating it as a fresh
        // thresholded procedural-noise image on every frame.
        private readonly float[] foamHistory, foamNext;
        private double previousTime=double.NaN;
        private readonly float[] pixels,orbitPixels;
        private readonly int n;
        private const double Gravity=9.81,Capillary=.000074;
        internal Band(Specification specification)
        {
            spec=specification;n=spec.Size;
            heightCurvature=new Complex[n*n];slopes=new Complex[n*n];horizontal=new Complex[n*n];
            roots=new Complex[n];reverse=new int[n];pixels=new float[MipFloatCount(n)];orbitPixels=new float[MipFloatCount(n)];
            foamHistory=new float[n*n];foamNext=new float[n*n];
            int bits=0;
            for(int width=n;width>1;width/=2)bits++;
            for(int i=0;i<n;i++)
            {
                int r=0,v=i;
                for(int b=0;b<bits;b++){r=(r<<1)|(v&1);v>>=1;}
                reverse[i]=r;roots[i]=Complex.FromPolarCoordinates(1,Math.Tau*i/n);
            }
            // Half-plane traveling modes plus their conjugates. A broad
            // directional distribution and a secondary crossing sea avoid
            // a single rigid wind-aligned pattern. Amplitudes have a seeded
            // Rayleigh distribution, normalized to unit RMS.
            var random=new Random(spec.Seed);
            var values=new List<Mode>();
            double variance=0;
            for(int iz=-spec.High;iz<=spec.High;iz++)
            for(int ix=0;ix<=spec.High;ix++)
            {
                if(ix==0&&iz<=0)continue;
                double radial=Math.Sqrt(ix*ix+iz*iz);
                if(radial<spec.Low||radial>spec.High||Math.Abs(Math.Atan2(iz,ix))>spec.DirectionSpread)continue;
                double theta=Math.Atan2(iz,ix);
                double envelope=Math.Exp(-.5*Math.Pow(Math.Log(radial/spec.Peak)/.43,2));
                double primary=Math.Pow(Math.Max(0,Math.Cos(theta)),2.1);
                double crossing=.24*Math.Pow(Math.Max(0,Math.Cos(theta+.86)),4);
                double weight=envelope*(.08+primary+crossing)/Math.Max(radial,1);
                double amplitude=Math.Sqrt(weight)*Math.Sqrt(-2*Math.Log(Math.Max(1e-9,random.NextDouble())));
                double phase=random.NextDouble()*Math.Tau;
                double kx=ix*Math.Tau/spec.Period,kz=iz*Math.Tau/spec.Period;
                double k2=kx*kx+kz*kz,k=Math.Sqrt(k2);
                double omega=Math.Sqrt(Gravity*k+Capillary*k*k*k);
                int positive=ix+((iz+n)%n)*n;
                int negative=((n-ix)%n)+((n-iz)%n)*n;
                values.Add(new Mode(positive,negative,kx,kz,k2,amplitude,phase,omega));
                variance+=amplitude*amplitude*.5;
            }
            if(variance<=0)throw new InvalidOperationException("Empty wave spectrum.");
            double rms=Math.Sqrt(variance);
            modes=values.ToArray();
            for(int i=0;i<modes.Length;i++)modes[i]=modes[i] with{Amplitude=modes[i].Amplitude/rms};
        }

        private void Transform(double time)
        {
            Array.Clear(heightCurvature);Array.Clear(slopes);Array.Clear(horizontal);
            Complex imaginary=Complex.ImaginaryOne;
            foreach(var mode in modes)
            {
                // Inverse FFT below is unnormalized: a cosine of amplitude
                // A is the pair A/2 exp(i phase) and its conjugate.
                Complex h=Complex.FromPolarCoordinates(mode.Amplitude*.5,mode.Phase-mode.Omega*time);
                Complex c=h*mode.K2;
                Complex dx=h*(imaginary*mode.Kx),dz=h*(imaginary*mode.Kz);
                // Tessendorf's horizontal orbital displacement is the
                // Fourier height multiplied by -i k/|k| in each axis.
                // Pack both real fields into a third inverse FFT.
                double k=Math.Sqrt(mode.K2);
                Complex hx=h*(-imaginary*mode.Kx/k),hz=h*(-imaginary*mode.Kz/k);
                horizontal[mode.Positive]+=hx+imaginary*hz;
                horizontal[mode.Negative]+=Complex.Conjugate(hx)+imaginary*Complex.Conjugate(hz);
                heightCurvature[mode.Positive]+=h+imaginary*c;
                heightCurvature[mode.Negative]+=Complex.Conjugate(h)+imaginary*Complex.Conjugate(c);
                slopes[mode.Positive]+=dx+imaginary*dz;
                slopes[mode.Negative]+=Complex.Conjugate(dx)+imaginary*Complex.Conjugate(dz);
            }
            Inverse2D(heightCurvature);Inverse2D(slopes);Inverse2D(horizontal);
        }
        private void Inverse2D(Complex[] field)
        {
            for(int z=0;z<n;z++)InverseLine(field,z*n,1);
            for(int x=0;x<n;x++)InverseLine(field,x,n);
        }
        private void InverseLine(Complex[] field,int start,int stride)
        {
            for(int i=0;i<n;i++)
            {
                int j=reverse[i];
                if(j>i)(field[start+i*stride],field[start+j*stride])=(field[start+j*stride],field[start+i*stride]);
            }
            for(int length=2;length<=n;length*=2)
            {
                int half=length/2,increment=n/length;
                for(int block=0;block<n;block+=length)
                for(int j=0;j<half;j++)
                {
                    int a=start+(block+j)*stride,b=a+half*stride;
                    Complex even=field[a],odd=field[b]*roots[j*increment];
                    field[a]=even+odd;field[b]=even-odd;
                }
            }
        }
        private static double Smooth(double a,double b,double v)
        {
            double t=Math.Clamp((v-a)/(b-a),0,1);return t*t*(3-2*t);
        }

        internal void Compute(double time,byte[] destination,byte[]? orbitDestination)
        {
            if(destination.Length!=pixels.Length*sizeof(float))throw new ArgumentException("Invalid spectrum buffer size.");
            if(orbitDestination is not null&&orbitDestination.Length!=orbitPixels.Length*sizeof(float))
                throw new ArgumentException("Invalid horizontal spectrum buffer size.",nameof(orbitDestination));
            Transform(time);
            double referenceK=Math.Tau*spec.Peak/spec.Period;
            double delta=double.IsFinite(previousTime)?time-previousTime:0;
            bool reset=delta<=0||delta>2.0;
            double frameSeconds=reset?0:delta;
            double attenuation=Math.Exp(-frameSeconds/2.1);
            // Deep water group velocity is half the gravity-wave phase speed.
            // Convert metres/sec to lattice cells per frame; the cascade's
            // material rotation is applied downstream in world space.
            double peakK=referenceK;
            double drift=frameSeconds*.5*Math.Sqrt(Gravity/peakK)*n/spec.Period;
            double BilinearPeriodic(double x,double z)
            {
                x-=Math.Floor(x/n)*n;z-=Math.Floor(z/n)*n;
                int ix=(int)x,iz=(int)z,jx=(ix+1)%n,jz=(iz+1)%n;
                double fx=x-ix,fz=z-iz;
                double a=foamHistory[ix+iz*n]*(1-fx)+foamHistory[jx+iz*n]*fx;
                double b=foamHistory[ix+jz*n]*(1-fx)+foamHistory[jx+jz*n]*fx;
                return a*(1-fz)+b*fz;
            }
            for(int i=0;i<n*n;i++)
            {
                double h=heightCurvature[i].Real,compression=heightCurvature[i].Imaginary;
                double gx=slopes[i].Real,gz=slopes[i].Imaginary;
                // Smoothly cap displacement to preserve the existing
                // conservative published-ground depth bound; apply the
                // exact derivative of the same shaped height to normals.
                double s=Math.Tanh(.58*h),d=.58*(1-s*s),dd=-1.16*s*d;
                double first=spec.Cap*d*(1+.24*s);
                double second=spec.Cap*(dd*(1+.24*s)+.24*d*d);
                double height=spec.Cap*(s+.12*(s*s-.35));
                double curvature=first*compression-second*(gx*gx+gz*gz);
                // Curvature is a bounded crest compression proxy, NOT
                // a simulated 3D breaking fluid or the full choppy Jacobian.
                double energy=curvature/(spec.Cap*referenceK*referenceK);
                double coverage=Smooth(.58,.87,s)*Smooth(.48,1.34,energy);
                // Spectral choppy-wave compression (GodotOceanWaves'
                // fft_unpack Jacobian), evaluated with periodic differences.
                int x=i%n,z=i/n;
                int xm=(x+n-1)%n,xp=(x+1)%n;
                int zm=(z+n-1)%n,zp=(z+1)%n;
                double derivative=spec.Cap*.90*n/(2*spec.Period);
                double dxx=(horizontal[xp+z*n].Real-horizontal[xm+z*n].Real)*derivative;
                double dzz=(horizontal[x+zp*n].Imaginary-horizontal[x+zm*n].Imaginary)*derivative;
                double dxz=(horizontal[x+zp*n].Real-horizontal[x+zm*n].Real)*derivative;
                double dzx=(horizontal[xp+z*n].Imaginary-horizontal[xm+z*n].Imaginary)*derivative;
                double jacobian=(1+dxx)*(1+dzz)-dxz*dzx;
                double mechanical=Smooth(.035,.22,1.0-jacobian)*Smooth(.52,.87,s);
                double breaking=Math.Max(ResolveWhitecapCoverage(coverage),mechanical*.55);
                // Formation is driven by the current Fourier crest state.
                // Existing foam is transported, then fades even as the
                // breaking front passes. No arbitrary scrolling of height
                // or normals and no frame-rate-dependent accumulation.
                double retained=reset?0:BilinearPeriodic(i%n-drift,i/n)*attenuation;
                double accumulated=retained+(1-retained)*breaking*
                    (reset?0.34:Math.Min(1,frameSeconds*2.7));
                foamNext[i]=(float)Math.Clamp(accumulated,0,0.88);
                int p=4*i;
                pixels[p]=(float)Math.Clamp(.5+.5*height/(spec.Cap*1.16),0,1);
                pixels[p+1]=(float)Math.Clamp(.5+.5*first*gx/spec.SlopeRange,0,1);
                pixels[p+2]=(float)Math.Clamp(.5+.5*first*gz/spec.SlopeRange,0,1);
                pixels[p+3]=foamNext[i];
                if(orbitDestination is not null)
                {
                    // A second RGBA float cascade carries the actual Fourier
                    // particle orbit in metres, preserving complete normal and
                    // whitecap channels in the original spectrum. The same
                    // world-space UV and mip phase are used for both textures.
                    orbitPixels[p]=(float)Math.Clamp(.5+.5*horizontal[i].Real*.43/1.16,0,1);
                    orbitPixels[p+1]=(float)Math.Clamp(.5+.5*horizontal[i].Imaginary*.43/1.16,0,1);
                    orbitPixels[p+2]=.5f;
                    orbitPixels[p+3]=1f;
                }
            }
            Array.Copy(foamNext,foamHistory,foamHistory.Length);
            previousTime=time;
            // Prefilter positive coverage, not a threshold applied to an
            // averaged normal. Every mip is a true area average and the
            // coarsest foam texel preserves mean coverage exactly.
            int offset=0,size=n;
            while(size>1)
            {
                int next=size/2,nextOffset=offset+size*size*4;
                for(int z=0;z<next;z++)for(int x=0;x<next;x++)
                for(int c=0;c<4;c++)
                {
                    int a=offset+4*(2*x+2*z*size)+c;
                    pixels[nextOffset+4*(x+z*next)+c]=(pixels[a]+pixels[a+4]+
                        pixels[a+4*size]+pixels[a+4*size+4])*.25f;
                    if(orbitDestination is not null)
                        orbitPixels[nextOffset+4*(x+z*next)+c]=(orbitPixels[a]+orbitPixels[a+4]+
                            orbitPixels[a+4*size]+orbitPixels[a+4*size+4])*.25f;
                }
                size=next;offset=nextOffset;
            }
            Buffer.BlockCopy(pixels,0,destination,0,destination.Length);
            if(orbitDestination is not null)
                Buffer.BlockCopy(orbitPixels,0,orbitDestination,0,orbitDestination.Length);
        }

        internal double VerifyAgainstDirect(double time)
        {
            Transform(time);
            double error=0;
            for(int i=0;i<19;i++)
            {
                int x=(i*17+3)%n,z=(i*29+5)%n,index=x+z*n;
                double px=x*spec.Period/n,pz=z*spec.Period/n;
                double h=0,c=0,dx=0,dz=0,hx=0,hz=0;
                foreach(var mode in modes)
                {
                    double phase=mode.Kx*px+mode.Kz*pz+mode.Phase-mode.Omega*time;
                    double wave=mode.Amplitude*Math.Cos(phase),derivative=-mode.Amplitude*Math.Sin(phase);
                    h+=wave;c+=wave*mode.K2;dx+=derivative*mode.Kx;dz+=derivative*mode.Kz;
                    double k=Math.Sqrt(mode.K2);
                    hx+=mode.Amplitude*Math.Sin(phase)*mode.Kx/k;
                    hz+=mode.Amplitude*Math.Sin(phase)*mode.Kz/k;
                }
                error=Math.Max(error,Math.Abs(h-heightCurvature[index].Real));
                error=Math.Max(error,Math.Abs(c-heightCurvature[index].Imaginary));
                error=Math.Max(error,Math.Abs(dx-slopes[index].Real));
                error=Math.Max(error,Math.Abs(dz-slopes[index].Imaginary));
                error=Math.Max(error,Math.Abs(hx-horizontal[index].Real));
                error=Math.Max(error,Math.Abs(hz-horizontal[index].Imaginary));
            }
            return error;
        }
    }
}
