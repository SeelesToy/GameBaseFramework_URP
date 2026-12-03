'use strict';

// Independent acceptance checks against poses evaluated by the real Spine runtime.
// This file intentionally does not import animations.js or any pose-building code.
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const DEFAULT_ASSETS = path.resolve(__dirname, '../../Client/Assets/GameMain/Res/Character/LittleRedHood');
const EPS = 0.001;
const CONTACT_TOLERANCE = 2; // A quarter of the current 8-unit source pixel.
const MIN_STRIDE = 8;
const COMBO_EVENTS = [
  ['hit', .235, 1, 'attack_01'], ['combo_open', .30, 2, ''],
  ['combo_close', .43, 2, ''], ['hit', .55, 2, 'attack_02'],
  ['combo_open', .63, 3, ''], ['combo_close', .86, 3, ''],
  ['hit', 1.03, 3, 'attack_03'], ['land', 1.07, 0, 'heavy_step']
];
function readJson(filename) { return JSON.parse(fs.readFileSync(filename, 'utf8').replace(/^\uFEFF/, '')); }
function sha256(value) { return crypto.createHash('sha256').update(value).digest('hex'); }
function canonical(value) {
  if (Array.isArray(value)) return value.map(canonical);
  if (value && typeof value === 'object') return Object.fromEntries(Object.keys(value).sort().map(k => [k, canonical(value[k])]));
  return value;
}
const isFx = name => /^fx_/i.test(name || '');
function withoutFxTimelines(animation) {
  if (!animation) return animation;
  const result = { ...animation };
  for (const kind of ['bones', 'slots']) if (result[kind])
    result[kind] = Object.fromEntries(Object.entries(result[kind]).filter(([name]) => !isFx(name)));
  return canonical(result);
}
function sameAnimation(a, b) {
  const before = withoutFxTimelines(a), after = withoutFxTimelines(b);
  // Authorize only the new unconditional setup reset, not changed weapon animation.
  const reset = after && after.slots && after.slots.weapon;
  if (before && !(before.slots && before.slots.weapon) && reset && Object.keys(reset).length === 1 &&
      Array.isArray(reset.attachment) && reset.attachment.length === 1 &&
      reset.attachment[0].time === 0 && reset.attachment[0].name === 'weapon' && Object.keys(reset.attachment[0]).length === 2)
    delete after.slots.weapon;
  for (const value of [before, after]) if (value)
    for (const kind of ['bones', 'slots']) if (value[kind] && Object.keys(value[kind]).length === 0) delete value[kind];
  return JSON.stringify(before) === JSON.stringify(after);
}
function maxDelta(a, b) {
  if (!Array.isArray(a) || !Array.isArray(b) || a.length !== b.length) return Infinity;
  return Math.max(0, ...a.map((v, i) => Number.isFinite(v) && Number.isFinite(b[i]) ? Math.abs(v - b[i]) : Infinity));
}
function poseDifference(a, b, boneNames, otherBoneNames = boneNames) {
  const differences = [];
  let matrixDelta = 0, slotDelta = 0;
  const bonesA = new Map(boneNames.map((name, i) => [name, a.bones[i]]).filter(([name]) => !isFx(name)));
  const bonesB = new Map(otherBoneNames.map((name, i) => [name, b.bones[i]]).filter(([name]) => !isFx(name)));
  for (const name of new Set([...bonesA.keys(), ...bonesB.keys()])) {
    const delta = maxDelta(bonesA.get(name), bonesB.get(name));
    matrixDelta = Math.max(matrixDelta, delta);
    if (delta > EPS) differences.push(`bone ${name} differs by ${delta}`);
  }
  const slotsA = a.slots.filter(s => !isFx(s.name)), slotsB = b.slots.filter(s => !isFx(s.name));
  if (slotsA.map(s => s.name).join('|') !== slotsB.map(s => s.name).join('|')) differences.push('non-FX slot draw order differs');
  for (const sa of slotsA) {
    const sb = slotsB.find(s => s.name === sa.name);
    if (!sb) { differences.push(`slot ${sa.name} is missing`); continue; }
    if (sa.path !== sb.path || sa.blend !== sb.blend)
      differences.push(`slot attachment/blend differs at ${sa.name}`);
    const delta = Math.max(maxDelta(sa.color, sb.color), maxDelta(sa.vertices, sb.vertices), maxDelta(sa.uvs, sb.uvs));
    slotDelta = Math.max(slotDelta, delta);
    if (delta > EPS) differences.push(`slot ${sa.name} differs by ${delta}`);
  }
  return { equal: differences.length === 0, matrixDelta, slotDelta, differences: differences.slice(0, 12) };
}
function run(options = {}) {
  const filenames = {
    poses: options.poses || path.join(__dirname, 'Validation/sampled-poses.json'),
    report: options.report || path.join(__dirname, 'Validation/runtime-report.json'),
    skeleton: options.skeleton || path.join(DEFAULT_ASSETS, 'LittleRedHood.json'),
    manifest: options.manifest || path.join(DEFAULT_ASSETS, 'AnimationManifest.json'),
    baseline: options.baseline || path.join(__dirname, 'Validation/pre-motion-revision.json'),
    runBaseline: options.runBaseline || path.join(__dirname, 'Validation/pre-run-addition.json'),
    revisionBaseline: options.revisionBaseline || path.join(__dirname, 'Validation/pre-thrust-roll.json')
  };
  const poses = readJson(filenames.poses), runtime = readJson(filenames.report), skeleton = readJson(filenames.skeleton);
  const result = {
    passed: false,
    source: 'Actual Spine 4.3 runtime sampled-poses.json; no animation constructor is imported.',
    files: filenames,
    baselineCompared: false,
    runBaselineCompared: false,
    thrustRollBaselineCompared: false,
    sections: [],
    limitations: [
      'Walk/run are in-place cycles: foot x is measured relative to motion.x. Gameplay must move the entity toward +x; this check does not test a movement controller.',
      'Floor contact uses the exported boot attachment rectangle, not opaque-pixel collision. The current boot art has its sole on that rectangle edge.',
      'Face-up uses the +x axis of the right-facing head artwork. Sword tip uses its texture top edge; visual review remains necessary for the drawn face and sword.',
      'Roll compactness and floor tests use visible attachment rectangles; transparent margins are included. Optional regressions ignore explicitly removed fx_* timelines and the newly revised attack_thrust.'
    ]
  };
  function section(title, work) {
    const group = { title, passed: true, checks: [] };
    result.sections.push(group);
    function check(name, passed, details) {
      group.checks.push({ name, passed: Boolean(passed), details });
      if (!passed) group.passed = false;
    }
    try { work(check, group); }
    catch (error) { check('Required data is available', false, { error: error.message }); }
  }
  const boneIndex = new Map(poses.boneNames.map((name, i) => [name, i]));
  function bone(frame, name) {
    const index = boneIndex.get(name);
    if (index === undefined || !frame.bones[index]) throw new Error(`Missing bone: ${name}`);
    return frame.bones[index];
  }
  function animation(name) {
    const value = poses.animations.find(a => a.name === name);
    if (!value || !value.frames.length) throw new Error(`Missing sampled animation: ${name}`);
    return value;
  }
  function animationReport(name) {
    const value = runtime.animations.find(a => a.name === name);
    if (!value) throw new Error(`Missing runtime report: ${name}`);
    return value;
  }
  function slot(frame, name) {
    const value = frame.slots.find(s => s.name === name);
    if (!value) throw new Error(`Missing visible/exported slot: ${name}`);
    return value;
  }
  function edgeCenter(s, edge) {
    const points = Array.from({ length: 4 }, (_, i) => ({ x: s.vertices[i * 2], y: s.vertices[i * 2 + 1], v: s.uvs[i * 2 + 1] }));
    const v = edge === 'top' ? Math.min(...points.map(p => p.v)) : Math.max(...points.map(p => p.v));
    const selected = points.filter(p => Math.abs(p.v - v) < 1e-6);
    if (selected.length !== 2) throw new Error(`Expected an unrotated atlas rectangle for ${s.name}`);
    return { x: (selected[0].x + selected[1].x) / 2, y: (selected[0].y + selected[1].y) / 2 };
  }
  function first(name) { return animation(name).frames[0]; }
  function last(name) { return animation(name).frames.at(-1); }
  function compare(check, label, a, b) {
    const difference = poseDifference(a, b, poses.boneNames);
    check(label, difference.equal, difference);
  }
  function bounds(frame) {
    const points = frame.slots.filter(s => !isFx(s.name) && s.color[3] > EPS).flatMap(s =>
      Array.from({ length: s.vertices.length / 2 }, (_, i) => [s.vertices[i * 2], s.vertices[i * 2 + 1]]));
    if (!points.length) throw new Error('No visible attachment geometry.');
    const minX = Math.min(...points.map(p => p[0])), maxX = Math.max(...points.map(p => p[0]));
    const minY = Math.min(...points.map(p => p[1])), maxY = Math.max(...points.map(p => p[1]));
    return { minY, width: maxX - minX, height: maxY - minY };
  }

  section('采样来源与版本', check => {
    const actualHash = sha256(fs.readFileSync(filenames.skeleton));
    check('Runtime report matches the current skeleton bytes', runtime.passed && runtime.skeletonSha256 === actualHash,
      { runtimePassed: runtime.passed, expected: actualHash, reported: runtime.skeletonSha256 });
    check('Runtime and pose exports both use 60 fps', runtime.sampleRate === 60 && poses.sampleRate === 60,
      { runtime: runtime.sampleRate, poses: poses.sampleRate });
    const mismatches = [];
    for (const item of runtime.animations) {
      const clip = poses.animations.find(a => a.name === item.name);
      if (!clip || clip.frames.length !== item.frames || Math.abs(clip.duration - item.duration) > EPS)
        mismatches.push(item.name);
    }
    check('Runtime report and sampled animation inventory agree', mismatches.length === 0 && runtime.animations.length === poses.animations.length,
      { mismatches, runtimeAnimations: runtime.animations.length, sampledAnimations: poses.animations.length });
  });

  function checkGait(check, name) {
    const walk = animation(name);
    for (const side of ['front', 'back']) {
      const steps = walk.frames.map(frame => {
        const s = slot(frame, `shin_${side}`), sole = edgeCenter(s, 'bottom');
        return { time: frame.time, x: sole.x - bone(frame, 'motion')[4],
          floor: Math.min(s.vertices[1], s.vertices[3], s.vertices[5], s.vertices[7]) };
      });
      const metrics = { side, stanceNetX: 0, stanceForwardTravel: 0, stanceBackwardTravel: 0,
        swingNetX: 0, liftedForwardTravel: 0, maxLift: Math.max(...steps.map(s => s.floor)),
        minimumFloor: Math.min(...steps.map(s => s.floor)), groundedSamples: steps.filter(s => s.floor <= CONTACT_TOLERANCE).length,
        totalSamples: steps.length };
      for (let i = 1; i < steps.length; i++) {
        const a = steps[i - 1], b = steps[i], dx = b.x - a.x;
        if (a.floor <= CONTACT_TOLERANCE && b.floor <= CONTACT_TOLERANCE) {
          metrics.stanceNetX += dx;
          metrics.stanceForwardTravel += Math.max(0, dx);
          metrics.stanceBackwardTravel += Math.max(0, -dx);
        } else {
          metrics.swingNetX += dx;
          if (a.floor > CONTACT_TOLERANCE && b.floor > CONTACT_TOLERANCE)
            metrics.liftedForwardTravel += Math.max(0, dx);
        }
      }
      check(`${side}: grounded foot travels toward -x`, metrics.stanceNetX <= -MIN_STRIDE &&
        metrics.stanceBackwardTravel >= MIN_STRIDE && metrics.stanceForwardTravel <= CONTACT_TOLERANCE, metrics);
      check(`${side}: swing returns backward-to-forward while lifted`, metrics.swingNetX >= MIN_STRIDE &&
        metrics.maxLift >= MIN_STRIDE && metrics.liftedForwardTravel >= MIN_STRIDE, metrics);
      check(`${side}: foot alternates ground and air without floor penetration`, metrics.minimumFloor >= -EPS &&
        metrics.groundedSamples > 1 && metrics.groundedSamples < metrics.totalSamples - 1, metrics);
    }
    compare(check, `${name} final pose exactly joins its first pose, including slots`, first(name), last(name));
  }
  section('行走方向、抬脚与循环接缝', check => checkGait(check, 'walk'));

  section('跑步方向、腾空与循环接缝', (check, group) => {
    const running = animation('run'), walking = animation('walk');
    check('Run cycle is shorter than walk', running.duration < walking.duration,
      { runDuration: running.duration, walkDuration: walking.duration });
    checkGait(check, 'run');
    const flight = running.frames.map(frame => {
      const floors = ['front', 'back'].map(side => {
        const v = slot(frame, `shin_${side}`).vertices;
        return Math.min(v[1], v[3], v[5], v[7]);
      });
      return { time: frame.time, frontFloor: floors[0], backFloor: floors[1] };
    }).filter(frame => frame.frontFloor >= 8 - EPS && frame.backFloor >= 8 - EPS);
    check('Both feet are at least one source pixel above ground during flight', flight.length > 0,
      { airborneFrames: flight.length, samples: flight });
    const footsteps = animationReport('run').events.filter(e => e.name === 'footstep');
    check('Run dispatches one left and one right footstep', footsteps.length === 2 &&
      footsteps.some(e => e.text === 'left') && footsteps.some(e => e.text === 'right'), { footsteps });
    if (!fs.existsSync(filenames.runBaseline)) {
      group.checks.push({ name: 'Prior 19 animations against pre-run baseline', passed: null, skipped: true,
        details: { reason: 'Optional pre-run-addition.json is absent; running behavior is still checked.' } });
      return;
    }
    result.runBaselineCompared = true;
    const baseline = readJson(filenames.runBaseline), preserved = [], changed = [];
    for (const name of Object.keys(baseline.animations)) {
      if (name === 'attack_thrust') continue;
      const same = sameAnimation(baseline.animations[name], skeleton.animations[name]);
      (same ? preserved : changed).push(name);
    }
    check('Pre-run animations remain unchanged except authorized thrust/FX revisions', changed.length === 0 && preserved.length === 18,
      { preservedCount: preserved.length, preserved, changed, excluded: ['attack_thrust', 'fx_* timelines'] });
  });

  section('仰倒方向与起身衔接', check => {
    const end = last('knockback'), head = bone(end, 'head'), hips = bone(end, 'hips');
    const faceAxisLength = Math.hypot(head[0], head[2]);
    const metrics = { headBehindHips: head[4] - hips[4], headHeightFromHips: head[5] - hips[5],
      headFacingUp: head[2] / faceAxisLength, headFacingSide: head[0] / faceAxisLength };
    check('Knockback ends with the head behind the hips', metrics.headBehindHips < -44 && Math.abs(metrics.headHeightFromHips) < 32, metrics);
    check('The right-facing head is rotated face-up', metrics.headFacingUp > .9 && Math.abs(metrics.headFacingSide) < .3, metrics);
    compare(check, 'Knockback joins down_back_loop including slots', end, first('down_back_loop'));
    compare(check, 'Knockback directly joins getup_back including slots', end, first('getup_back'));
    compare(check, 'down_back_loop is seamless', first('down_back_loop'), last('down_back_loop'));
    compare(check, 'down_back_loop joins getup_back including slots', last('down_back_loop'), first('getup_back'));
    compare(check, 'getup_back returns exactly to idle including slots', last('getup_back'), first('idle'));
  });

  section('独立突刺方向与事件', check => {
    const thrust = animation('attack_thrust'), report = animationReport('attack_thrust');
    const hits = report.events.filter(e => e.name === 'hit');
    check('Thrust dispatches exactly one hit with integer=4/text=attack_thrust',
      hits.length === 1 && hits[0].integer === 4 && hits[0].text === 'attack_thrust', { events: report.events });
    const comboEvents = report.events.filter(e => /^combo_/i.test(e.name));
    check('Thrust dispatches no combo-window events', comboEvents.length === 0, { comboEvents });
    if (!hits.length) return;
    // With held pixel poses, the first 60 fps sample at/after the event sees its hit pose.
    const frame = thrust.frames.find(f => f.time + 1e-6 >= hits[0].time);
    if (!frame) throw new Error('Hit event is beyond the sampled thrust duration.');
    const tip = edgeCenter(slot(frame, 'weapon'), 'top');
    const idle = first('idle'), idleTip = edgeCenter(slot(idle, 'weapon'), 'top');
    const grip = bone(frame, 'weapon'), hips = bone(frame, 'hips');
    const dx = tip.x - grip[4], dy = tip.y - grip[5], length = Math.hypot(dx, dy);
    const localTipX = f => edgeCenter(slot(f, 'weapon'), 'top').x - bone(f, 'motion')[4];
    const pullbackX = Math.min(...thrust.frames.filter(f => f.time <= frame.time).map(localTipX));
    const footSpread = f => Math.abs(edgeCenter(slot(f, 'shin_front'), 'bottom').x - edgeCenter(slot(f, 'shin_back'), 'bottom').x);
    const torso = bone(frame, 'torso');
    const metrics = { eventTime: hits[0].time, sampledTime: frame.time, tipX: tip.x, tipY: tip.y,
      tipExtension: localTipX(frame) - (idleTip.x - bone(idle, 'motion')[4]),
      pullbackToHit: localTipX(frame) - pullbackX, torsoForwardLean: Math.atan2(torso[1], torso[3]) * 180 / Math.PI,
      footSpread: footSpread(frame), idleFootSpread: footSpread(idle),
      tipAheadOfHips: tip.x - hips[4], forwardFraction: dx / length, verticalFraction: dy / length };
    check('Hit sample is within one 60 fps frame of its event', frame.time - hits[0].time <= 1 / 60 + EPS, metrics);
    check('Hit torso leans forward at least 20 degrees', metrics.torsoForwardLean >= 20 - EPS, metrics);
    check('Hit lunge spreads the feet substantially beyond idle', metrics.footSpread >= metrics.idleFootSpread + 32 - EPS, metrics);
    check('Sword tip extends at least 80 units beyond idle', metrics.tipExtension >= 80 - EPS, metrics);
    check('Pullback-to-hit sword tip travel is at least 128 units', metrics.pullbackToHit >= 128 - EPS, metrics);
    check('Blade points along +x at the hit', metrics.forwardFraction >= .95 && Math.abs(metrics.verticalFraction) <= .3, metrics);
    compare(check, 'Thrust finishes in idle including slots', last('attack_thrust'), first('idle'));
  });

  section('球形前滚、完整旋转与还原', check => {
    const roll = animation('roll_forward'), manifest = readJson(filenames.manifest);
    const clip = manifest.clips.find(c => c.name === 'roll_forward'), phases = clip && clip.rollPhases;
    if (!phases) throw new Error('roll_forward requires manifest rollPhases.core/rotation/weaponHidden.');
    function phase(name, endExclusive = false) {
      const range = phases[name];
      if (!Array.isArray(range) || range.length !== 2 || !range.every(Number.isFinite) || range[0] >= range[1] || range[1] > roll.duration + EPS)
        throw new Error(`Invalid rollPhases.${name}`);
      const start = roll.frames.findIndex(f => f.time >= range[0] - 1e-6);
      const end = endExclusive ? roll.frames.findIndex(f => f.time >= range[1] - 1e-6) : roll.frames.findIndex(f => f.time >= range[1] - 1e-6) + 1;
      const frames = roll.frames.slice(start, end);
      if (start < 0 || frames.length < 2) throw new Error(`Insufficient real runtime samples for ${name}`);
      return frames;
    }
    const idleBounds = bounds(first('idle'));
    const compact = phase('core').map(frame => ({ time: frame.time, ...bounds(frame) }));
    const compactMetrics = { core: phases.core, idleHeight: idleBounds.height,
      maxHeight: Math.max(...compact.map(b => b.height)),
      minAspect: Math.min(...compact.map(b => b.width / b.height)), maxAspect: Math.max(...compact.map(b => b.width / b.height)) };
    check('Fully tucked roll is at most 80% of idle height', compactMetrics.maxHeight <= idleBounds.height * .8 + EPS, compactMetrics);
    check('Fully tucked silhouette is approximately round', compactMetrics.minAspect >= .75 && compactMetrics.maxAspect <= 1.33, compactMetrics);
    const rotationFrames = phase('rotation');
    const angles = rotationFrames.map(frame => { const hips = bone(frame, 'hips'); return Math.atan2(hips[2], hips[0]) * 180 / Math.PI; });
    const deltas = angles.slice(1).map((angle, i) => ((angle - angles[i] + 540) % 360) - 180);
    const rotation = { phase: phases.rotation, clockwiseDegrees: deltas.reduce((sum, delta) => sum + delta, 0),
      greatestReverseStep: Math.max(0, ...deltas), largestStep: Math.max(...deltas.map(Math.abs)), sampledFrames: angles.length };
    check('Runtime hips turn one complete clockwise revolution without reversing', Math.abs(rotation.clockwiseDegrees + 360) <= 2 &&
      rotation.greatestReverseStep <= EPS && rotation.largestStep < 170, rotation);
    const floor = Math.min(...roll.frames.map(frame => bounds(frame).minY));
    check('Visible rolling body never penetrates the ground', floor >= -EPS, { minimumFloor: floor });
    const hiddenFrames = phase('weaponHidden', true);
    const visibleSwordTimes = hiddenFrames.filter(frame => frame.slots.some(s => s.name === 'weapon' && s.color[3] > EPS)).map(f => f.time);
    check('Sword is hidden throughout the manifest rolling interval', visibleSwordTimes.length === 0,
      { phase: phases.weaponHidden, interval: '[start,end)', visibleSwordTimes });
    check('Rolling runtime samples contain no FX slots', !roll.frames.some(f => f.slots.some(s => isFx(s.name) || isFx(s.path))));
    const finalSword = slot(last('roll_forward'), 'weapon');
    check('Sword is restored after the roll', finalSword.path === slot(first('idle'), 'weapon').path && finalSword.color[3] > EPS,
      { attachment: finalSword.path, alpha: finalSword.color[3] });
    compare(check, 'Roll finishes exactly in idle, including all body/weapon slots', last('roll_forward'), first('idle'));
  });

  section('全部 FX 移除', check => {
    const leftover = [];
    for (const b of skeleton.bones) if (isFx(b.name)) leftover.push(`bone:${b.name}`);
    for (const s of skeleton.slots) if (isFx(s.name) || isFx(s.bone)) leftover.push(`slot:${s.name}`);
    for (const skin of skeleton.skins || [])
      for (const [slotName, attachments] of Object.entries(skin.attachments || {}))
        for (const [name, attachment] of Object.entries(attachments))
          if (isFx(slotName) || isFx(name) || isFx(attachment.path)) leftover.push(`attachment:${slotName}/${name}`);
    for (const [name, clip] of Object.entries(skeleton.animations))
      for (const kind of ['bones', 'slots']) for (const target of Object.keys(clip[kind] || {}))
        if (isFx(target)) leftover.push(`${name}/${kind}:${target}`);
    const sampledFx = [...new Set(poses.animations.flatMap(a => a.frames.flatMap(f => f.slots.filter(s => isFx(s.name) || isFx(s.path)).map(s => s.name))))];
    const pages = runtime.textures.filter(t => /fx/i.test(t.name)).map(t => t.name);
    const files = fs.readdirSync(path.dirname(filenames.skeleton)).filter(name => /LittleRedHoodFX/i.test(name));
    const atlasText = fs.readFileSync(filenames.skeleton.replace(/\.json$/i, '.atlas.txt'), 'utf8');
    const atlasFx = atlasText.split(/\r?\n/).map(line => line.trim()).filter(line => isFx(line) || /LittleRedHoodFX/i.test(line));
    check('Skeleton, attachments and timelines contain no fx_* objects', leftover.length === 0, { leftover });
    check('Real runtime samples contain no FX bones or slots', !poses.boneNames.some(isFx) && sampledFx.length === 0,
      { bones: poses.boneNames.filter(isFx), slots: sampledFx });
    check('FX atlas regions, texture pages and obsolete FX assets are absent', pages.length === 0 && files.length === 0 && atlasFx.length === 0,
      { pages, files, atlasFx });
  });

  section('本轮突刺与前滚的独立回归', (check, group) => {
    if (!fs.existsSync(filenames.revisionBaseline)) {
      group.checks.push({ name: 'Prior 19 unchanged animations against pre-thrust-roll baseline', passed: null, skipped: true,
        details: { reason: 'Optional pre-thrust-roll.json is absent; motion behavior and FX removal are still checked.' } });
      return;
    }
    result.thrustRollBaselineCompared = true;
    const baseline = readJson(filenames.revisionBaseline), preserved = [], changed = [];
    for (const name of Object.keys(baseline.animations)) {
      if (name === 'attack_thrust') continue;
      (sameAnimation(baseline.animations[name], skeleton.animations[name]) ? preserved : changed).push(name);
    }
    check('The other 19 animations retain every non-FX pose and event', changed.length === 0 && preserved.length === 19,
      { preservedCount: preserved.length, preserved, changed, allowed: ['attack_thrust', 'fx_* removal', 'new setup-only weapon reset'] });
    for (const kind of ['bones', 'slots']) {
      const named = data => Object.fromEntries(data[kind].filter(entry => !isFx(entry.name)).map(entry => [entry.name, entry]));
      const before = canonical(named(baseline)), after = canonical(named(skeleton));
      check(`Non-FX ${kind} setup remains unchanged by name`, JSON.stringify(before) === JSON.stringify(after),
        { beforeNames: Object.keys(before), afterNames: Object.keys(after) });
    }
  });

  section('原三连击与未修改动作回归', (check, group) => {
    const combo = animationReport('attack_combo');
    const actual = combo.events.map(e => [e.name, e.time, e.integer, e.text || '']);
    const eventsMatch = actual.length === COMBO_EVENTS.length && actual.every((e, i) =>
      e[0] === COMBO_EVENTS[i][0] && Math.abs(e[1] - COMBO_EVENTS[i][1]) < EPS &&
      e[2] === COMBO_EVENTS[i][2] && e[3] === COMBO_EVENTS[i][3]);
    check('Original three hits and combo-window events are preserved', eventsMatch,
      { actual, expected: COMBO_EVENTS, hitCount: actual.filter(e => e[0] === 'hit').length });
    if (!fs.existsSync(filenames.baseline)) {
      group.checks.push({ name: 'Unmodified animation JSON against prior local baseline', passed: null, skipped: true,
        details: { reason: 'Optional pre-motion-revision.json is absent; basic behavior and original three-hit events are still checked.' } });
      return;
    }
    result.baselineCompared = true;
    const baseline = readJson(filenames.baseline), preserved = [], changed = [];
    for (const name of Object.keys(baseline.animations)) {
      if (['walk', 'knockback', 'attack_thrust'].includes(name)) continue;
      (sameAnimation(baseline.animations[name], skeleton.animations[name]) ? preserved : changed).push(name);
    }
    check('Original animations remain unchanged except authorized walk/knockback/thrust/FX revisions', changed.length === 0,
      { preservedCount: preserved.length, preserved, changed, excluded: ['walk', 'knockback', 'attack_thrust', 'fx_* timelines'] });
  });
  result.passed = result.sections.every(s => s.passed);
  return result;
}

module.exports = { run, poseDifference };
if (require.main === module) {
  try {
    const options = {};
    for (let i = 2; i < process.argv.length; i++) {
      const flag = process.argv[i];
      if (flag === '--json') options.json = true;
      else if (['--poses', '--report', '--skeleton', '--manifest', '--baseline', '--run-baseline', '--revision-baseline'].includes(flag) && process.argv[i + 1])
        options[flag === '--run-baseline' ? 'runBaseline' : flag === '--revision-baseline' ? 'revisionBaseline' : flag.slice(2)] = path.resolve(process.argv[++i]);
      else throw new Error(`Unknown/missing argument: ${flag}`);
    }
    const report = run(options);
    if (options.json) console.log(JSON.stringify(report, null, 2));
    else {
      for (const section of report.sections) {
        console.log(`\n${section.title}`);
        for (const check of section.checks) {
          console.log(`  ${check.skipped ? 'SKIP' : check.passed ? 'PASS' : 'FAIL'} ${check.name}`);
          if (check.passed === false) console.log('    ' + JSON.stringify(check.details));
        }
      }
      console.log(`\n${report.passed ? 'PASS' : 'FAIL'}; baselines compared: motion=${report.baselineCompared}, pre-run=${report.runBaselineCompared}, thrust-roll=${report.thrustRollBaselineCompared}`);
      console.log('Details: add --json. Uses actual Spine sampled poses, not animation-building code.');
    }
    process.exitCode = report.passed ? 0 : 1;
  } catch (error) {
    console.error('Motion acceptance could not run: ' + error.message);
    process.exitCode = 1;
  }
}
