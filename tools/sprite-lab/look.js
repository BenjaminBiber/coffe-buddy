// node look.js <hats|hats2|face|neck> -> art/claude/_look.png : Zubehör groß (Kopf/Brust), darunter in Originalgröße
const fs=require('fs'),{PNG}=require('pngjs');const R=require('./rig.js');
const D=R.DEFAULT,v=(o,c)=>({...D,...o,colors:{...D.colors,...(c||{})}});
const set=process.argv[2]||'hats';
const hats=Object.keys(R.HATS).filter(k=>k!=='none'&&k!=='headphones');
const col={santa:'#c8504a',tophat:'#3c3844',cowboy:'#8a5a3a',chef:'#ece6dc',party:'#e07a9a',bow:'#c8504a',headband:'#c8504a',beanie:'#4c9a5c',pompom:'#3c74a4',cap:'#c8504a'};
const SETS={
 hats: hats.map(h=>v({hat:h},{accent:col[h]||'#e9b949'})),
 hats2: [...hats.map(h=>v({hat:h,hair:'short'},{accent:col[h]||'#e9b949'})), ...hats.slice(0,11).map((h,i)=>v({hat:h,hair:['none','long','afro','curly','bun','bob','ponytail','quiff','buzz','sidepart','sides'][i]},{accent:col[h]||'#e9b949'}))],
 face: [...Object.keys(R.GLASSES).filter(k=>k!=='none').map(g=>v({glasses:g})), ...Object.keys(R.GLASSES).filter(k=>k!=='none').map(g=>v({glasses:g,hair:'short'})), ...Object.keys(R.EXTRAS).filter(k=>k!=='none').map(e=>v({extra:e,hair:'short'})), ...Object.keys(R.BEARDS).filter(k=>k!=='none').map(b=>v({beard:b,hair:'short'}))],
 clothes: [...["dress","blazer","overalls","apron"].map(t=>v({top:t,item:"none"},{top:"#c8504a",accent:"#ece6dc"})), v({top:"dress",item:"none",hair:"long"},{top:"#8662b8",accent:"#e9b949",pants:"#2e2c36"}), v({top:"blazer",neck:"tie",item:"none",hair:"short"},{top:"#3c3844",accent:"#ece6dc"}), v({top:"overalls",item:"none",hair:"curly"},{top:"#ece6dc",pants:"#3e5a8c"}), v({top:"apron",item:"coffee",hair:"bun"},{top:"#ece6dc",accent:"#7a5a40"}), v({pants:"skirt",item:"none",hair:"ponytail"},{pants:"#3e5a8c",top:"#ece6dc"}), v({pants:"skirt",top:"tshirt",item:"none",hair:"bob"},{pants:"#c8504a"}), v({pants:"skirt",top:"dress",item:"none"}), v({pants:"shorts",top:"dress",item:"none",hair:"long"},{top:"#4c9a5c"}), v({top:"gown",neck:"diamonds",hat:"crown",item:"none",hair:"long"},{top:"#e07a9a",accent:"#ece6dc",hair:"#ecc66a"}), v({top:"gown",neck:"diamonds",item:"none",hair:"bun"},{top:"#5a7ed8",accent:"#e9b949"}), v({top:"gown",item:"none",hair:"bob"},{top:"#ece6dc",accent:"#8662b8"}), v({neck:"diamonds",item:"none",hair:"short"},{top:"#3c3844"}), v({neck:"diamonds",top:"blazer",item:"none",hair:"ponytail"},{top:"#8662b8",accent:"#ece6dc"}), v({neck:"diamonds",top:"dress",item:"none",hair:"curly"},{top:"#c8504a",accent:"#e9b949"})],
 neck: [...Object.keys(R.NECK).filter(k=>k!=='none').map(n=>v({neck:n,item:'none'},{accent:'#c8504a'})), ...Object.keys(R.NECK).filter(k=>k!=='none').map(n=>v({neck:n,item:'none',top:'shirt'},{accent:'#3c74a4',top:'#ece6dc'})), ...Object.keys(R.TOPS).map(t=>v({top:t,item:'none'},{top:'#c8504a',accent:'#ece6dc'}))],
};
const list=SETS[set], neck=set==='neck', body=set==='clothes';
const sc=body?5:neck?7:6,x0=body?20:neck?24:18,y0=body?26:neck?24:0,w=body?40:neck?36:48,h=body?52:neck?40:44,cols=neck?6:6,rows=Math.ceil(list.length/cols),H2=170,o=new PNG({width:Math.max(cols*w*sc,list.length*90),height:rows*h*sc+H2});
for(let p=0;p<o.width*o.height;p++)o.data.set([138,160,196,255],p*4);
const blit=(f,ox,oy,s,cx,cy,cw,ch)=>{for(let y=0;y<ch;y++)for(let x=0;x<cw;x++){const q=((cy+y)*80+cx+x)*4;if(!f[q+3])continue;for(let yy=0;yy<s;yy++)for(let xx=0;xx<s;xx++){const X=ox+x*s+xx,Y=oy+y*s+yy;if(X<o.width&&Y<o.height)o.data.set([f[q],f[q+1],f[q+2],255],(Y*o.width+X)*4);}}};
list.forEach((r,i)=>{blit(R.renderFrame(r,'idle',0,{sticker:false}),(i%cols)*w*sc,((i/cols)|0)*h*sc,sc,x0,y0,w,h);blit(R.renderFrame(r,'idle',0),i*88+2,rows*h*sc+6,2,0,0,80,80);});
fs.writeFileSync('../../art/claude/_look.png',PNG.sync.write(o));
