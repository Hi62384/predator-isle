using System;
using PredatorIsle.Terrain;

namespace PredatorIsle.Checks;

/// <summary>Numerical regression for the actual production FFT solver,
/// runnable headlessly without GPU compute or imported rendering textures.</summary>
internal static class OceanSpectrumChecks
{
    internal static void Run(Action<bool,string> require)
    {
        var solver=new OceanSpectrumSolver();
        foreach(double time in new[]{0.0,.125,1.4,13.9,241.6})
        {
            double error=solver.VerifyAgainstDirect(time);
            require(error<1e-8,$"Ocean inverse FFT differs from direct Fourier evaluation at {time}: {error:G5}");
        }
        byte[][] a=OceanSpectrumSolver.AllocateFrame(),b=OceanSpectrumSolver.AllocateFrame(),c=OceanSpectrumSolver.AllocateFrame();
        solver.Compute(1.4,a);solver.Compute(1.4,b);solver.Compute(2.15,c);
        for(int band=0;band<OceanSpectrumSolver.BandCount;band++)
        {
            var spec=OceanSpectrumSolver.Spec(band);
            require(a[band].AsSpan().SequenceEqual(b[band]),"Ocean spectrum is not deterministic.");
            float[] f=new float[a[band].Length/sizeof(float)],g=new float[c[band].Length/sizeof(float)];
            Buffer.BlockCopy(a[band],0,f,0,a[band].Length);Buffer.BlockCopy(c[band],0,g,0,c[band].Length);
            int count=spec.Size*spec.Size;
            double mean=0,changed=0,variance=0,clipped=0,foam=0;
            for(int i=0;i<count;i++)
            {
                int p=4*i;
                for(int channel=0;channel<4;channel++)
                    if(!float.IsFinite(f[p+channel])||f[p+channel]<0||f[p+channel]>1)
                        throw new InvalidOperationException("Nonfinite or out-of-range FFT texel.");
                double height=(f[p]*2-1)*spec.Cap*1.16;
                mean+=height;variance+=height*height;
                changed+=Math.Abs(f[p]-g[p]);foam+=f[p+3];
                if(f[p+1]<=0||f[p+1]>=1||f[p+2]<=0||f[p+2]>=1)clipped++;
            }
            require(Math.Abs(mean/count)<spec.Cap*.12&&Math.Sqrt(variance/count)>spec.Cap*.20,
                "Wave cascade lost its mean-zero elevation or energy.");
            require(changed/count>.01,"Spectral evolution is static.");
            require(clipped/count<.12,"Slope encoding clips excessive wave normals.");
            require(foam/count>.0001&&foam/count<.18,"Whitecap coverage is absent or excessive.");
            require(Math.Abs(foam/count-f[^1])<1e-6,"Area prefilter did not preserve whitecap coverage.");
            Godot.GD.Print($"FFT cascade {band}: {spec.Size}², RMS={Math.Sqrt(variance/count):F4} m, foam={foam/count:F5}, slope clip={clipped/count:F5}.");
        }

        const double step=OceanSpectrumPlayback.StepSeconds;
        var live=OceanSpectrumSolver.AllocateFrame();
        var fresh=OceanSpectrumSolver.AllocateFrame();
        solver.Compute(3.0,a);
        solver.Compute(3.0+step,live,continueFoam:true);
        solver.Compute(3.0+step,fresh);
        for(int band=0;band<OceanSpectrumSolver.BandCount;band++)
        {
            // The coarsest alpha is the mean of every level-zero texel.
            float previous=BitConverter.ToSingle(a[band].AsSpan()[^sizeof(float)..]);
            float retained=BitConverter.ToSingle(live[band].AsSpan()[^sizeof(float)..]);
            float newCrests=BitConverter.ToSingle(fresh[band].AsSpan()[^sizeof(float)..]);
            require(retained>newCrests+.00001,
                "A sampled moving breaker left no residual foam.");
            require(retained<=newCrests+previous*Math.Exp(-step/.50)+.000001,
                "Periodic advection and dissipation created unearned whitewater.");
        }
    }
}
