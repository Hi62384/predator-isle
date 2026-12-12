// Original offline fallback for the lunar disc. Run from repository root.
import {mkdirSync,writeFileSync} from "node:fs";
function bakeMoon(w=256){
 const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(b,x)),mix=(a,b,t)=>a+(b-a)*t;
 function hash(x,y,z){let n=Math.imul(x,374761393)^Math.imul(y,668265263)^Math.imul(z,1274126177);n=Math.imul(n^(n>>>13),1274126177);return ((n^(n>>>16))>>>0)/4294967295}
 function noise(x,y,z){let ix=Math.floor(x),iy=Math.floor(y),u=x-ix,v=y-iy;u=u*u*(3-2*u);v=v*v*(3-2*v);return mix(mix(hash(ix,iy,z),hash(ix+1,iy,z),u),mix(hash(ix,iy+1,z),hash(ix+1,iy+1,z),u),v)}
 // Original approximate near-side maria distribution and impact field,
 // not a copy of NASA's photograph. Texture is intentionally non-uniform.
 const basins=[[-.51,.12,.29,.39],[-.35,-.29,.31,.23],[.04,-.34,.25,.20],[.31,-.11,.22,.30],[.48,.16,.24,.28],[.23,.40,.20,.16],[-.35,.45,.25,.18],[.63,-.34,.14,.15],[-.11,.08,.17,.18]];
 const craters=[];for(let i=0;i<560;i++){const x=hash(i,81,11)*2-1,y=hash(i,19,43)*2-1;if(x*x+y*y>.98)continue;const r=.010+Math.pow(hash(i,97,28),5)*.105;craters.push([x,y,r,hash(i,44,2)]);}
 // A few bright ejecta systems.
 craters.push([-.16,.62,.068,.98],[-.38,.04,.058,.92],[.38,-.42,.045,.94],[-.54,-.28,.045,.85]);
 let pixels=new Uint8Array(w*w*4);
 for(let j=0;j<w;j++)for(let i=0;i<w;i++){
    let x=(i+.5)/w*2-1,y=(j+.5)/w*2-1;
    let n=noise(x*8,y*8,7),n2=noise(x*21,y*21,11),n3=noise(x*60,y*60,23);
    let warpX=x+(n-.5)*.16+(n2-.5)*.065,warpY=y+(noise(x*10,y*10,17)-.5)*.16;
    let maria=0;for(const [bx,by,rx,ry] of basins){let a=(warpX-bx)/rx,b=(warpY-by)/ry,t=Math.sqrt(a*a+b*b);let f=clamp((1.14-t)/.34);maria=Math.max(maria,f*f*(3-2*f));}
    let lum=.69-maria*.30+(n-.5)*.15+(n2-.5)*.13+(n3-.5)*.11;
    for(const [cx,cy,r,h] of craters){let dx=x-cx,dy=y-cy;if(Math.abs(dx)>r*1.9||Math.abs(dy)>r*1.9)continue;let d=Math.hypot(dx,dy)/r;if(d>1.9)continue;let rim=Math.exp(-Math.pow((d-.98)/.105,2));let floor=Math.exp(-Math.pow(d/.67,4));lum+=rim*(.09+.13*h)-floor*(.04+.055*h);if(h>.89){let ang=Math.atan2(dy,dx),rays=Math.pow(Math.max(0,Math.sin(ang*11+h*12)*Math.sin(ang*4+1.2)),3);lum+=rays*Math.max(0,1.8-d)*.065}}
    let v=Math.round(clamp(lum,.17,.96)*255),idx=(j*w+i)*4;pixels[idx]=pixels[idx+1]=pixels[idx+2]=v;pixels[idx+3]=255;
 }return pixels;
}
function png(w,h,data){
 const be=n=>[(n>>>24)&255,(n>>>16)&255,(n>>>8)&255,n&255];
 const ct=Array.from({length:256},(_,i)=>{let c=i;for(let j=0;j<8;j++)c=c&1?0xedb88320^(c>>>1):c>>>1;return c>>>0});
 const concat=parts=>{let out=new Uint8Array(parts.reduce((n,p)=>n+p.length,0)),off=0;for(const p of parts){out.set(p,off);off+=p.length}return out};
 function chunk(name,bytes){let type=Array.from(name,c=>c.charCodeAt(0)),c=0xffffffff;for(const b of type)c=ct[(c^b)&255]^(c>>>8);for(const b of bytes)c=ct[(c^b)&255]^(c>>>8);return concat([be(bytes.length),type,bytes,be((c^0xffffffff)>>>0)])}
 let raw=new Uint8Array(h*(w*4+1));for(let y=0;y<h;y++)raw.set(data.subarray(y*w*4,(y+1)*w*4),y*(w*4+1)+1);
 let blocks=[[0x78,0x01]],a=1,b=0;for(let i=0;i<raw.length;i+=65535){let n=Math.min(65535,raw.length-i);blocks.push([i+n===raw.length?1:0,n&255,n>>>8,(~n)&255,((~n)>>>8)&255],raw.subarray(i,i+n));for(let j=i;j<i+n;j++){a=(a+raw[j])%65521;b=(b+a)%65521}}
 blocks.push(be((b<<16)|a));
 return concat([[137,80,78,71,13,10,26,10],chunk("IHDR",[...be(w),...be(h),8,6,0,0,0]),chunk("IDAT",concat(blocks)),chunk("IEND",[])]);
}
mkdirSync("assets/sky",{recursive:true});
writeFileSync("assets/sky/moon_surface.png",png(256,256,bakeMoon()));
