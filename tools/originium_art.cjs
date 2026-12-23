// Originium crystal art, drawn from scratch. Usage: node tools/originium_art.cjs [preview.png]
// Writes a seamless rock texture, its shine mask and the ore item animation to
// local/recruit/originium. All of it is small enough to embed in the assembly.
const fs=require('node:fs'),path=require('node:path');
const puppeteer=require(require.resolve('puppeteer',{paths:[path.join(__dirname,'../ONI_ARK/Scripts/extract_and_merge_hair')]}));
const out=path.join(__dirname,'../local/recruit/originium');
fs.mkdirSync(out,{recursive:true});
function draw(){
 let seed=20261;const rnd=()=>(seed=seed*16807%2147483647)/2147483647;
 const mix=(a,b,t)=>a.map((v,i)=>Math.round(v+(b[i]-v)*t)),rgb=(c,a=1)=>`rgba(${c.join()},${a})`;
 const trace=(g,p)=>{g.beginPath();p.forEach(([x,y],i)=>i?g.lineTo(x,y):g.moveTo(x,y));g.closePath()};
 // One faceted stone. The rim facets are smoked glass, the table in the middle
 // opens onto an amber core with the plume-like grain of the raw material.
 function gem(g,poly,o){
  const n=poly.length,cx=poly.reduce((s,p)=>s+p[0],0)/n,cy=poly.reduce((s,p)=>s+p[1],0)/n;
  const r=Math.sqrt(Math.abs(poly.reduce((s,p,i)=>{const q=poly[(i+1)%n];return s+p[0]*q[1]-q[0]*p[1]},0))/2/Math.PI);
  const t=o.table,ox=o.lean[0]*r,oy=o.lean[1]*r;
  const table=poly.map(([x,y],i)=>{const k=t*(i%2?.9:1.08);return[cx+ox+(x-cx)*k,cy+oy+(y-cy)*k]});
  g.save();trace(g,poly);g.clip();
  g.fillStyle='#3a1a0c';g.fillRect(cx-3*r,cy-3*r,6*r,6*r);
  poly.forEach((p,i)=>{
   const q=poly[(i+1)%n],a=table[i],b=table[(i+1)%n];
   const nx=(p[0]+q[0])/2-cx,ny=(p[1]+q[1])/2-cy,l=Math.hypot(nx,ny)||1;
   const lit=Math.max(0,(-nx*.55-ny*.84)/l),warm=Math.max(0,(nx*.75+ny*.66)/l)*o.glow;
   // The game multiplies the whole face by its darkness, so nothing here may
   // start out black: slate glass, honey on the side the core shines on.
   const outer=mix(mix([58,56,76],[168,180,212],lit*.8),[226,104,22],warm*.62);
   const inner=mix(mix([50,44,58],[126,132,160],lit*.6),[255,140,30],.12+warm*.6+.14*o.glow);
   const grad=g.createLinearGradient((p[0]+q[0])/2,(p[1]+q[1])/2,(a[0]+b[0])/2,(a[1]+b[1])/2);
   grad.addColorStop(0,rgb(outer));grad.addColorStop(1,rgb(inner));
   trace(g,[p,q,b,a]);g.fillStyle=grad;g.fill();
   // A second cut splits every other facet.
   if(i%2===0){trace(g,[p,q,a]);g.fillStyle=rgb(lit>.3?[190,205,232]:[0,0,0],lit>.3?.13:.2);g.fill()}
  });
  g.save();trace(g,table);g.clip();
  const core=g.createRadialGradient(cx+ox+.16*r,cy+oy+.05*r,0,cx+ox,cy+oy,r*t*1.35);
  const c0=mix([255,150,40],[255,246,190],o.glow),c1=mix([232,100,18],[255,170,36],o.glow),c2=mix([170,62,14],[250,112,16],o.glow);
  core.addColorStop(0,rgb(c0));core.addColorStop(.42,rgb(c1));core.addColorStop(1,rgb(c2));
  g.fillStyle=core;g.fillRect(cx-3*r,cy-3*r,6*r,6*r);
  // Plumes: short curved strokes on both sides of a few leaning stems.
  for(let k=0;k<o.plumes;k++){
   const sx=cx+ox+(k-(o.plumes-1)/2)*r*t*.62+(rnd()-.5)*.1*r,sy=cy+oy+r*t*(.85+.2*rnd()),up=-Math.PI/2+(rnd()-.5)*.6,len=r*t*(1.15+.5*rnd());
   for(let j=0;j<15;j++){
    const f=j/15,x=sx+Math.cos(up)*len*f,y=sy+Math.sin(up)*len*f,w=r*t*(.3+.08*rnd())*(1-f*.8);
    for(const side of[-1,1]){
     g.beginPath();g.moveTo(x,y);
     g.quadraticCurveTo(x+side*w*.75,y+w*.12,x+side*w*1.05,y-w*.62);
     g.lineWidth=Math.max(1,r*t*.036*(1-f*.3));g.strokeStyle=rgb([128,36,4],.55);g.stroke();
    }
   }
  }
  // Smoked glass falls across one corner of the opening.
  const s=o.shade,a=table[s%n],b=table[(s+1)%n],c=table[(s+2)%n];
  trace(g,[a,b,c,[cx+ox+(a[0]-cx)*.12,cy+oy+(a[1]-cy)*.12]]);g.fillStyle='rgba(60,22,18,.3)';g.fill();
  trace(g,[a,b,[cx+ox,cy+oy]]);g.fillStyle='rgba(120,140,180,.10)';g.fill();
  if(o.mark){
   const mx=cx+ox+.12*r*t,my=cy+oy-.3*r*t,m=.34*r*t;
   g.translate(mx,my);g.rotate(o.mark);g.lineJoin='miter';
   for(const[w,col]of[[m*1.25,'rgba(255,120,20,.28)'],[m*.72,'rgba(255,150,40,.6)'],[m*.42,'#fff0c0']]){g.lineWidth=w;g.strokeStyle=col;g.strokeRect(-m,-m,2*m,2*m)}
  }
  g.restore();
  // Cut edges catch the light, brighter to the upper left.
  g.lineJoin='round';
  poly.forEach((p,i)=>{
   const a=table[i],q=table[(i+1)%n],up=Math.max(0,(-(p[0]-cx)*.5-(p[1]-cy)*.86)/r);
   g.beginPath();g.moveTo(...p);g.lineTo(...a);g.lineWidth=Math.max(.8,r*.022);g.strokeStyle=rgb([255,226,190],.24+.5*Math.min(1,up));g.stroke();
   g.beginPath();g.moveTo(...a);g.lineTo(...q);g.lineWidth=Math.max(1,r*.03);g.strokeStyle=up>.25?'rgba(255,244,222,.8)':rgb([255,206,112],.4+.4*o.glow);g.stroke();
  });
  g.restore();
 }
 const make=(w,h=w)=>{const c=document.createElement('canvas');c.width=w;c.height=h;return[c,c.getContext('2d')]};
 // ---- seamless rock face: Voronoi crystals on a torus
 const N=1024,sites=[];
 for(let tries=0;sites.length<22&&tries<9000;tries++){
  const p=[rnd()*N,rnd()*N],gap=tries<4500?190:150;
  const d=(a,b)=>{let x=Math.abs(a-b);return Math.min(x,N-x)};
  if(sites.every(q=>Math.hypot(d(p[0],q[0]),d(p[1],q[1]))>gap))sites.push(p);
 }
 const cell=([x,y])=>{
  let poly=[[x-N/2,y-N/2],[x+N/2,y-N/2],[x+N/2,y+N/2],[x-N/2,y+N/2]];
  for(const q of sites)for(const dx of[-N,0,N])for(const dy of[-N,0,N]){
   const a=q[0]+dx-x,b=q[1]+dy-y,l=Math.hypot(a,b);
   if(l<1||l>N*.8)continue;
   const side=p=>((p[0]-x)*a+(p[1]-y)*b)/l-l/2,next=[];
   poly.forEach((p,i)=>{const r=poly[(i+1)%poly.length],u=side(p),v=side(r);
    if(u<=0)next.push(p);
    if(u*v<0)next.push([p[0]+(r[0]-p[0])*u/(u-v),p[1]+(r[1]-p[1])*u/(u-v)])});
   poly=next;
  }
  // Drop slivers, then leave a dark seam between neighbours.
  poly=poly.filter((p,i)=>{const q=poly[(i+1)%poly.length];return Math.hypot(p[0]-q[0],p[1]-q[1])>14});
  return poly.map(([px,py])=>[x+(px-x)*.965,y+(py-y)*.965]);
 };
 const [rock,g]=make(N),[mask,m]=make(N);
 g.fillStyle='#120c14';g.fillRect(0,0,N,N);m.fillStyle='#000';m.fillRect(0,0,N,N);
 sites.forEach((s,i)=>{
  const poly=cell(s);if(poly.length<4)return;
  const bright=[1,.6,.85,.45,.95,.7][i%6];
  const o={table:.62+.08*rnd(),lean:[(rnd()-.5)*.14,(rnd()-.5)*.14],glow:bright,plumes:bright>.5?3:2,shade:Math.floor(rnd()*poly.length),mark:i%3===0?.55+.5*rnd():0};
  const keep=seed;
  for(const dx of[-N,0,N])for(const dy of[-N,0,N]){
   const moved=poly.map(([x,y])=>[x+dx,y+dy]);
   if(moved.every(p=>p[0]<0)||moved.every(p=>p[0]>N)||moved.every(p=>p[1]<0)||moved.every(p=>p[1]>N))continue;
   seed=keep;gem(g,moved,o);
   const cx=moved.reduce((a,p)=>a+p[0],0)/moved.length,cy=moved.reduce((a,p)=>a+p[1],0)/moved.length;
   moved.forEach((p,k)=>{const q=moved[(k+1)%moved.length],lit=Math.max(0,-((p[1]+q[1])/2-cy))/90;
    trace(m,[p,q,[cx,cy]]);m.fillStyle=`rgb(${[0,0,0].fill(Math.round(70+165*Math.min(1,lit))).join()})`;m.fill()});
  }
 });
 // ---- loose ore. Lumps are drawn at 2 px per animation unit.
 const stone=(sides,r,squash,turn,jag)=>Array.from({length:sides},(_,i)=>{const a=turn+i*2*Math.PI/sides,k=r*(1+jag*((i*7%5)/5-.4));return[Math.cos(a)*k,Math.sin(a)*k*squash]});
 function lump(list,w,h){
  const [c,k]=make(w,h);
  for(const [x,y,poly,o] of list){
   const p=poly.map(([a,b])=>[a+x,b+y]);
   k.lineJoin='round';trace(k,p);k.lineWidth=11;k.strokeStyle='#1d0f12';k.stroke();
   gem(k,p,o);
  }
  return c;
 }
 const look=(glow,mark=0,shade=0)=>({table:.6,lean:[.04,-.02],glow,plumes:3,shade,mark});
 const ore=[
  lump([[58,50,stone(7,44,.86,.3,.16),look(.85,.75)]],116,100),
  lump([[48,82,stone(6,38,.9,.9,.2),look(.65,0,2)],[104,64,stone(7,54,.94,.2,.15),look(.95,.8)]],168,128),
  lump([[52,112,stone(6,42,.86,.4,.2),look(.6,0,1)],[176,108,stone(6,46,.88,.1,.18),look(.8,0,3)],[112,76,stone(8,68,.98,.25,.12),look(.95,.8)]],232,162)];
 // The reference stone: a round brilliant with the mark near the crown.
 const [icon,ig]=make(256);
 const body=stone(9,116,1,-.35,.05).map(([x,y])=>[x+128,y+128]);
 ig.lineJoin='round';trace(ig,body);ig.lineWidth=14;ig.strokeStyle='#1d0f12';ig.stroke();
 gem(ig,body,{table:.66,lean:[.05,-.02],glow:.95,plumes:4,shade:5,mark:.78});
 return{rock:rock.toDataURL('image/png'),jpg:rock.toDataURL('image/jpeg',.93),mask:mask.toDataURL('image/jpeg',.88),
  sprites:[...ore,icon].map(c=>({w:c.width,h:c.height,url:c.toDataURL()}))};
}
function pack(sprites){
 // Fixed layout with 8 px gutters. The three lumps in a row, the icon below.
 const W=512,H=512,at=[[8,8],[140,8],[8,152],[248,152]];
 return{W,H,at};
}
const hash=s=>{let h=0;for(const c of s.toLowerCase())h=(c.charCodeAt(0)+h*65599)|0;return h};
class Bytes{
 constructor(){this.parts=[]}
 i(...v){for(const n of v){const b=Buffer.alloc(4);b.writeInt32LE(n|0);this.parts.push(b)}return this}
 f(...v){for(const n of v){const b=Buffer.alloc(4);b.writeFloatLE(n);this.parts.push(b)}return this}
 raw(s){this.parts.push(Buffer.from(s,'latin1'));return this}
 s(s){return this.i(Buffer.byteLength(s)).raw(s)}
 save(f){fs.writeFileSync(f,Buffer.concat(this.parts))}
}
(async()=>{
 const b=await puppeteer.launch({headless:true});
 try{
  const page=await b.newPage();
  const art=await page.evaluate(`(${draw})()`);
  const save=(name,url)=>fs.writeFileSync(path.join(out,name),Buffer.from(url.split(',')[1],'base64'));
  save('rock.jpg',art.jpg);save('shine.jpg',art.mask);
  const {W,H,at}=pack(art.sprites);
  const atlas=await page.evaluate(async(sprites,at,W,H)=>{
   const c=document.createElement('canvas');c.width=W;c.height=H;const g=c.getContext('2d');
   for(let i=0;i<sprites.length;i++){const im=new Image();im.src=sprites[i].url;await im.decode();g.drawImage(im,...at[i])}
   return c.toDataURL();
  },art.sprites,at,W,H);
  save('ore.png',atlas);
  // Units: 200 to a cell, y downwards, origin half a cell up,
  // where the collider of an ore item puts its transform. The game
  // cuts the icon from a symbol that has to share the clip's name, "ui".
  const clips=['idle1','idle2','idle3','ui'],symbols=['ore','ore','ore','ui'],names=['ore','ui'];
  const build=new Bytes().raw('BILD').i(10,names.length,clips.length).s('ark_originium');
  const anim=new Bytes().raw('ANIM').i(5,clips.length,clips.length,clips.length);
  art.sprites.forEach((s,i)=>{
   const [x,y]=at[i],w=s.w,h=s.h,cy=i<3?100-h/2:0;
   if(symbols.indexOf(symbols[i])===i)build.i(hash(symbols[i]),hash(symbols[i]),0,0,symbols.filter(n=>n===symbols[i]).length);
   build.i(i%3,1,0).f(0,cy,w,h,x/W,y/H,(x+w)/W,(y+h)/H);
  });
  const table=bytes=>{bytes.i(names.length);for(const n of names)bytes.i(hash(n)).s(n);return bytes};
  table(build).save(path.join(out,'ore_build.bytes'));
  art.sprites.forEach((s,i)=>{
   const symbol=symbols[i];
   anim.s(clips[i]).i(hash(symbol)).f(30).i(1).f(0,i<3?100-s.h/2:0,s.w,s.h).i(1)
    .i(hash(symbol),i%3,hash(symbol),0).f(1,1,1,1, 1,0,0,1,0,0, 0);
  });
  table(anim.i(1)).save(path.join(out,'ore_anim.bytes'));
  if(process.argv[2]){
   await page.setViewport({width:1500,height:760});
   await page.setContent(`<body style="margin:0;background:#3b4a50"><div style="position:absolute;width:760px;height:760px;background:url(${art.rock});background-size:380px"></div>
    ${art.sprites.map((s,i)=>`<img src="${s.url}" style="position:absolute;left:${800+[0,170,370,0][i]}px;top:${i<3?60:270}px${i==3?';width:420px':''}">`).join('')}
    ${art.sprites.map((s,i)=>`<img src="${s.url}" style="position:absolute;left:${1260+i*58}px;top:300px;width:${i<3?s.w/3:44}px">`).join('')}</body>`);
   await page.screenshot({path:process.argv[2]});
  }
  console.log(fs.readdirSync(out).map(f=>f+' '+fs.statSync(path.join(out,f)).size).join('\n'));
 }finally{await b.close()}
})();
