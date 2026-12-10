// Offline deterministic sky lookup generator. No dependency other than Node.
// Run from repository root: node tools/rendering/bake-atmosphere.mjs
// All distances in km, linear RGB radiance; sqrt encoding in lossless PNG.
import { mkdirSync, writeFileSync } from "node:fs";
function bakeAtmosphere() {
  const R=6360, A=6460, pi=Math.PI;
  const TW=128,TH=48,VW=48,SH=24,AZ=6,ALT=4;
  const BR=[.005802,.013558,.0331], BS=[.0021,.0021,.0021], BE=[.0030,.0030,.0030], OZ=[.00065,.001881,.000085];
  const clamp=(v,a,b)=>Math.max(a,Math.min(b,v));
  const angle=u=>Math.sin(Math.sign(u*2-1)*Math.pow(Math.abs(u*2-1),2)*pi/2);
  const coord=mu=>.5+.5*Math.sign(mu)*Math.sqrt(Math.abs(Math.asin(clamp(mu,-1,1)))/(pi/2));
  const ground=(r,mu)=>{let d=r*r*(mu*mu-1)+R*R;return mu<0&&d>=0?Math.max(0,-r*mu-Math.sqrt(d)):Infinity;};
  const outer=(r,mu)=>Math.max(0,-r*mu+Math.sqrt(Math.max(0,A*A-r*r*(1-mu*mu))));
  const trans=new Float32Array(TW*TH*3);
  for(let y=0;y<TH;y++)for(let x=0;x<TW;x++){
    let h=100*(y/(TH-1))**2,r=R+h,mu=angle(x/(TW-1)),len=outer(r,mu),idx=(y*TW+x)*3;
    if(ground(r,mu)<len){continue;}
    let dr=0,dm=0,dz=0;
    for(let i=0;i<64;i++){
      let t0=len*(i/64)**2,t1=len*((i+1)/64)**2,t=(t0+t1)/2,ds=t1-t0;
      let z=Math.max(0,Math.sqrt(r*r+t*t+2*r*t*mu)-R);
      dr+=Math.exp(-z/8)*ds;dm+=Math.exp(-z/1.2)*ds;dz+=Math.max(0,1-Math.abs(z-25)/15)*ds;
    }
    for(let k=0;k<3;k++)trans[idx+k]=Math.exp(-(BR[k]*dr+BE[k]*dm+OZ[k]*dz));
  }
  function transSample(h,mu,k){
    const x=coord(mu)*(TW-1),y=Math.sqrt(clamp(h/100,0,1))*(TH-1),ix=Math.floor(x),iy=Math.floor(y),jx=Math.min(ix+1,TW-1),jy=Math.min(iy+1,TH-1),fx=x-ix,fy=y-iy;
    return (trans[(iy*TW+ix)*3+k]*(1-fx)+trans[(iy*TW+jx)*3+k]*fx)*(1-fy)+(trans[(jy*TW+ix)*3+k]*(1-fx)+trans[(jy*TW+jx)*3+k]*fx)*fy;
  }
  const height=SH*AZ*ALT, ray=new Uint8Array(VW*height*4), mie=new Uint8Array(ray.length), tdata=new Uint8Array(TW*TH*4);
  const enc=(v,scale)=>Math.round(255*Math.sqrt(clamp(v/scale,0,1)));
  for(let i=0;i<TW*TH;i++){for(let k=0;k<3;k++)tdata[i*4+k]=enc(trans[i*3+k],1);tdata[i*4+3]=255;}
  // Unit-isotropic scattering, separated so the shader evaluates the
  // exact phase at full resolution instead of interpolating the sun lobe.
  const source=14/(4*pi), n=32;
  for(let a=0;a<ALT;a++)for(let az=0;az<AZ;az++)for(let sy=0;sy<SH;sy++)for(let vx=0;vx<VW;vx++){
    let r=R+16*(a/(ALT-1))**2, mu=angle(vx/(VW-1)), ms=angle(sy/(SH-1)), ca=2*az/(AZ-1)-1;
    let vxh=Math.sqrt(Math.max(0,1-mu*mu)), sx=Math.sqrt(Math.max(0,1-ms*ms))*ca;
    let len=Math.min(outer(r,mu),ground(r,mu)), dr=0,dm=0,dz=0,rr=[0,0,0],mm=[0,0,0];
    for(let i=0;i<n;i++){
      let t0=len*(i/n)**2,t1=len*((i+1)/n)**2,t=(t0+t1)/2,ds=t1-t0;
      let rp=Math.sqrt(r*r+t*t+2*r*t*mu),h=Math.max(0,rp-R);
      let rd=Math.exp(-h/8),md=Math.exp(-h/1.2),zd=Math.max(0,1-Math.abs(h-25)/15);
      let smu=clamp(((r+t*mu)*ms+t*vxh*sx)/rp,-1,1);
      let blocked=ground(rp,smu)<outer(rp,smu);
      // Bounded isotropic multiple-scattering approximation. The twilight
      // contribution fades as the illuminated atmosphere disappears.
      let ambient=.085*Math.max(0,Math.min(1,(ms+.18)/.22))*Math.exp(-h/32);
      for(let k=0;k<3;k++){
        let tv=Math.exp(-(BR[k]*(dr+rd*ds*.5)+BE[k]*(dm+md*ds*.5)+OZ[k]*(dz+zd*ds*.5)));
        let ts=blocked?0:transSample(h,smu,k);
        rr[k]+=tv*BR[k]*rd*ds*source*(ts+ambient*(1-ts));
        mm[k]+=tv*BS[k]*md*ds*source*ts;
      }
      dr+=rd*ds;dm+=md*ds;dz+=zd*ds;
    }
    let idx=(((a*AZ+az)*SH+sy)*VW+vx)*4;
    for(let k=0;k<3;k++){ray[idx+k]=enc(rr[k],1.5);mie[idx+k]=enc(mm[k],.5);}
    ray[idx+3]=mie[idx+3]=255;
  }
  return [{name:"transmittance",w:TW,h:TH,data:tdata},{name:"rayleigh",w:VW,h:height,data:ray},{name:"mie",w:VW,h:height,data:mie}];
}
function makePng(w,h,data){
  const be=n=>[(n>>>24)&255,(n>>>16)&255,(n>>>8)&255,n&255];
  const crcTable=Array.from({length:256},(_,i)=>{let c=i;for(let j=0;j<8;j++)c=c&1?0xedb88320^(c>>>1):c>>>1;return c>>>0;});
  function chunk(name,bytes){let type=Array.from(name,c=>c.charCodeAt(0));let c=0xffffffff;for(const b of type)c=crcTable[(c^b)&255]^(c>>>8);for(const b of bytes)c=crcTable[(c^b)&255]^(c>>>8);return [...be(bytes.length),...type,...bytes,...be((c^0xffffffff)>>>0)];}
  let raw=new Uint8Array(h*(w*4+1));for(let y=0;y<h;y++)raw.set(data.subarray(y*w*4,(y+1)*w*4),y*(w*4+1)+1);
  let z=[0x78,0x01],a=1,b=0;
  for(let i=0;i<raw.length;i+=65535){let n=Math.min(65535,raw.length-i),last=i+n===raw.length;z.push(last?1:0,n&255,n>>>8,(~n)&255,((~n)>>>8)&255);for(let j=i;j<i+n;j++){let v=raw[j];z.push(v);a=(a+v)%65521;b=(b+a)%65521;}}
  z.push(...be((b<<16)|a));
  return Uint8Array.from([137,80,78,71,13,10,26,10,...chunk("IHDR",[...be(w),...be(h),8,6,0,0,0]),...chunk("IDAT",z),...chunk("IEND",[])]);
}
mkdirSync("assets/sky", { recursive: true });
for (const m of bakeAtmosphere()) writeFileSync("assets/sky/"+m.name+".png", makePng(m.w,m.h,m.data));
