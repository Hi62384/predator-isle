// Reproducible directional spectrum; RGBA = displacement, exact slope, exact slope, crest/wake coverage.
import {writeFileSync} from "node:fs";
function png(w,h,data){
 const be=n=>[(n>>>24)&255,(n>>>16)&255,(n>>>8)&255,n&255],ct=Array.from({length:256},(_,i)=>{let c=i;for(let j=0;j<8;j++)c=c&1?0xedb88320^(c>>>1):c>>>1;return c>>>0});
 const raw=new Uint8Array(h*(w*4+1));for(let y=0;y<h;y++){let row=y*(w*4+1);raw[row]=1;for(let x=0;x<w*4;x++)raw[row+x+1]=(data[y*w*4+x]-(x>=4?data[y*w*4+x-4]:0))&255;}
 // Compact fixed-Huffman deflate. Match the previous occurrence of a
 // three-byte sequence; a bounded single lookup keeps the bake inexpensive.
 let z=[0x78,0x01],bits=0,count=0;
 function bit(v,n){bits|=v<<count;count+=n;while(count>=8){z.push(bits&255);bits>>>=8;count-=8;}}
 function rev(v,n){let r=0;for(let j=0;j<n;j++){r=(r<<1)|(v&1);v>>>=1;}return r;}
 function lit(c){if(c<144)bit(rev(c+48,8),8);else if(c<256)bit(rev(c-144+400,9),9);else if(c<280)bit(rev(c-256,7),7);else bit(rev(c-280+192,8),8);}
 const lb=[3,4,5,6,7,8,9,10,11,13,15,17,19,23,27,31,35,43,51,59,67,83,99,115,131,163,195,227,258],le=[0,0,0,0,0,0,0,0,1,1,1,1,2,2,2,2,3,3,3,3,4,4,4,4,5,5,5,5,0];
 const db=[1,2,3,4,5,7,9,13,17,25,33,49,65,97,129,193,257,385,513,769,1025,1537,2049,3073,4097,6145,8193,12289,16385,24577],de=[0,0,0,0,1,1,2,2,3,3,4,4,5,5,6,6,7,7,8,8,9,9,10,10,11,11,12,12,13,13];
 const table=new Int32Array(65536);table.fill(-1);const hash=i=>((raw[i]*251+raw[i+1])*251+raw[i+2])&65535;
 bit(1,1);bit(1,2);
 for(let i=0;i<raw.length;){let length=0,distance=0;if(i+2<raw.length){const k=hash(i),j=table[k];table[k]=i;if(j>=0&&i-j<=32768&&raw[j]===raw[i]&&raw[j+1]===raw[i+1]&&raw[j+2]===raw[i+2]){const max=Math.min(258,raw.length-i);length=3;while(length<max&&raw[j+length]===raw[i+length])length++;distance=i-j;}}
 if(length>=3){let l=lb.length-1;while(lb[l]>length)l--;lit(l+257);bit(length-lb[l],le[l]);let d=db.length-1;while(db[d]>distance)d--;bit(rev(d,5),5);bit(distance-db[d],de[d]);for(let j=1;j<length&&i+j+2<raw.length;j++)table[hash(i+j)]=i+j;i+=length;}else{lit(raw[i]);i++;}}
 lit(256);if(count)z.push(bits&255);let a=1,b=0;for(const v of raw){a=(a+v)%65521;b=(b+a)%65521;}z.push(...be((b<<16)|a));
 function chunk(name,bytes){let type=Array.from(name,c=>c.charCodeAt(0)),c=0xffffffff;for(const v of type)c=ct[(c^v)&255]^(c>>>8);for(const v of bytes)c=ct[(c^v)&255]^(c>>>8);return [Uint8Array.from([...be(bytes.length),...type]),Uint8Array.from(bytes),Uint8Array.from(be((c^0xffffffff)>>>0))]}
 const parts=[Uint8Array.from([137,80,78,71,13,10,26,10]),...chunk("IHDR",[...be(w),...be(h),8,6,0,0,0]),...chunk("IDAT",z),...chunk("IEND",[])];const out=new Uint8Array(parts.reduce((n,x)=>n+x.length,0));let p=0;for(const v of parts){out.set(v,p);p+=v.length;}return out;
}
function bakeSpectrum(png,config){
 const n=512,N=n*n,tau=2*Math.PI,{period,cap,slopeRange,seed,low,high,peak,angleSpread}=config;
 let state=seed>>>0;const rnd=()=>{state=(Math.imul(state,1664525)+1013904223)>>>0;return state/4294967296};
 let candidates=[];for(let ky=-high;ky<=high;ky++)for(let kx=1;kx<=high;kx++){
  let k=Math.hypot(kx,ky),a=Math.atan2(ky,kx);if(k<low||k>high||Math.abs(a)>angleSpread)continue;
  let w=Math.exp(-.5*(Math.log(k/peak)/.38)**2)*Math.max(.01,Math.cos(a))**2.2*(.35+.65*rnd());
  candidates.push({kx,ky,score:-Math.log(Math.max(1e-8,rnd()))/Math.max(.001,w),amp:Math.sqrt(w)});
 }
 candidates.sort((a,b)=>a.score-b.score);
 const modes=candidates.slice(0,config.modes).map(m=>({...m,phase:rnd()*tau})),rms=Math.sqrt(modes.reduce((s,m)=>s+.5*m.amp*m.amp,0));
 const h=new Float32Array(N),gx=new Float32Array(N),gy=new Float32Array(N),lap=new Float32Array(N);
 for(const m of modes){
  const kx=tau*m.kx/period,ky=tau*m.ky/period,amp=m.amp/rms,sx=new Float64Array(n),cx=new Float64Array(n),sy=new Float64Array(n),cy=new Float64Array(n);
  for(let i=0;i<n;i++){let a=tau*m.kx*(i+.5)/n+m.phase,b=tau*m.ky*(i+.5)/n;sx[i]=Math.sin(a);cx[i]=Math.cos(a);sy[i]=Math.sin(b);cy[i]=Math.cos(b);}
  for(let y=0;y<n;y++)for(let x=0,i=y*n;x<n;x++,i++){let s=sx[x]*cy[y]+cx[x]*sy[y],c=cx[x]*cy[y]-sx[x]*sy[y];h[i]+=amp*s;gx[i]+=amp*c*kx;gy[i]+=amp*c*ky;lap[i]+=amp*s*(kx*kx+ky*ky);}
 }
 const data=new Uint8Array(N*4),crest=new Float32Array(N),sat=x=>Math.max(0,Math.min(1,x)),smooth=(a,b,x)=>{let t=sat((x-a)/(b-a));return t*t*(3-2*t)};
 let hs=0,sl=0,clip=0,coverage=0,maxHeight=0,crestCount=0;
 for(let i=0;i<N;i++){
  const s=Math.tanh(.58*h[i]),d=.58*(1-s*s),dd=-1.16*s*d,height=cap*(s+.12*(s*s-.35)),first=cap*d*(1+.24*s),second=cap*(dd*(1+.24*s)+.24*d*d),sx=gx[i]*first,sy=gy[i]*first;
  const curvature=first*lap[i]-second*(gx[i]*gx[i]+gy[i]*gy[i]),k=tau*peak/period,energy=curvature/Math.max(.00001,cap*k*k);
  crest[i]=smooth(.51,.85,s)*smooth(.36,1.05,energy);
  if(crest[i]>.25)crestCount++;
  hs+=height*height;sl+=sx*sx+sy*sy;maxHeight=Math.max(maxHeight,Math.abs(height));if(Math.abs(sx)>slopeRange||Math.abs(sy)>slopeRange)clip++;
  data[4*i]=Math.round(sat(.5+.5*height/(cap*1.16))*255);data[4*i+1]=Math.round(sat(.5+.5*sx/slopeRange)*255);data[4*i+2]=Math.round(sat(.5+.5*sy/slopeRange)*255);
 }
 function sample(x,y){let a=Math.floor(x),f=x-a,i=((a%n+n)%n)+y*n,j=(((a+1)%n+n)%n)+y*n;return crest[i]*(1-f)+crest[j]*f}
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){let i=x+y*n,w=n/period*config.wake,c=crest[i],wake=.58*sample(x+w*.8,y)+.22*sample(x+w*2.1,y)+.12*sample(x+w*3.8,y);let a=sat(Math.max(c,wake*.72));data[i*4+3]=Math.round(a*255);coverage+=a;}
 return {bytes:png(n,n,data),stats:{period,modeCount:modes.length,rmsHeight:Math.sqrt(hs/N),rmsSlope:Math.sqrt(sl/N),maxHeight,clipFraction:clip/N,crestFraction:crestCount/N,meanFoam:coverage/N}};
}
const configs=[
  {
    "name": "swell",
    "period": 307,
    "cap": 0.54,
    "slopeRange": 0.44,
    "seed": 437291,
    "low": 5,
    "high": 19,
    "peak": 10,
    "angleSpread": 0.77,
    "modes": 56,
    "wake": 1.7
  },
  {
    "name": "wind",
    "period": 137,
    "cap": 0.31,
    "slopeRange": 0.65,
    "seed": 791173,
    "low": 9,
    "high": 31,
    "peak": 17,
    "angleSpread": 1.05,
    "modes": 72,
    "wake": 0.8
  },
  {
    "name": "chop",
    "period": 53,
    "cap": 0.18,
    "slopeRange": 0.96,
    "seed": 195179,
    "low": 11,
    "high": 43,
    "peak": 24,
    "angleSpread": 1.16,
    "modes": 80,
    "wake": 0.28
  }
];
for(const c of configs){const r=bakeSpectrum(png,c);writeFileSync("materials/ocean_spectral_"+c.name+".png",r.bytes);console.log(c.name,r.stats);}
