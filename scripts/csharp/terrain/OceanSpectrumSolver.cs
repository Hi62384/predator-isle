using System;
using System.Collections.Generic;
using System.Numerics;

namespace PredatorIsle.Terrain;

/// <summary>
/// Portable, deterministic spectral gravity/capillary waves. A bounded CPU
/// worker evaluates Hermitian Fourier coefficients at their own dispersion
/// frequencies and performs two packed inverse FFTs per cascade. No Godot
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

    internal void Compute(double time,byte[][] destination)
    {
        if(!double.IsFinite(time))throw new ArgumentOutOfRangeException(nameof(time));
        if(destination.Length!=BandCount)throw new ArgumentException("Invalid spectrum destination.");
        for(int i=0;i<bands.Length;i++)bands[i].Compute(time,destination[i]);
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
        private readonly Complex[] heightCurvature,slopes;
        private readonly Complex[] roots;
        private readonly int[] reverse;
        private readonly float[] pixels;
        // Whitewater persists in the moving spectral lattice between FFT updates.
        private readonly float[] foam, foamNext;
        private double previousTime=double.NaN;
        private readonly int n;
        private const double Gravity=9.81,Capillary=.000074;
        internal Band(Specification specification)
        {
            spec=specification;n=spec.Size;
            heightCurvature=new Complex[n*n];slopes=new Complex[n*n];
            roots=new Complex[n];reverse=new int[n];pixels=new float[MipFloatCount(n)];
            foam=new float[n*n];foamNext=new float[n*n];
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
                // JONSWAP peaked gravity spectrum with a frequency-dependent
                // Hasselmann/Longuet-Higgins-style directional lobe. Adapted
                // from 2Retr0/GodotOceanWaves (MIT; see third_party notice).
                // The final RMS normalization preserves the game's amplitude bound.
                double kWave=radial*Math.Tau/spec.Period;
                double omegaWave=Math.Sqrt(Gravity*kWave+Capillary*kWave*kWave*kWave);
                double peakOmega=Math.Sqrt(Gravity*Math.Tau*spec.Peak/spec.Period);
                double sigma=omegaWave<=peakOmega?.07:.09;
                double peakEnhancement=Math.Exp(-Math.Pow(omegaWave-peakOmega,2)/
                    (2*sigma*sigma*peakOmega*peakOmega));
                double jonswap=Math.Pow(omegaWave,-5)*
                    Math.Exp(-1.25*Math.Pow(peakOmega/omegaWave,4))*Math.Pow(3.3,peakEnhancement);
                double ratio=omegaWave/peakOmega;
                double directionalPower=2*Math.Clamp(omegaWave<=peakOmega?
                    6.97*Math.Pow(ratio,4.06):9.77*Math.Pow(ratio,-2.33),.6,16);
                double primary=Math.Pow(Math.Abs(Math.Cos(theta*.5)),directionalPower);
                double crossing=.18*Math.Pow(Math.Abs(Math.Cos((theta+.86)*.5)),directionalPower*.75);
                double weight=jonswap*(.035+primary+crossing)*omegaWave/Math.Max(kWave,.0001);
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
            Array.Clear(heightCurvature);Array.Clear(slopes);
            Complex imaginary=Complex.ImaginaryOne;
            foreach(var mode in modes)
            {
                // Inverse FFT below is unnormalized: a cosine of amplitude
                // A is the pair A/2 exp(i phase) and its conjugate.
                Complex h=Complex.FromPolarCoordinates(mode.Amplitude*.5,mode.Phase-mode.Omega*time);
                Complex c=h*mode.K2;
                Complex dx=h*(imaginary*mode.Kx),dz=h*(imaginary*mode.Kz);
                heightCurvature[mode.Positive]+=h+imaginary*c;
                heightCurvature[mode.Negative]+=Complex.Conjugate(h)+imaginary*Complex.Conjugate(c);
                slopes[mode.Positive]+=dx+imaginary*dz;
                slopes[mode.Negative]+=Complex.Conjugate(dx)+imaginary*Complex.Conjugate(dz);
            }
            Inverse2D(heightCurvature);Inverse2D(slopes);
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

        private float PreviousFoam(float x,float z)
        {
            int x0=(int)MathF.Floor(x),z0=(int)MathF.Floor(z);
            float fx=x-x0,fz=z-z0;
            int xa=((x0%n)+n)%n,xb=(xa+1)%n;
            int za=((z0%n)+n)%n,zb=(za+1)%n;
            float a=foam[xa+za*n]+(foam[xb+za*n]-foam[xa+za*n])*fx;
            float b=foam[xa+zb*n]+(foam[xb+zb*n]-foam[xa+zb*n])*fx;
            return a+(b-a)*fz;
        }

        internal void Compute(double time,byte[] destination)
        {
            if(destination.Length!=pixels.Length*sizeof(float))throw new ArgumentException("Invalid spectrum buffer size.");
            // Reset temporal storage for seeks, discontinuous time, or first solve.
            double dt=double.IsFinite(previousTime)&&time>previousTime&&time-previousTime<=2.0?
                time-previousTime:0.0;
            Transform(time);
            double referenceK=Math.Tau*spec.Peak/spec.Period;
            float drift=(float)(Math.Min(7.0,0.5*Math.Sqrt(Gravity/referenceK))*dt*n/spec.Period);
            float decay=(float)Math.Exp(-dt*.60),growth=(float)(1-Math.Exp(-dt*4.0));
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
                int p=4*i;
                pixels[p]=(float)Math.Clamp(.5+.5*height/(spec.Cap*1.16),0,1);
                pixels[p+1]=(float)Math.Clamp(.5+.5*first*gx/spec.SlopeRange,0,1);
                pixels[p+2]=(float)Math.Clamp(.5+.5*first*gz/spec.SlopeRange,0,1);
                float breaker=(float)ResolveWhitecapCoverage(coverage);
                // Backtrace existing foam along dominant group velocity; retain
                // breaking crests, spread gently and recede at a bounded rate.
                float whiteness=breaker;
                if(dt>0.0){
                    float x=i%n,z=i/n;
                    float old=PreviousFoam(x-drift,z-drift*.22f);
                    float neighbors=(PreviousFoam(x-drift-1,z-drift*.22f)+
                        PreviousFoam(x-drift+1,z-drift*.22f)+
                        PreviousFoam(x-drift,z-drift*.22f-1)+
                        PreviousFoam(x-drift,z-drift*.22f+1))*.25f;
                    float spreading=(float)(1-Math.Exp(-dt*1.7))*.13f;
                    float retained=MathF.Lerp(old,neighbors,spreading)*decay;
                    whiteness=Math.Clamp(Math.Max(breaker*.58f,retained+(breaker-retained)*growth),0,1);
                }
                foamNext[i]=whiteness;
                pixels[p+3]=whiteness;
            }
            Array.Copy(foamNext,foam,foam.Length);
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
                }
                size=next;offset=nextOffset;
            }
            Buffer.BlockCopy(pixels,0,destination,0,destination.Length);
        }

        internal double VerifyAgainstDirect(double time)
        {
            Transform(time);
            double error=0;
            for(int i=0;i<19;i++)
            {
                int x=(i*17+3)%n,z=(i*29+5)%n,index=x+z*n;
                double px=x*spec.Period/n,pz=z*spec.Period/n;
                double h=0,c=0,dx=0,dz=0;
                foreach(var mode in modes)
                {
                    double phase=mode.Kx*px+mode.Kz*pz+mode.Phase-mode.Omega*time;
                    double wave=mode.Amplitude*Math.Cos(phase),derivative=-mode.Amplitude*Math.Sin(phase);
                    h+=wave;c+=wave*mode.K2;dx+=derivative*mode.Kx;dz+=derivative*mode.Kz;
                }
                error=Math.Max(error,Math.Abs(h-heightCurvature[index].Real));
                error=Math.Max(error,Math.Abs(c-heightCurvature[index].Imaginary));
                error=Math.Max(error,Math.Abs(dx-slopes[index].Real));
                error=Math.Max(error,Math.Abs(dz-slopes[index].Imaginary));
            }
            return error;
        }
    }
}
