// Offline tileable Perlin-Worley fields, weather/type/curl and ranked
// high-pass spatial jitter. Regenerate from repository root with Node.
import { mkdirSync, writeFileSync } from "node:fs";
function bakeCloudMaps(){
  const n=32,tile=n+2,aw=tile*8,ah=tile*4,atlas=new Uint8Array(aw*ah*4),w=256,weather=new Uint8Array(w*w*4);
  const clamp=x=>Math.max(0,Math.min(1,x)),mix=(a,b,t)=>a+(b-a)*t,mod=(x,n)=>((x%n)+n)%n,smooth=t=>t*t*t*(t*(t*6-15)+10);
  function hash(x,y,z,seed){let h=Math.imul(x,374761393)^Math.imul(y,668265263)^Math.imul(z,1274126177)^Math.imul(seed,1597334677);h=Math.imul(h^(h>>>13),1274126177);return (h^(h>>>16))>>>0;}
  const rand=(x,y,z,s)=>hash(x,y,z,s)/4294967296;
  const grad=(x,y,z,s,dx,dy,dz)=>{const k=hash(x,y,z,s)%12,u=k<8?dx:dy,v=k<4?dy:k===8||k===10?dx:dz;return ((k&1)?-u:u)+((k&2)?-v:v);};
  function perlin(x,y,z,f,s){x*=f;y*=f;z*=f;const ix=Math.floor(x),iy=Math.floor(y),iz=Math.floor(z),dx=x-ix,dy=y-iy,dz=z-iz,fx=smooth(dx),fy=smooth(dy),fz=smooth(dz);
    const g=(a,b,c)=>grad(mod(ix+a,f),mod(iy+b,f),mod(iz+c,f),s,dx-a,dy-b,dz-c);
    return clamp(.5+.63*mix(mix(mix(g(0,0,0),g(1,0,0),fx),mix(g(0,1,0),g(1,1,0),fx),fy),mix(mix(g(0,0,1),g(1,0,1),fx),mix(g(0,1,1),g(1,1,1),fx),fy),fz));
  }
  function worley(x,y,z,f,s){x*=f;y*=f;z*=f;const ix=Math.floor(x),iy=Math.floor(y),iz=Math.floor(z);let d=4;
    for(let a=-1;a<=1;a++)for(let b=-1;b<=1;b++)for(let c=-1;c<=1;c++){const cx=ix+a,cy=iy+b,cz=iz+c,xx=mod(cx,f),yy=mod(cy,f),zz=mod(cz,f);
      const dx=x-cx-rand(xx,yy,zz,s),dy=y-cy-rand(xx,yy,zz,s+11),dz=z-cz-rand(xx,yy,zz,s+29);d=Math.min(d,dx*dx+dy*dy+dz*dz);}
    return 1-clamp(Math.sqrt(d)/1.05);
  }
  const vox=new Uint8Array(n*n*n*3);
  for(let z=0;z<n;z++)for(let y=0;y<n;y++)for(let x=0;x<n;x++){
    const u=x/n,v=y/n,t=z/n;
    const p=.58*perlin(u,v,t,4,17)+.28*perlin(u,v,t,8,19)+.14*perlin(u,v,t,16,23);
    const cells=.63*worley(u,v,t,4,63)+.25*worley(u,v,t,8,71)+.12*worley(u,v,t,16,79);
    const base=clamp(.13+.72*p+.38*cells);
    const erosion=.65*worley(u,v,t,6,94)+.35*worley(u,v,t,13,101);
    const fine=.66*worley(u,v,t,9,123)+.34*worley(u,v,t,15,133);
    let i=((z*n+y)*n+x)*3;vox[i]=Math.round(base*255);vox[i+1]=Math.round(erosion*255);vox[i+2]=Math.round(fine*255);
  }
  for(let z=0;z<n;z++)for(let y=-1;y<=n;y++)for(let x=-1;x<=n;x++){
    const i=((z*n+mod(y,n))*n+mod(x,n))*3,j=((Math.floor(z/8)*tile+y+1)*aw+(z%8)*tile+x+1)*4;
    atlas[j]=vox[i];atlas[j+1]=vox[i+1];atlas[j+2]=vox[i+2];atlas[j+3]=255;
  }
  const macro=(x,y)=>clamp(.5+( .65*perlin(x,y,.37,5,157)+.25*perlin(x,y,.37,10,173)+.10*perlin(x,y,.37,20,193)-.5)*1.85);
  for(let y=0;y<w;y++)for(let x=0;x<w;x++){
    let u=x/w,v=y/w,coverage=macro(u,v);
    const kind=perlin(u,v,.61,4,222)*.72+perlin(u,v,.61,8,241)*.28;
    const e=1/w,du=(perlin(u+e,v,.23,6,291)-perlin(u-e,v,.23,6,291))/(2*e),dv=(perlin(u,v+e,.23,6,291)-perlin(u,v-e,.23,6,291))/(2*e);
    let j=(y*w+x)*4;weather[j]=Math.round(coverage*255);weather[j+1]=Math.round(clamp(kind)*255);weather[j+2]=Math.round(clamp(.5+dv*.055)*255);weather[j+3]=Math.round(clamp(.5-du*.055)*255);
  }
  // Spatial high-pass ranked noise. Deterministic, tileable, with suppressed
  // low frequencies; used only for sub-step quadrature offsets.
  const bw=64,random=new Float32Array(bw*bw),high=new Float32Array(bw*bw),blue=new Uint8Array(bw*bw*4);
  for(let y=0;y<bw;y++)for(let x=0;x<bw;x++)random[y*bw+x]=rand(x,y,0,399);
  for(let y=0;y<bw;y++)for(let x=0;x<bw;x++){let sum=0,count=0;for(let b=-2;b<=2;b++)for(let a=-2;a<=2;a++)if(a||b){sum+=random[mod(y+b,bw)*bw+mod(x+a,bw)];count++;}high[y*bw+x]=random[y*bw+x]-sum/count;}
  const ranked=Array.from({length:bw*bw},(_,i)=>i).sort((a,b)=>high[a]-high[b]);ranked.forEach((i,j)=>{let k=Math.floor(j*256/ranked.length);blue[i*4]=blue[i*4+1]=blue[i*4+2]=k;blue[i*4+3]=255;});
  return [{name:"cloud_volume",w:aw,h:ah,data:atlas},{name:"cloud_weather",w,h:w,data:weather},{name:"cloud_jitter",w:bw,h:bw,data:blue}];
}
function makePng(w,h,data){
  const be=n=>[(n>>>24)&255,(n>>>16)&255,(n>>>8)&255,n&255];
  const crcTable=Array.from({length:256},(_,i)=>{let c=i;for(let j=0;j<8;j++)c=c&1?0xedb88320^(c>>>1):c>>>1;return c>>>0;});
  function chunk(name,bytes){let type=Array.from(name,c=>c.charCodeAt(0));let c=0xffffffff;for(const b of type)c=crcTable[(c^b)&255]^(c>>>8);for(const b of bytes)c=crcTable[(c^b)&255]^(c>>>8);return [...be(bytes.length),...type,...bytes,...be((c^0xffffffff)>>>0)];}
  let raw=new Uint8Array(h*(w*4+1));for(let y=0;y<h;y++)raw.set(data.subarray(y*w*4,(y+1)*w*4),y*(w*4+1)+1);
  let z=[0x78,0x01],a=1,b=0;for(let i=0;i<raw.length;i+=65535){let n=Math.min(65535,raw.length-i);z.push(i+n===raw.length?1:0,n&255,n>>>8,(~n)&255,((~n)>>>8)&255);for(let j=i;j<i+n;j++){let v=raw[j];z.push(v);a=(a+v)%65521;b=(b+a)%65521;}}
  z.push(...be((b<<16)|a));return Uint8Array.from([137,80,78,71,13,10,26,10,...chunk("IHDR",[...be(w),...be(h),8,6,0,0,0]),...chunk("IDAT",z),...chunk("IEND",[])]);
}
mkdirSync("assets/sky", { recursive: true });
for (const m of bakeCloudMaps()) {
  // Preserve the checked-in photograph-derived runtime weather map.
  const name=m.name==="cloud_weather"?"cloud_weather_procedural":m.name;
  writeFileSync("assets/sky/"+name+".png",makePng(m.w,m.h,m.data));
}
