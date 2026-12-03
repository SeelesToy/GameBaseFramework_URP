// Reproducible Spine 4.3 tiny pixel character. One art pixel = 8 Spine units.
const fs = require('fs'), path = require('path'), crypto = require('crypto');
const out = path.resolve(__dirname, '../../Client/Assets/GameMain/Res/Character/LittleRedHood');
const pages = JSON.parse(fs.readFileSync(path.join(__dirname, 'regions.json'), 'utf8').replace(/^\uFEFF/, ''));
const { animations, events, manifest } = require('./animations').buildAnimations();
// Character-only asset set: gameplay markers remain, visual effects are omitted.
for (const a of Object.values(animations)) {
  a.slots ||= {};
  // A roll can be interrupted while the sword is tucked away.
  a.slots.weapon ||= {attachment:[{time:0,name:'weapon'}]};
}
const bones = [], slots = [], attachments = {};
function bone(name,parent,x=0,y=0,rotation=0,length=0) { const b={name}; if(parent)b.parent=parent; Object.assign(b,{x,y,rotation,length}); bones.push(b); }
function art(name,boneName,width,height,x=0,y=0,region=name,hidden=false) {
  slots.push({name,bone:boneName,...(hidden?{}:{attachment:region})});
  attachments[name]={[region]:{type:'region',path:region,x,y,width,height}};
}
bone('root');bone('motion','root');bone('hips','motion',0,88);bone('torso','hips');
bone('head','torso',0,88);bone('cape','torso',-16,80);bone('skirt','hips');
bone('thigh_back','hips',-16,-8,0,32);bone('shin_back','thigh_back',0,-32,0,48);
bone('thigh_front','hips',16,-8,0,32);bone('shin_front','thigh_front',0,-32,0,48);
bone('upperarm_back','torso',40,64,0,24);bone('forearm_back','upperarm_back',0,-24,0,24);bone('hand_back','forearm_back',0,-24);
bone('upperarm_front','torso',-40,64,0,24);bone('forearm_front','upperarm_front',0,-24,0,24);bone('hand_front','forearm_front',0,-24);
bone('weapon','hand_front',16,-4,-35,160);bone('item','hand_back',8,-8);
art('cape','cape',128,144,-24,-64);
art('upperarm_back','upperarm_back',32,40,0,-12);
art('forearm_back','forearm_back',24,32,0,-12);
art('hand_back','hand_back',32,32,4,-8);
art('thigh_back','thigh_back',32,40,0,-12);art('shin_back','shin_back',48,56,8,-20);
art('thigh_front','thigh_front',32,40,0,-12);art('shin_front','shin_front',48,56,8,-20);
art('skirt','skirt',128,56,0,-16);
// Three-pixel connector stays tucked beneath the head's short collar.
art('neck','head',24,24,8,0);
art('torso','torso',112,88,0,40);
art('head','head',224,192,0,80,'head_neutral');
for (const name of ['head_blink','head_attack','head_hurt','head_drink','head_tired'])
  attachments.head[name]={type:'region',path:name,x:0,y:80,width:224,height:192};
art('item','item',24,40,0,8,'potion',true);
art('upperarm_front','upperarm_front',32,40,0,-12);
art('forearm_front','forearm_front',24,32,0,-12);
art('weapon','weapon',48,160,0,56);
art('hand_front','hand_front',32,32,4,-8);

function face(name, keys) {
  animations[name].slots.head={attachment:keys.map(([time,expression])=>({time,name:'head_'+expression}))};
}
face('idle',[[0,'neutral'],[1.34,'blink'],[1.46,'neutral']]);
if(animations.walk)face('walk',[[0,'neutral']]);
if(animations.run)face('run',[[0,'neutral']]);
for (const name of ['attack_01','attack_02','attack_03','attack_combo','attack_thrust']) {
  const duration=manifest.clips.find(x=>x.name===name).duration;
  face(name,[[0,'neutral'],[0.08,'attack'],[+(duration-0.14).toFixed(3),'neutral']]);
}
face('defend',[[0,'neutral'],[0.14,'attack'],[0.23,'hurt'],[0.33,'attack'],[0.64,'neutral']]);
face('defend_loop',[[0,'attack']]);
face('dodge',[[0,'neutral'],[0.1,'attack'],[0.55,'neutral']]);
if(animations.roll_forward)face('roll_forward',[[0,'neutral'],[0.08,'attack'],[+(manifest.clips.find(x=>x.name==='roll_forward').duration-0.12).toFixed(3),'neutral']]);
face('skill_cast',[[0,'neutral'],[0.2,'attack'],[1.22,'neutral']]);
face('knockdown',[[0,'neutral'],[0.07,'hurt']]);
face('knockback',[[0,'neutral'],[0.06,'hurt']]);
face('down_loop',[[0,'hurt']]);
face('down_back_loop',[[0,'hurt']]);
face('getup',[[0,'hurt'],[0.2,'tired'],[0.97,'neutral']]);
face('getup_back',[[0,'hurt'],[0.2,'tired'],[+(manifest.clips.find(x=>x.name==='getup_back').duration-0.21).toFixed(3),'neutral']]);
face('pickup',[[0,'neutral'],[0.3,'tired'],[0.85,'neutral']]);
face('use_item',[[0,'neutral'],[0.34,'drink'],[0.88,'blink'],[1.08,'neutral']]);
manifest.expressions=['neutral','blink','attack','hurt','drink','tired'];
manifest.revision='Tiny pixel-art Red Hood v5: lunging sword thrust, compact forward roll, character animation without VFX';
manifest.pixelArt={spineUnitsPerPixel:8,poseFps:12,viewWidth:640,viewHeight:560,paletteColors:24};
const skeleton={skeleton:{hash:'little-red-hood-pixel-v5',spine:'4.3.74-beta',x:-160,y:0,width:384,height:360,fps:12,images:'../../../../../../Tools/LittleRedHood/Images/',audio:''},bones,slots,skins:[{name:'default',attachments}],events,animations};
fs.writeFileSync(path.join(out,'LittleRedHood.json'),JSON.stringify(skeleton,null,2)+'\n');
let atlas='';for(const p of pages){if(atlas)atlas+='\n';atlas+=`${p.file}\n\tsize: ${p.width}, ${p.height}\n\tformat: RGBA8888\n\tfilter: Nearest, Nearest\n\trepeat: none\n\tpma: false\n`;for(const r of p.regions)atlas+=`${r.name}\n\tbounds: ${r.x}, ${r.y}, ${r.width}, ${r.height}\n`;}
fs.writeFileSync(path.join(out,'LittleRedHood.atlas.txt'),atlas);
fs.writeFileSync(path.join(out,'AnimationManifest.json'),JSON.stringify(manifest,null,2)+'\n');
fs.writeFileSync(path.join(__dirname,'rig.json'),JSON.stringify({bones,slots,attachments,pages},null,2)+'\n');
function guid(p){return crypto.createHash('md5').update('GameBaseFramework/LittleRedHood/'+p).digest('hex');}
// Preserve Unity-created importer settings and GUIDs on repeat builds.
for(const file of fs.readdirSync(out)){
 if(file.endsWith('.meta')||fs.statSync(path.join(out,file)).isDirectory())continue;
 const target=path.join(out,file+'.meta');if(fs.existsSync(target))continue;
 if(file.endsWith('.png'))continue; // Unity texture importer owns texture settings.
 fs.writeFileSync(target,`fileFormatVersion: 2\nguid: ${guid(file)}\n${file.endsWith('.json')||file.endsWith('.txt')?'TextScriptImporter':'DefaultImporter'}:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n`);
}
console.log(`Built ${bones.length} bones, ${slots.length} slots, ${Object.keys(animations).length} animations, ${pages.length} atlas pages.`);
