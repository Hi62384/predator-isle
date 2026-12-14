// Original periodic epidermal microstructure, no mesh or pose changes.
import {writeFileSync} from "node:fs";
function png(w,h,data){
 const be=n=>[(n>>>24)&255,(n>>>16)&255,(n>>>8)&255,n&255],ct=Array.from({length:256},(_,i)=>{let c=i;for(let j=0;j<8;j++)c=c&1?0xedb88320^(c>>>1):c>>>1;return c>>>0});
 const raw=new Uint8Array(h*(w*3+1));for(let y=0;y<h;y++){let row=y*(w*3+1);raw[row]=1;for(let x=0;x<w*3;x++)raw[row+x+1]=(data[y*w*3+x]-(x>=3?data[y*w*3+x-3]:0))&255;}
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
 const parts=[Uint8Array.from([137,80,78,71,13,10,26,10]),...chunk("IHDR",[...be(w),...be(h),8,2,0,0,0]),...chunk("IDAT",z),...chunk("IEND",[])];const out=new Uint8Array(parts.reduce((n,x)=>n+x.length,0));let p=0;for(const v of parts){out.set(v,p);p+=v.length;}return out;
}
function epidermis(png){
 const n=512, h=new Float32Array(n*n), masks=new Uint8Array(n*n*3), norm=new Uint8Array(n*n*3);
 const hash=(x,y,k)=>{let q=Math.imul(x,374761393)^Math.imul(y,668265263)^Math.imul(k,1274126177);q=Math.imul(q^(q>>>13),1274126177);return ((q^(q>>>16))>>>0)/4294967296};
 const wrap=(x,m)=>(x%m+m)%m;
 const smooth=(a,b,x)=>{let t=Math.max(0,Math.min(1,(x-a)/(b-a)));return t*t*(3-2*t)};
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
  // Triangular microfold islands, irregular follicle depressions and
  // independent low-frequency variation in sebum/pigment. Tile is periodic.
  let u=x/n,v=y/n,px=u*64+.28*Math.sin(v*Math.PI*8),py=v*64+.23*Math.sin(u*Math.PI*10);
  let a=Math.floor(px),b=Math.floor(py),d0=9,d1=9,pore=0;
  for(let j=-1;j<=1;j++)for(let i=-1;i<=1;i++){
   let ix=a+i,iy=b+j,wx=wrap(ix,64),wy=wrap(iy,64),sx=ix+.16+.68*hash(wx,wy,3),sy=iy+.16+.68*hash(wx,wy,5);
   let dx=px-sx,dy=py-sy,d=dx*dx+dy*dy;
   if(d<d0){d1=d0;d0=d}else if(d<d1)d1=d;
   let size=.065+.09*hash(wx,wy,9);
   pore=Math.max(pore,Math.exp(-d/(size*size))*(.4+.6*hash(wx,wy,11)));
  }
  const gap=Math.sqrt(d1)-Math.sqrt(d0),crease=Math.exp(-Math.pow(gap/.075,2));
  const macro=.5+.21*Math.sin(2*Math.PI*(3*u+2*v)+.8*Math.sin(2*Math.PI*v))+.13*Math.sin(2*Math.PI*(5*v-2*u));
  const small=.5+.22*Math.sin(2*Math.PI*(17*u+19*v)+1.1*Math.sin(2*Math.PI*(7*u-3*v)))+.13*Math.sin(2*Math.PI*(23*u-11*v));
  const i=y*n+x;
  h[i]=-.24*pore-.095*crease+.038*(small-.5);
  masks[3*i]=Math.round(255*Math.min(1,.62*pore+.35*crease));
  masks[3*i+1]=Math.round(255*Math.max(0,Math.min(1,macro*.7+small*.3)));
  masks[3*i+2]=Math.round(255*Math.max(0,Math.min(1,.52+.21*(macro-.5)+.30*crease-.18*pore)));
 }
 let magnitude=0;
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
  const dx=(h[y*n+wrap(x-1,n)]-h[y*n+wrap(x+1,n)])*1.9,dy=(h[wrap(y-1,n)*n+x]-h[wrap(y+1,n)*n+x])*1.9,l=Math.hypot(dx,dy,1),i=(y*n+x)*3;
  norm[i]=Math.round(255*(.5+.5*dx/l));norm[i+1]=Math.round(255*(.5+.5*dy/l));norm[i+2]=Math.round(255*(.5+.5/l));magnitude+=Math.hypot(dx,dy);
 }
 return {normal:png(n,n,norm),masks:png(n,n,masks),meanSlope:magnitude/(n*n)};
}
const m=epidermis(png);writeFileSync("assets/player/hands/skin_epidermis_normal.png",m.normal);writeFileSync("assets/player/hands/skin_epidermis_channels.png",m.masks);console.log(m.meanSlope);
