const fs=require("fs"),{PNG}=require("pngjs");
const png=PNG.sync.read(fs.readFileSync(process.argv[2]));
const m=new Map();
for(let p=0;p<png.width*png.height;p++){const i=p*4;if(png.data[i+3]<128)continue;const h="#"+[0,1,2].map(k=>png.data[i+k].toString(16).padStart(2,"0")).join("");m.set(h,(m.get(h)||0)+1);}
const rgb2hsl=h=>{let r=parseInt(h.slice(1,3),16)/255,g=parseInt(h.slice(3,5),16)/255,b=parseInt(h.slice(5,7),16)/255;const mx=Math.max(r,g,b),mn=Math.min(r,g,b);let l=(mx+mn)/2,s=0,hu=0;if(mx!==mn){const d=mx-mn;s=l>.5?d/(2-mx-mn):d/(mx+mn);hu=mx===r?(g-b)/d+(g<b?6:0):mx===g?(b-r)/d+2:(r-g)/d+4;hu*=60}return [hu|0,(s*100)|0,(l*100)|0]};
console.log([...m].sort((a,b)=>b[1]-a[1]).slice(0,40).map(([h,c])=>h+" "+c+" hsl"+rgb2hsl(h)).join("\n"));
