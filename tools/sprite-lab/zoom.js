// node zoom.js <anim> [scale] [x0 y0 w h]  -> art/claude/_zoom.png (alle Frames, Ausschnitt, vergrößert)
const fs=require('fs'),{PNG}=require('pngjs'),R=require('./rig.js');
const [anim='walk',sc=8,x0=14,y0=36,w=52,h=44]=process.argv.slice(2).map((v,i)=>i?+v:v);
const n=R.ANIMS[anim].n,cols=Math.min(n,4),rows=Math.ceil(n/cols),o=new PNG({width:cols*w*sc,height:rows*h*sc});
for(let p=0;p<o.width*o.height;p++)o.data.set([138,160,196,255],p*4);
for(let i=0;i<n;i++){const f=R.renderFrame(R.DEFAULT,anim,i,{sticker:false}),ox=(i%cols)*w*sc,oy=((i/cols)|0)*h*sc;
 for(let y=0;y<h;y++)for(let x=0;x<w;x++){const s=((y0+y)*80+x0+x)*4;if(!f[s+3])continue;for(let yy=0;yy<sc;yy++)for(let xx=0;xx<sc;xx++)o.data.set([f[s],f[s+1],f[s+2],255],((oy+y*sc+yy)*o.width+ox+x*sc+xx)*4);}}
fs.writeFileSync('../../art/claude/_zoom.png',PNG.sync.write(o));
