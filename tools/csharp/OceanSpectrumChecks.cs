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
        // Third Fourier transform must produce real, coherent particle-orbit
        // data in addition to the preexisting height/slope/whitecap texture.
        byte[][] orbital=OceanSpectrumSolver.AllocateFrame();
        var orbitField=OceanSpectrumSolver.AllocateFrame();
        new OceanSpectrumSolver().Compute(1.4,orbitField,orbital);
        for(int band=0;band<OceanSpectrumSolver.BandCount;band++)
        {
            int n=OceanSpectrumSolver.Spec(band).Size;
            float[] field=new float[orbital[band].Length/sizeof(float)];
            Buffer.BlockCopy(orbital[band],0,field,0,orbital[band].Length);
            double mean=0,variance=0;
            for(int i=0;i<n*n;i++)
            {
                double x=field[i*4],z=field[i*4+1];
                require(double.IsFinite(x)&&double.IsFinite(z)&&x>=0&&x<=1&&z>=0&&z<=1,
                    "Fourier horizontal orbital texture has out-of-range displacement.");
                mean+=x+z;
                variance+=(x-.5)*(x-.5)+(z-.5)*(z-.5);
            }
            require(Math.Abs(mean/(2*n*n)-.5)<.025&&variance/(2*n*n)>.0025,
                "Fourier horizontal displacement lost its mean or expected energy.");
        }
        byte[][] a=OceanSpectrumSolver.AllocateFrame(),b=OceanSpectrumSolver.AllocateFrame(),c=OceanSpectrumSolver.AllocateFrame();
        solver.Compute(1.4,a);solver.Compute(1.4,b);solver.Compute(2.15,c);
        byte[][] continuous=OceanSpectrumSolver.AllocateFrame(),fresh=OceanSpectrumSolver.AllocateFrame(),
            reset=OceanSpectrumSolver.AllocateFrame();
        solver.Compute(2.275,continuous);
        var newSolver=new OceanSpectrumSolver();
        newSolver.Compute(2.275,fresh);
        solver.Compute(2.275,reset);
        for(int band=0;band<OceanSpectrumSolver.BandCount;band++)
        {
            require(reset[band].AsSpan().SequenceEqual(fresh[band]),
                "Seeking to the same FFT time did not reset advected foam deterministically.");
            int width=OceanSpectrumSolver.Spec(band).Size;
            float[] oldFoam=new float[continuous[band].Length/sizeof(float)];
            float[] newFoam=new float[fresh[band].Length/sizeof(float)];
            Buffer.BlockCopy(continuous[band],0,oldFoam,0,continuous[band].Length);
            Buffer.BlockCopy(fresh[band],0,newFoam,0,fresh[band].Length);
            double evolved=0;
            for(int i=0;i<width*width;i++)
                evolved+=Math.Abs(oldFoam[4*i+3]-newFoam[4*i+3]);
            require(evolved/(width*width)>0.000001,
                "Whitecap transport has no persistent memory between FFT frames.");
        }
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
    }
}
