// Direktvergleich: Referenz (gespiegelt) links, Rig rechts -> art/claude/vergleich-referenz.png
const fs=require('fs'),{PNG}=require('pngjs'),R=require('./rig.js');
const ref=PNG.sync.read(fs.readFileSync('../../art/reference/raw/ref-ben-mug.png'));
const f=R.renderFrame(R.DEFAULT,'idle',0,{sticker:false});const sc=6,N=80;
const o=new PNG({width:(N*2)*sc,height:N*sc});for(let p=0;p<o.width*o.height;p++)o.data.set([250,248,240,255],p*4);
const put=(x,y,r,g,b)=>{for(let yy=0;yy<sc;yy++)for(let xx=0;xx<sc;xx++)o.data.set([r,g,b,255],((y*sc+yy)*o.width+x*sc+xx)*4)};
for(let y=0;y<ref.height;y++)for(let x=0;x<ref.width;x++){const i=(y*ref.width+(ref.width-1-x))*4;if(ref.data[i+3]>128)put(x+2,y+6,ref.data[i],ref.data[i+1],ref.data[i+2]);}
for(let y=0;y<N;y++)for(let x=0;x<N;x++){const i=(y*N+x)*4;if(f[i+3])put(N+x,y,f[i],f[i+1],f[i+2]);}
fs.writeFileSync('../../art/claude/vergleich-referenz.png',PNG.sync.write(o));
