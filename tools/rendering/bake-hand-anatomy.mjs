// Rebuild detail on the already sculpted CC0 rig without changing geometry or the original albedo.
import {readFileSync,writeFileSync} from "node:fs";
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
function bake(g,bytes,side){
 const d=new DataView(bytes.buffer,bytes.byteOffset,bytes.byteLength),count=g.accessors[0].count,ixCount=g.accessors[5].count;
 const p=Array.from({length:count},(_,i)=>Array.from({length:3},(_,k)=>d.getFloat32(g.bufferViews[0].byteOffset+i*12+k*4,true)));
 const n=Array.from({length:count},(_,i)=>Array.from({length:3},(_,k)=>d.getFloat32(g.bufferViews[1].byteOffset+i*12+k*4,true)));
 const uv=Array.from({length:count},(_,i)=>Array.from({length:2},(_,k)=>d.getFloat32(g.bufferViews[2].byteOffset+i*8+k*4,true)));
 const ix=Array.from({length:ixCount},(_,i)=>d.getUint16(g.bufferViews[5].byteOffset+i*2,true));
 const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(b,x)),smooth=(a,b,x)=>{let t=clamp((x-a)/(b-a));return t*t*(3-2*t)},gauss=x=>Math.exp(-x*x),norm=v=>{let l=Math.hypot(...v)||1;return v.map(x=>x/l)},sub=(a,b)=>a.map((v,i)=>v-b[i]),dot=(a,b)=>a.reduce((s,x,i)=>s+x*b[i],0);
 const global=g.nodes.map(()=>[0,0,0]);const visit=(i,par)=>{const node=g.nodes[i];global[i]=(node.translation||[0,0,0]).map((x,j)=>x+par[j]);for(const c of node.children||[])visit(c,global[i]);};visit(0,[0,0,0]);
 const knuckles=[],joints=[];
 for(let i=0;i<g.nodes.length;i++){const m=g.nodes[i].name?.match(/^finger([2-5])-([123])/);if(!m)continue;const k=+m[2];if(k===1)knuckles.push(global[i]);if(k>1){const parent=g.nodes.findIndex(node=>(node.children||[]).includes(i));joints.push({p:global[i],axis:norm(sub(global[i],global[parent]))});}}
 const w=1024,h=1600,tex=new Uint8Array(w*h*3),masks=new Uint8Array(w*h*3),covered=new Uint8Array(w*h);for(let i=0;i<w*h;i++){tex[3*i]=128;tex[3*i+1]=128;tex[3*i+2]=255;}
 // Joint-anchored nails, tendon routes and pigment zones.
 const nails=[];
 for(let i=0;i<g.nodes.length;i++){let m=g.nodes[i].name?.match(/^finger([1-5])-3/);if(!m)continue;let digit=+m[1],parent=g.nodes.findIndex(node=>(node.children||[]).includes(i));let axis=norm(sub(global[i],global[parent]));nails.push({p:global[i],axis,lateral:norm([-axis[2],0,axis[0]]),width:[0,.010,.0088,.0089,.0081,.0064][digit],length:[0,.032,.029,.027,.026,.021][digit]});}
 function anatomy(q,N){
  let [xx,y,z]=q,x=xx*side+.22*Math.max(z,0),dorsal=smooth(.05,.72,N[1]),palm=smooth(.15,.8,-N[1]);
  let c=.008+.010*Math.sin(z*22+.35)+.004*Math.sin(z*45),arm=smooth(-.108,-.065,z)*(1-smooth(.28,.36,z)),fork=smooth(-.112,-.082,z)*(1-smooth(.028,.13,z));
  let vein=dorsal*(.84*gauss((x-c)/.00225)*arm+.64*gauss((x-c+.026*(1-smooth(-.085,.07,z)))/.00155)*fork+.68*gauss((x+.023-.009*Math.sin(17*z+2))/.00195)*smooth(.015,.073,z)*(1-smooth(.30,.355,z))+.48*gauss((x-c-.020*(1-smooth(-.11,.012,z)))/.00125)*fork);
  let flush=0,nail=0,relief=0;
  for(const k of knuckles){let dz=z-k[2],dx=xx-k[0];
   if(Math.abs(dz)<.024&&Math.abs(dx)<.025){let bulb=gauss(dx/.010)*gauss(dz/.010)*dorsal;flush=Math.max(flush,bulb*.82);relief+=.00042*bulb;}
   if(z>k[2]&&z<.025){let t=clamp((z-k[2])/(.025-k[2]));let tx=k[0]*(1-.71*t)+side*.007*Math.sin(t*Math.PI);relief+=.00042*gauss((xx-tx)/(.0024+.0008*t))*smooth(0,.15,t)*(1-smooth(.78,1,t))*dorsal;}
  }
  for(const j of joints){let r=sub(q,j.p),ax=dot(r,j.axis),dist=Math.sqrt(Math.max(0,dot(r,r)-ax*ax));if(Math.abs(ax)>.009||dist>.020)continue;
   let fade=1-smooth(.010,.019,dist),bend=ax+.0012*Math.sin(r[0]*115+r[2]*48);
   let folds=(gauss((bend-.0015)/.00055)+.80*gauss((bend+.0018)/.00058)+.26*gauss((bend+.0043)/.00065))*fade*(.64*dorsal+palm);
   relief-=.00019*folds;flush=Math.max(flush,fade*.27*dorsal+folds*.24);
  }
  for(const a of nails){let r=sub(q,a.p),ax=dot(r,a.axis),lat=dot(r,a.lateral);if(ax<.003||ax>a.length+.005||Math.abs(lat)>a.width*1.45)continue;
   let upper=N[1]*.92-N[2]*a.axis[1]*.45,shape=(lat/a.width)**2+((ax-a.length*.67)/(a.length*.46))**2;
   let m=smooth(.22,.78,upper)*(1-smooth(.77,1.10,shape));nail=Math.max(nail,m);relief+=.00022*m;
   let cuticle=gauss((ax-a.length*.30)/.0011)*(1-smooth(.65,1.02,Math.abs(lat)/a.width))*smooth(.25,.75,upper);relief-=.00017*cuticle;
  }
  let detail=(smooth(-.116,-.068,z)*(1-smooth(.02,.075,z))*.65+smooth(0,.04,z)*(1-smooth(.09,.17,z))*.5)*(1-nail);
  relief-=.000028*gauss(Math.sin(z*735+1.7*Math.sin(x*67)+x*120)/.19)*detail*(.45*dorsal+palm);
  return [clamp(vein*(1-nail)),clamp(flush*(1-nail)),clamp(nail),relief];
 }
 function height(q,normal){
 const [xx,y,z]=q,x=xx*side+.22*Math.max(z,0),dorsal=smooth(.12,.78,normal[1]),palm=smooth(.22,.85,-normal[1]);let v=0;
 // Two meandering longitudinal veins, then finer bifurcations over the
 // back of the hand. All distances are metres, not screen-space noise.
 let c=.008+.010*Math.sin(z*22+.35)+.004*Math.sin(z*45);
 let arm=smooth(-.102,-.055,z)*(1-smooth(.26,.36,z));
 v+=.00072*gauss((x-c)/.0031)*arm*dorsal;
 let fork=smooth(-.099,-.072,z)*(1-smooth(.015,.12,z));
 let c2=c-.022*(1-smooth(-.08,.075,z));
 v+=.00043*gauss((x-c2)/.00215)*fork*dorsal;
 let arm2=smooth(.025,.085,z)*(1-smooth(.29,.36,z));
 v+=.00042*gauss((x+.023-.009*Math.sin(17*z+2))/.0028)*arm2*dorsal;
 v+=.00028*gauss((x-c-.018*(1-smooth(-.09,.015,z)))/.0016)*fork*dorsal;
 // Finger joints have short curved crease pairs, not stripes over nails.
 for(const j of joints){const r=sub(q,j.p),ax=dot(r,j.axis),dist=Math.sqrt(Math.max(0,dot(r,r)-ax*ax));if(Math.abs(ax)>.006||dist>.020)continue;let fade=1-smooth(.012,.020,dist);v-=.00023*fade*(.6*dorsal+palm)*(gauss((ax-.0016)/.00075)+.76*gauss((ax+.0019)/.00072));}
 // Soft palm folds and wrist creases, masked to the relevant surfaces.
 const palmRegion=smooth(-.12,-.09,z)*(1-smooth(-.02,.006,z))*(1-smooth(.025,.055,Math.abs(x)));
 v-=.00035*palm*palmRegion*gauss((z+.052+.42*x+.14*x*x/.035)/.0014);
 v-=.00023*palm*palmRegion*gauss((z+.080-.23*x)/.0011);
 v-=.00018*palm*gauss((z-.005+.16*x)/.0013)*(1-smooth(.018,.045,Math.abs(x)));
 return v+anatomy(q,normal)[3];}
 let faces=0,pixels=0;
 for(let t=0;t<ix.length;t+=3){
 let ia=ix[t],ib=ix[t+1],ic=ix[t+2],a=uv[ia],b=uv[ib],c=uv[ic],u1=b[0]-a[0],v1=b[1]-a[1],u2=c[0]-a[0],v2=c[1]-a[1],det=u1*v2-u2*v1;if(Math.abs(det)<1e-10)continue;faces++;
 let e1=sub(p[ib],p[ia]),e2=sub(p[ic],p[ia]),tangent=e1.map((x,k)=>(x*v2-e2[k]*v1)/det),bitangent=e1.map((x,k)=>(e2[k]*u1-x*u2)/det);
 let x0=Math.max(0,Math.floor(Math.min(a[0],b[0],c[0])*w-.5)),x1=Math.min(w-1,Math.ceil(Math.max(a[0],b[0],c[0])*w-.5)),y0=Math.max(0,Math.floor(Math.min(a[1],b[1],c[1])*h-.5)),y1=Math.min(h-1,Math.ceil(Math.max(a[1],b[1],c[1])*h-.5));
 for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){let u=(x+.5)/w-a[0],v=(y+.5)/h-a[1],s=(u*v2-u2*v)/det,k=(u1*v-u*v1)/det,l=1-s-k;if(Math.min(s,k,l)<-1e-5)continue;
 let q=p[ia].map((z,j)=>z*l+p[ib][j]*s+p[ic][j]*k),N=norm(n[ia].map((z,j)=>z*l+n[ib][j]*s+n[ic][j]*k)),T=norm(tangent.map((v,j)=>v-N[j]*dot(tangent,N))),B=norm(bitangent.map((v,j)=>v-N[j]*dot(bitangent,N)-T[j]*dot(bitangent,T))),e=.00023;
 let sample=(axis,sign)=>height(q.map((v,j)=>v+axis[j]*e*sign),N);
 let dx=clamp(-(sample(T,1)-sample(T,-1))/(2*e),-.65,.65),dy=clamp(-(sample(B,1)-sample(B,-1))/(2*e),-.65,.65),nn=norm([dx,dy,1]);let at=y*w+x;if(!covered[at])pixels++;covered[at]=1;let m=anatomy(q,N);for(let j=0;j<3;j++){tex[at*3+j]=Math.round((nn[j]*.5+.5)*255);masks[at*3+j]=Math.round(m[j]*255);}
 }}
 // Pad UV islands into unused texels for filtered mipmaps.
 for(let iter=0;iter<8;iter++){let old=covered.slice();for(let y=1;y<h-1;y++)for(let x=1;x<w-1;x++){let i=y*w+x;if(old[i])continue;for(let j of [i-1,i+1,i-w,i+w])if(old[j]){tex.set(tex.subarray(j*3,j*3+3),i*3);masks.set(masks.subarray(j*3,j*3+3),i*3);covered[i]=1;break;}}}
 let relief=0,counts=[0,0,0];for(let i=0;i<w*h;i++){if(Math.abs(tex[3*i]-128)+Math.abs(tex[3*i+1]-128)>6)relief++;for(let j=0;j<3;j++)if(masks[3*i+j]>30)counts[j]++;}
 if(pixels<60000||relief<pixels*.025||counts.some(c=>c<pixels*.001))throw Error("Missing anatomical detail: "+JSON.stringify({pixels,relief,counts}));
 return {map:png(w,h,tex),mask:png(w,h,masks),faces,pixels,relief,counts,width:w,height:h};
}
function micro(){
 const w=256,h=256,data=new Uint8Array(w*h*3),f=new Float32Array(w*h);const rnd=(x,y,k)=>{let q=Math.imul(x,374761393)^Math.imul(y,668265263)^Math.imul(k,1274126177);q=Math.imul(q^(q>>>13),1274126177);return ((q^(q>>>16))>>>0)/4294967296};
 for(let y=0;y<h;y++)for(let x=0;x<w;x++){const u=x/4,v=y/4,i=Math.floor(u),j=Math.floor(v);let ht=0;for(let a=-1;a<=1;a++)for(let b=-1;b<=1;b++){let ix=i+a,iy=j+b,m=(ix+64)%64,n=(iy+64)%64,dx=u-ix-.22-.56*rnd(m,n,11),dy=v-iy-.22-.56*rnd(m,n,23);ht-=.22*Math.exp(-(dx*dx+dy*dy)*24)*( .55+.45*rnd(m,n,37));}ht+=.034*Math.sin(x*Math.PI/8+Math.sin(y*Math.PI/16))+.026*Math.sin(y*Math.PI/8+Math.sin(x*Math.PI/16));f[y*w+x]=ht;}
 for(let y=0;y<h;y++)for(let x=0;x<w;x++){let i=y*w+x,dx=(f[y*w+(x+255)%256]-f[y*w+(x+1)%256])*1.6,dy=(f[((y+255)%256)*w+x]-f[((y+1)%256)*w+x])*1.6,l=Math.hypot(dx,dy,1);data[3*i]=Math.round((.5+.5*dx/l)*255);data[3*i+1]=Math.round((.5+.5*dy/l)*255);data[3*i+2]=Math.round((.5+.5/l)*255);}
 return png(w,h,data);
}
for(const [side,sign] of [["left",-1],["right",1]]){const root="assets/player/hands/"+side;const m=bake(JSON.parse(readFileSync(root+".gltf","utf8")),new Uint8Array(readFileSync(root+".bin")),sign);writeFileSync(root+"_normal.png",m.map);writeFileSync(root+"_detail.png",m.mask);console.log(side,m.pixels,m.relief,m.counts);}
writeFileSync("assets/player/hands/skin_micro_normal.png",micro());
