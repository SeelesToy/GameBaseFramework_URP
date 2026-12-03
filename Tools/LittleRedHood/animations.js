'use strict';
// Pixel-sized character rig: 8 Spine units per source pixel, 12 fps held poses.
const PIXEL=8, FPS=12;
const BASE=Object.freeze({mx:0,my:0,hx:0,hy:0,hips:0,torso:0,head:0,headY:0,cape:0,skirt:0,tb:0,sb:0,tf:0,sf:0,ab:0,fb:15,hb:0,af:65,ff:0,hf:0,sword:-90,item:0,itemScale:1});
// Large hood half-width=112; floor contact requires hips at y=112.
const DOWN=Object.freeze({...BASE,hy:24,hips:-90,cape:5,ab:25,fb:0,af:15,ff:20,sword:-90});
// Positive hip rotation places the head behind the feet, face upward.
const BACK_DOWN=Object.freeze({...BASE,hy:24,hips:90,cape:0,ab:-25,fb:0,af:-15,ff:-20,sword:-90});
const ROT={hips:'hips',torso:'torso',head:'head',cape:'cape',skirt:'skirt',tb:'thigh_back',sb:'shin_back',tf:'thigh_front',sf:'shin_front',ab:'upperarm_back',fb:'forearm_back',hb:'hand_back',af:'upperarm_front',ff:'forearm_front',hf:'hand_front',item:'item'};
const round=n=>Math.round(n*10000)/10000;
const pose=p=>({...BASE,...p});
const key=(time,p={},ease='smooth')=>({time,pose:pose(p),ease});
const event=(time,name,value=0,text='')=>({time,name,int:value,string:text});
const rotate=(x,y,d)=>{const a=d*Math.PI/180;return [x*Math.cos(a)-y*Math.sin(a),x*Math.sin(a)+y*Math.cos(a)];};
// Recalibrate this local source-mouth point when replacing the head sprites.
const DRINK_MOUTH=[44,32];
function solveDrinkPose(p){
  const m=rotate(...DRINK_MOUTH,p.head);m[1]+=88+p.headY;
  const hand=-p.hips-p.torso,g=rotate(8,-8,hand),l=rotate(0,28,hand+p.item);
  const x=m[0]-g[0]-l[0]-40,y=m[1]-g[1]-l[1]-64,c=(x*x+y*y-2*24*24)/(2*24*24);
  if(c < -1.00001 || c > 1.00001)throw Error('Pixel drink mouth exceeds 24 + 24 arm reach');
  const e=-Math.acos(Math.max(-1,Math.min(1,c)));
  let a=(Math.atan2(y,x)+Math.PI/2-Math.atan2(24*Math.sin(e),24+24*Math.cos(e)))*180/Math.PI;
  if(a>180)a-=360;
  return {...p,ab:a,fb:e*180/Math.PI,hb:hand-a-e*180/Math.PI};
}
// Keep the hilt on a horizontal line during the independent thrust. The
// forearm folds on the pullback, then extends while the fist holds its angle.
function solveThrustPose(p,hiltX){
  const body=p.hips+p.torso,hand=90-body,g=rotate(16,-4,hand);
  const target=rotate(hiltX-p.hx,144-88-p.hy-p.my,-body);
  const x=target[0]-g[0]+40,y=target[1]-g[1]-64;
  const c=(x*x+y*y-2*24*24)/(2*24*24);
  if(c < -1.00001 || c > 1.00001)throw Error('Pixel thrust exceeds 24 + 24 arm reach');
  const e=-Math.acos(Math.max(-1,Math.min(1,c)));
  const a=(Math.atan2(y,x)+Math.PI/2-Math.atan2(24*Math.sin(e),24+24*Math.cos(e)))*180/Math.PI;
  return {...p,af:a,ff:e*180/Math.PI,hf:hand-a-e*180/Math.PI,sword:-90};
}
function sampleKeys(keys,markers){
  const duration=keys[keys.length-1].time,times=new Set(keys.map(k=>round(k.time)));
  for(let i=0;i/FPS<duration;i++)times.add(round(i/FPS));
  for(const e of markers)times.add(round(e.time));
  return [...times].sort((a,b)=>a-b).map(time=>{
    let i=0;while(i+1<keys.length&&keys[i+1].time<=time+.00001)i++;
    const a=keys[i],b=keys[i+1],p={...a.pose};
    if(b){const u=(time-a.time)/(b.time-a.time),v=a.ease==='linear'?u:u*u*(3-2*u);for(const f of Object.keys(BASE))p[f]+=(b.pose[f]-a.pose[f])*v;}
    for(const f of ['mx','my','hx','hy','headY'])p[f]=Math.round(p[f]/PIXEL)*PIXEL;
    for(const f of Object.keys(ROT))p[f]=Math.round(p[f]/5)*5;
    p.sword=Math.round(p.sword/15)*15;
    return {time,pose:p};
  });
}
// Check boot and large-hood corners. Correct penetration by whole source pixels.
function ground(p){
  let low=Infinity;
  for(const [hx,t,s] of [[-16,p.tb,p.sb],[16,p.tf,p.sf]]){
    const o=rotate(hx,-8,p.hips),k=rotate(0,-32,p.hips+t);
    for(const x of [-16,32])for(const y of [-48,8]){
      const f=rotate(x,y,p.hips+t+s);low=Math.min(low,88+p.hy+p.my+o[1]+k[1]+f[1]);
    }
  }
  const n=rotate(0,88+p.headY,p.hips+p.torso);
  for(const x of [-112,112])for(const y of [-16,176]){
    const h=rotate(x,y,p.hips+p.torso+p.head);low=Math.min(low,88+p.hy+p.my+n[1]+h[1]);
  }
  if(low<-.0001)p.hy+=Math.ceil(-low/PIXEL)*PIXEL;
}
function toAnimation(keys,markers=[],slots,drink=false,thrust=false){
  const samples=sampleKeys(keys,markers),bones={},hold=(time,v)=>({time,...v,curve:'stepped'});
  for(const k of samples){
    ground(k.pose);
    if(drink&&k.time>=.44&&k.time<=.83)k.pose=solveDrinkPose(k.pose);
    if(thrust){
      let low=Infinity;
      for(const [x,t,s]of[[-16,k.pose.tb,k.pose.sb],[16,k.pose.tf,k.pose.sf]]){
        const o=rotate(x,-8,k.pose.hips),q=rotate(0,-32,k.pose.hips+t);
        for(const bx of[-16,32])for(const by of[-48,8])low=Math.min(low,88+k.pose.hy+o[1]+q[1]+rotate(bx,by,k.pose.hips+t+s)[1]);
      }
      k.pose.hy-=low;
      if(k.time>=.12&&k.time<=.36)k.pose=solveThrustPose(k.pose,-64+164*Math.min(1,(k.time-.12)/.10));
    }
  }
  for(const [f,b]of Object.entries(ROT))bones[b]={rotate:samples.map(k=>hold(k.time,{value:round(k.pose[f])}))};
  bones.motion={translate:samples.map(k=>hold(k.time,{x:k.pose.mx,y:k.pose.my}))};
  bones.hips.translate=samples.map(k=>hold(k.time,{x:k.pose.hx,y:k.pose.hy}));
  bones.head.translate=samples.map(k=>hold(k.time,{x:0,y:k.pose.headY}));
  bones.item.scale=samples.map(k=>hold(k.time,{x:k.pose.itemScale,y:k.pose.itemScale}));
  // Solve the sword angle in world space for a clear, deliberate silhouette.
  bones.weapon={rotate:samples.map(k=>hold(k.time,{value:round(k.pose.sword-k.pose.hips-k.pose.torso-k.pose.af-k.pose.ff-k.pose.hf+35)}))};
  const a={bones,slots:slots||{item:{attachment:[{time:0,name:null}]}}};
  if(markers.length)a.events=markers.slice().sort((a,b)=>a.time-b.time);
  return a;
}
function buildAnimations(){
  const animations={},clips=[];
  function add(name,label,keys,markers=[],loop=false,notes='',slots,drink=false,thrust=false){
    animations[name]=toAnimation(keys,markers,slots,drink,thrust);
    clips.push({name,label,duration:keys[keys.length-1].time,loop,notes,events:markers.map(e=>({time:e.time,name:e.name,value:e.int,text:e.string}))});
  }
  add('idle','待机',[key(0),key(.5,{headY:-8,cape:-5,af:65,ff:0}),key(1),key(1.5,{cape:5,af:60,ff:5}),key(2)],[],true,'12 fps 像素待机，头部轻点一像素，脚底保持地面。');
  // In-place 0.8 s walk: alternating planted foot and one lifted passing foot.
  // The hand keeps the sword horizontal beneath the face throughout the cycle.
  const walkStart={tf:35,sf:-35,tb:-35,sb:35,cape:-5,ab:-10,af:60,ff:5};
  add('walk','行走',[key(0,walkStart),key(.2,{tf:0,sf:0,tb:-35,sb:55,cape:0,ab:0,af:65,ff:0}),key(.4,{tf:-35,sf:35,tb:35,sb:-35,cape:5,ab:10,af:70,ff:-5}),key(.6,{tf:-35,sf:55,tb:0,sb:0,cape:0,ab:0,af:65,ff:0}),key(.8,walkStart)],[event(.08,'footstep',0,'left'),event(.4,'footstep',1,'right')],true,'面向右的 0.8 秒原地前进步态；支撑鞋底从前向后，摆动腿屈膝抬起再前送，实体位移由游戏控制。');
  // Short legs tuck the swing boot into the thigh by one or two source pixels.
  // Plant the support boot exactly, with a body bob smaller than one pixel.
  const walk=animations.walk.bones;
  for(const side of ['front','back'])walk['shin_'+side].translate=[];
  for(let i=0;i<walk.hips.translate.length;i++){
    const time=walk.hips.translate[i].time,phase=time<=.4?time/.4:(time-.4)/.4;
    const swing=time<.4?'back':'front';
    const lift=phase>.00001&&phase<.99999?Math.max(8,Math.round(16*Math.sin(Math.PI*phase)/8)*8):0;
    let lowest=Infinity;
    for(const side of ['front','back']){
      const thigh=walk['thigh_'+side].rotate[i].value;
      const shin=thigh+walk['shin_'+side].rotate[i].value;
      const tuck=side===swing?lift:0;
      walk['shin_'+side].translate.push({time,x:0,y:tuck,curve:'stepped'});
      const kneeY=80+rotate(0,-32+tuck,thigh)[1];
      for(const x of [-16,32])for(const y of [-48,8])lowest=Math.min(lowest,kneeY+rotate(x,y,shin)[1]);
    }
    walk.hips.translate[i].y=round(-lowest);
  }
  // Six held poses per half-second: contact, push-off, flight, then swap legs.
  // The planted sole travels backward while the tucked leg swings forward.
  const runLean={torso:-10,head:5,cape:-25,af:60,ff:15,sword:-90};
  const runStart={...runLean,tf:55,sf:-55,tb:-55,sb:100,ab:-25,fb:35};
  const runOther={...runLean,tf:-55,sf:100,tb:55,sb:-55,ab:30,fb:35};
  add('run','跑步',[
    key(0,runStart),
    key(.0833,{...runLean,tf:-55,sf:55,tb:0,sb:55,cape:-30,ab:0,fb:35,af:70,ff:5}),
    key(.1667,{...runOther,cape:-35}),
    key(.25,runOther),
    key(.3333,{...runLean,tf:0,sf:55,tb:-55,sb:55,cape:-30,ab:0,fb:35,af:70,ff:5}),
    key(.4167,{...runStart,cape:-35}),
    key(.5,runStart)
  ],[event(0,'footstep',0,'left'),event(.25,'footstep',1,'right')],true,'0.5 秒原地前进跑步；加大步幅、前倾、披风后摆，交替支撑并有两次双脚腾空，实体位移由游戏控制。');
  const run=animations.run.bones;
  for(const side of ['front','back'])run['shin_'+side].translate=[];
  for(let i=0;i<run.hips.translate.length;i++){
    const time=run.hips.translate[i].time;
    const flight=Math.abs(time-.1667)<.0001||Math.abs(time-.4167)<.0001;
    let lowest=Infinity;
    for(const side of ['front','back']){
      const thigh=run['thigh_'+side].rotate[i].value;
      const shin=thigh+run['shin_'+side].rotate[i].value;
      const tuck=Math.abs(shin)>10?16:0;
      run['shin_'+side].translate.push({time,x:0,y:tuck,curve:'stepped'});
      const kneeY=80+rotate(0,-32+tuck,thigh)[1];
      for(const x of [-16,32])for(const y of [-48,8])lowest=Math.min(lowest,kneeY+rotate(x,y,shin)[1]);
    }
    run.hips.translate[i].y=round((flight?16:0)-lowest);
  }
  const w1={hx:-8,torso:5,cape:-10,af:-35,ff:80,ab:-20,fb:30,sword:45};
  const h1={hx:16,torso:-5,head:5,cape:15,af:90,ff:0,ab:-25,fb:25,tf:25,sf:-25,tb:-20,sb:20,sword:-90};
  const f1={...h1,cape:20,af:55,ff:-10,sword:-135};
  add('attack_01','攻击一 · 斜斩',[key(0),key(.14,w1,'linear'),key(.235,h1),key(.32,f1),key(.48,{...f1,af:35,ff:20,cape:5,sword:-90}),key(.68)],[event(.235,'hit',1,'attack_01'),event(.30,'combo_open',2),event(.52,'combo_close',2)],false,'短前摇、单格踏步、斜斩；蓄力、命中和收招为清晰的像素姿态。');
  const w2={hx:8,torso:-5,cape:10,af:15,ff:-25,ab:-25,fb:30,sword:-135};
  const h2={hx:16,torso:5,head:-5,cape:-15,af:100,ff:25,ab:-30,fb:30,tf:20,sf:-20,tb:-15,sb:15,sword:-30};
  const f2={...h2,af:140,ff:10,cape:-20,sword:15};
  add('attack_02','攻击二 · 反手挑斩',[key(0),key(.12,w2,'linear'),key(.24,h2),key(.34,f2),key(.49,{...f2,af:75,ff:40,sword:0,cape:-5}),key(.72)],[event(.24,'hit',2,'attack_02'),event(.32,'combo_open',3),event(.56,'combo_close',3)],false,'低位回剑后反手上挑；身体保持紧凑。');
  const w3={hx:-8,torso:5,head:-5,cape:-10,af:165,ff:5,ab:15,fb:45,sword:30};
  const h3={hx:16,torso:-10,head:5,cape:20,skirt:5,af:90,ff:-5,ab:-25,fb:45,tf:35,sf:-35,tb:-30,sb:30,sword:-120};
  const f3={...h3,torso:-5,af:45,ff:-10,cape:25,sword:-150};
  add('attack_03','攻击三 · 重斩终结',[key(0),key(.19,w3),key(.25,{...w3,hy:8},'linear'),key(.36,h3),key(.43,f3),key(.64,{...f3,hx:8,af:30,ff:20,sword:-90,cape:5}),key(.94)],[event(.36,'hit',3,'attack_03'),event(.40,'land',0,'heavy_step'),event(.60,'combo_close',0)],false,'举剑定格后重斩，以踏步和停顿强调力量。');
  add('attack_combo','三段连续攻击',[key(0),key(.14,w1,'linear'),key(.235,h1),key(.32,f1),key(.43,w2,'linear'),key(.55,h2),key(.65,f2),key(.86,w3),key(.92,{...w3,hy:8},'linear'),key(1.03,h3),key(1.10,f3),key(1.31,{...f3,hx:8,af:30,ff:20,sword:-90,cape:5}),key(1.61)],[event(.235,'hit',1,'attack_01'),event(.30,'combo_open',2),event(.43,'combo_close',2),event(.55,'hit',2,'attack_02'),event(.63,'combo_open',3),event(.86,'combo_close',3),event(1.03,'hit',3,'attack_03'),event(1.07,'land',0,'heavy_step')],false,'三段已衔接，保留原命中与连招窗口时刻。');
  const thrustWind=solveThrustPose(pose({hx:-32,torso:10,head:-5,cape:5,tf:-25,sf:25,tb:25,sb:-25,ab:25,fb:30}),-64);
  const thrustHit=solveThrustPose(pose({hx:64,hy:-8,torso:-30,head:20,cape:-25,tf:60,sf:-95,tb:-55,sb:0,ab:-45,fb:20}),100);
  add('attack_thrust','独立攻击 · 弓步戳击',[key(0),key(.12,thrustWind,'linear'),key(.22,thrustHit),key(.36,thrustHit),key(.56,{hx:24,torso:-10,head:5,cape:-10,tf:35,sf:-35,tb:-35,sb:35,af:85,ff:30,sword:-90}),key(.84)],[event(.22,'hit',4,'attack_thrust')],false,'后收蓄力后大步弓身前刺，躯干前倾 30°、前膝屈曲、后腿蹬直，单手水平伸剑并停顿；不产生连招窗口。',undefined,false,true);
  clips.find(c=>c.name==='attack_thrust').presentation={phases:[{time:.12,label:'WIND UP'},{time:.22,label:'LUNGE HIT'},{time:.56,label:'RETRACT'},{time:.84,label:'READY'}]};
  const guard={torso:-5,head:5,cape:5,tf:20,sf:-35,tb:-20,sb:35,af:95,ff:-10,ab:20,fb:70,sword:-60};
  add('defend','防御 · 举剑格挡',[key(0),key(.14,guard),key(.24,{...guard,hx:-8,torso:5,head:-5,cape:-10,sword:-75}),key(.37,{...guard,cape:10}),key(.58,guard),key(.78)],[event(.14,'guard_on'),event(.59,'guard_off')],false,'举剑架挡，后坐一格受力，再收回待机。');
  add('defend_loop','持续防御',[key(0,guard),key(.55,{...guard,cape:10,ff:-5}),key(1.1,guard)],[],true,'保持架挡，持续防御状态由游戏管理。');
  add('dodge','闪避 · 后撤低伏',[key(0),key(.10,{hy:-8,torso:-10,head:5,tf:-35,sf:75,tb:35,sb:-75,af:-15,ff:80,sword:15}),key(.22,{mx:-24,hy:-16,torso:-15,head:10,cape:20,tf:-55,sf:110,tb:55,sb:-110,af:-25,ff:90,ab:-25,fb:45,sword:30}),key(.36,{mx:-24,hy:-16,torso:-10,head:10,cape:25,tf:-50,sf:100,tb:50,sb:-100,af:-15,ff:75,sword:15}),key(.53,{mx:-8,hy:-8,torso:-5,cape:-5,tf:-25,sf:50,tb:25,sb:-50,sword:-15}),key(.72)],[event(.10,'invulnerable_on'),event(.40,'invulnerable_off')],false,'三像素后撤加短腿下蹲；视觉偏移归零。');
  const curl={torso:-35,head:35,cape:35,tf:-115,sf:155,tb:115,sb:-155,af:-90,ff:150,ab:90,fb:-150,sword:-90};
  const crouch={torso:-25,head:15,headY:-16,cape:10,tf:-65,sf:130,tb:65,sb:-130,af:30,ff:75,ab:40,fb:65,sword:-90};
  add('roll_forward','前滚翻',[key(0),key(.10,crouch),key(.18,curl,'linear'),key(.28,{...curl,hips:-90},'linear'),key(.38,{...curl,hips:-180},'linear'),key(.48,{...curl,hips:-270},'linear'),key(.58,{...curl,hips:-360}),key(.72,{...crouch,hips:-360}),key(.90,{hips:-360}),key(.98,{hips:-360})],[event(.18,'roll_start'),event(.18,'invulnerable_on'),event(.58,'land',0,'roll_forward'),event(.66,'invulnerable_off'),event(.72,'roll_end')],false,'短蹲抱膝收成紧凑球形，顺时针翻滚一圈后展开；动画根原地，游戏在翻滚区间沿 +x 移动角色。',{item:{attachment:[{time:0,name:null}]},weapon:{attachment:[{time:0,name:'weapon'},{time:.10,name:null},{time:.82,name:'weapon'}]}});
  const roll=animations.roll_forward.bones,rig=require('./rig.json');
  const curlAmount=time=>time<=.10?0:time<.18?(time-.10)/.08:time<=.58?1:time<.90?(.90-time)/.32:0;
  const translations={cape:[-32,48],skirt:[0,48],thigh_front:[0,40],thigh_back:[0,40],shin_front:[0,16],shin_back:[0,16]};
  for(const b of Object.keys(translations))roll[b].translate=[];
  roll.head.scale=[];
  for(let i=0;i<roll.hips.translate.length;i++){
    const time=roll.hips.translate[i].time,c=curlAmount(time);
    for(const [b,v]of Object.entries(translations))roll[b].translate.push({time,x:round(v[0]*c),y:round(v[1]*c),curve:'stepped'});
    roll.head.translate[i].y=round(roll.head.translate[i].y*(1-c)-80*c);
    roll.head.scale.push({time,x:round(1-.15*c),y:round(1-.15*c),curve:'stepped'});
    // Recenter the compact body and ground every visible region, including the
    // hood/cape on their side. Root motion remains zero throughout the roll.
    const world={};
    for(const bone of rig.bones){
      const p=world[bone.parent]||{x:0,y:0,a:0,sx:1,sy:1},tr=roll[bone.name]||{};
      const d=tr.translate?.[i]||{},s=tr.scale?.[i]||{};
      const v=rotate(((bone.x||0)+(d.x||0))*p.sx,((bone.y||0)+(d.y||0))*p.sy,p.a);
      world[bone.name]={x:p.x+v[0],y:p.y+v[1],a:p.a+(bone.rotation||0)+(tr.rotate?.[i]?.value||0),sx:p.sx*(s.x??1),sy:p.sy*(s.y??1)};
    }
    let minX=Infinity,maxX=-Infinity,minY=Infinity;
    for(const slot of rig.slots){
      if(slot.name.startsWith('fx_')||slot.name==='item'||(slot.name==='weapon'&&time>=.10&&time<.82))continue;
      const art=Object.values(rig.attachments[slot.name]||{})[0],w=world[slot.bone];
      if(!art||!w)continue;
      for(const x of[-art.width/2,art.width/2])for(const y of[-art.height/2,art.height/2]){
        const v=rotate(((art.x||0)+x)*w.sx,((art.y||0)+y)*w.sy,w.a+(art.rotation||0));
        minY=Math.min(minY,w.y+v[1]);
        if(slot.name!=='weapon'){minX=Math.min(minX,w.x+v[0]);maxX=Math.max(maxX,w.x+v[0]);}
      }
    }
    roll.hips.translate[i].x=round(roll.hips.translate[i].x-c*(minX+maxX)/2);
    roll.hips.translate[i].y=round(roll.hips.translate[i].y-minY);
  }
  // -360 and 0 have the same visible pose. Reset only the final held key so
  // exiting the clip restores the exact idle angles without unwinding.
  roll.hips.rotate.at(-1).value=0;
  roll.weapon.rotate.at(-1).value-=360;
  Object.assign(clips.find(c=>c.name==='roll_forward'),{
    rootMotion:{policy:'in-place',axis:'+x',suggestedDistance:640,units:'Spine units'},
    rollPhases:{tuck:[.10,.18],core:[.18,.58],rotation:[.18,.58],weaponHidden:[.10,.82],unroll:[.58,.90]},
    presentation:{travel:{start:.18,end:.72,distance:640},phases:[{time:.10,label:'CROUCH'},{time:.18,label:'TUCK'},{time:.28,label:'90 DEG'},{time:.38,label:'180 DEG'},{time:.48,label:'270 DEG'},{time:.72,label:'OPEN'},{time:.98,label:'STAND'}]}
  });
  add('skill_cast','技能 · 蓄力突进',[key(0),key(.20,{headY:-8,cape:-5,af:105,ff:35,ab:70,fb:35,sword:0}),key(.48,{cape:-15,af:150,ff:0,ab:100,fb:10,sword:0}),key(.68,{hy:8,cape:-20,af:155,ff:0,ab:110,fb:10,sword:0},'linear'),key(.79,{hx:16,torso:-5,cape:20,af:90,ff:0,ab:45,fb:20,sword:-90}),key(.94,{hx:16,torso:-10,head:5,cape:25,af:70,ff:0,ab:20,fb:30,tf:25,sf:-25,tb:-25,sb:25,sword:-105}),key(1.18,{hx:8,cape:-5,af:40,ff:30,sword:-60}),key(1.5)],[event(.20,'skill_charge'),event(.79,'skill_release',1,'sword_wave'),event(.81,'hit',10,'skill_cast')],false,'举剑蓄力一拍后向前发力，保留技能释放与命中事件。');
  add('knockdown','倒地',[key(0),key(.12,{torso:10,head:-5,cape:-10,af:-20,ff:60,ab:-25,fb:30,sword:15}),key(.29,{hy:8,hips:-45,cape:15,af:10,ff:25,ab:45,fb:-15,sword:-60},'linear'),key(.46,{...DOWN,cape:20}),key(.55,{...DOWN,hy:32,cape:10}),key(.78,DOWN)],[event(.46,'land',1,'body')],false,'侧倒后停留，按大头外缘设置落地高度。');
  add('down_loop','倒地保持',[key(0,DOWN),key(1.2,DOWN)],[],true,'与前倒 knockdown 末帧及 getup 首帧一致。');
  add('getup','起身',[key(0,DOWN),key(.20,{...DOWN,hips:-75,ab:75,fb:-35,sword:-90}),key(.45,{hy:-8,hips:-30,torso:-5,head:5,cape:10,tf:-40,sf:85,tb:45,sb:-95,ab:65,fb:-10,af:0,ff:45,sword:-75}),key(.68,{hy:-8,hips:-5,torso:-10,head:5,cape:15,tf:-35,sf:70,tb:35,sb:-70,ab:20,fb:25,af:10,ff:40,sword:-60}),key(.94,{cape:-5,af:60,ff:5,sword:-90}),key(1.18)],[event(.93,'getup_complete')],false,'短手撑地、蹲姿、站起；头部保持紧凑连接。');
  add('knockback','被击飞 · 后仰倒地',[key(0),key(.10,{my:8,hips:10,torso:5,head:-5,cape:-10,af:-30,ff:55,ab:-35,fb:25,sword:15},'linear'),key(.26,{my:48,hips:30,torso:5,head:-5,cape:-25,tf:-35,sf:55,tb:25,sb:-40,af:-45,ff:35,ab:-50,fb:15,sword:30}),key(.43,{my:64,hips:50,cape:0,tf:-30,sf:45,tb:20,sb:-35,af:-30,ff:15,ab:-35,fb:10,sword:-15},'linear'),key(.64,{my:32,hy:16,hips:75,cape:0,af:-20,ff:-5,ab:-30,fb:0,sword:-75},'linear'),key(.80,BACK_DOWN),key(.91,{...BACK_DOWN,hy:32}),key(1.12,BACK_DOWN)],[event(.80,'land',2,'knockback')],false,'受击向后仰倒，头落在脚后方、面部朝上；水平击退由游戏控制。');
  add('down_back_loop','仰躺保持',[key(0,BACK_DOWN),key(1.2,BACK_DOWN)],[],true,'与 knockback 末帧及 getup_back 首帧使用同一仰躺姿态。');
  add('getup_back','仰躺起身',[key(0,BACK_DOWN),key(.20,{...BACK_DOWN,hips:70,torso:-5,head:5,ab:-65,fb:25,af:-10,ff:10,cape:20}),key(.45,{hy:8,hips:35,torso:-10,head:5,cape:20,tf:-35,sf:65,tb:35,sb:-65,ab:-65,fb:30,af:20,ff:45,sword:-75}),key(.70,{hy:-8,hips:10,torso:-10,head:5,cape:10,tf:-35,sf:70,tb:35,sb:-70,ab:-25,fb:30,af:45,ff:20,sword:-90}),key(1.03,{cape:-5,af:60,ff:5,sword:-90}),key(1.28)],[event(1.03,'getup_complete')],false,'由仰躺抬肩、屈膝坐起、撑身站立；保留独立的前倒起身动作。');
  const reach={hy:-16,torso:-35,head:10,cape:15,tf:65,sf:-65,tb:-65,sb:65,ab:35,fb:0,af:-15,ff:65,sword:30};
  add('pickup','拾取',[key(0),key(.26,{...reach,hy:-8,torso:-20,head:5,tf:45,sf:-45,tb:-45,sb:45}),key(.5,reach),key(.63,{...reach,ab:40,fb:0}),key(.85,{hy:-8,torso:-10,cape:5,tf:35,sf:-35,tb:-35,sb:35,ab:25,fb:40,hb:-20,af:5,ff:50,sword:0}),key(1.08,{ab:10,fb:55,hb:-20,cape:-5,sword:-90}),key(1.32)],[event(.57,'item_pickup',1,'potion')],false,'小人俯身短蹲，拾起后将药剂收纳。',{item:{attachment:[{time:0,name:null},{time:.57,name:'potion'},{time:1.08,name:null}]}});
  add('use_item','使用道具 · 饮用药剂',[key(0),key(.22,{ab:-70,fb:-70,hb:140,af:65,ff:0,sword:-90}),key(.44,solveDrinkPose(pose({head:-5,headY:-8,af:65,ff:0,sword:-90,item:0}))),key(.64,solveDrinkPose(pose({head:-5,headY:-8,af:65,ff:0,sword:-90,item:45}))),key(.83,solveDrinkPose(pose({head:-5,headY:-8,af:65,ff:0,sword:-90,item:0}))),key(1.04,{ab:-35,fb:-35,hb:70,af:65,ff:0,sword:-90}),key(1.3)],[event(.63,'item_use',1,'potion')],false,'短臂举瓶，饮用段按新像素嘴部位置保持瓶口接触。',{item:{attachment:[{time:0,name:null},{time:.12,name:'potion'},{time:1.04,name:null}]}},true);
  const events={};for(const c of clips)for(const e of c.events)events[e.name]={int:0,float:0,string:''};
  return {animations,events,manifest:{schemaVersion:2,facing:'right',units:'Spine units; 8 units per source pixel; Unity scale 0.01',sampleRate:FPS,pixelArt:{spineUnitsPerPixel:PIXEL,poseFps:FPS,viewWidth:640,viewHeight:560},defaultAnimation:'idle',gameplayNote:'像素姿态和事件不自动产生伤害、无敌、物品和实体移动；业务逻辑订阅事件。',clips}};
}
module.exports=buildAnimations;
module.exports.buildAnimations=buildAnimations;
