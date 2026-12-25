// Plays every .vrma file in the repository in three-vrm, through its own VRM Animation
// importer, and compares every frame's humanoid joint positions with the sibling
// .expected.json file. Fails when the worst joint error exceeds 1e-5 m.
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import * as THREE from 'three';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { VRMLoaderPlugin } from '@pixiv/three-vrm';
import { VRMAnimationLoaderPlugin, createVRMAnimationClip } from '@pixiv/three-vrm-animation';

globalThis.self = globalThis;

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');
const tolerance = 1e-5;
const skip = new Set(['.git', 'node_modules', 'bin', 'obj', 'artifacts', 'Library', 'Logs', 'TestResults']);

function findVrma(dir, out = []) {
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    if (entry.name.startsWith('.') && entry.name !== '.github') continue;
    if (entry.isDirectory()) {
      if (skip.has(entry.name)) continue;
      findVrma(path.join(dir, entry.name), out);
    } else if (entry.name.endsWith('.vrma')) {
      out.push(path.join(dir, entry.name));
    }
  }
  return out;
}

// Keeps nodes, scenes and the humanoid map only: meshes and textures are stripped so the
// avatar loads in plain Node with no WebGL or image decoders.
function strip(buf) {
  const j = JSON.parse(buf.subarray(20, 20 + buf.readUInt32LE(12)));
  const e = j.extensions, v1 = !!e.VRMC_vrm, src = v1 ? e.VRMC_vrm : e.VRM;
  const meta = { ...src.meta };
  delete meta.thumbnailImage;
  delete meta.texture;
  const out = {
    asset: j.asset,
    scene: j.scene ?? 0,
    scenes: j.scenes,
    nodes: j.nodes.map(({ mesh, skin, extensions, ...n }) => n),
    extensionsUsed: [v1 ? 'VRMC_vrm' : 'VRM'],
    extensions: { [v1 ? 'VRMC_vrm' : 'VRM']: { specVersion: v1 ? '1.0' : '0.0', meta, humanoid: src.humanoid } },
  };
  const s = Buffer.from(JSON.stringify(out));
  const p = Buffer.concat([s, Buffer.alloc((4 - s.length % 4) % 4, 32)]);
  const h = Buffer.alloc(20);
  [0x46546c67, 2, 20 + p.length, p.length, 0x4e4f534a].forEach((v, i) => h.writeUInt32LE(v, i * 4));
  return Buffer.concat([h, p]);
}

const loader = new GLTFLoader();
loader.register((p) => new VRMLoaderPlugin(p));
loader.register((p) => new VRMAnimationLoaderPlugin(p));
const parse = (b) => new Promise((ok, no) =>
  loader.parse(b.buffer.slice(b.byteOffset, b.byteOffset + b.byteLength), '', ok, no));

const files = findVrma(root).sort();
let overallWorst = 0;
let failed = 0;

for (const file of files) {
  const relative = path.relative(root, file).split(path.sep).join('/');
  const expectedPath = file.replace(/\.vrma$/, '.expected.json');
  try {
    const animation = (await parse(fs.readFileSync(file))).userData.vrmAnimations?.[0];
    if (!animation) throw new Error('no VRM animation in the file');

    if (!fs.existsSync(expectedPath)) {
      console.log(`ok    ${relative}  (played; no sibling .expected.json to compare)`);
      continue;
    }

    const exp = JSON.parse(fs.readFileSync(expectedPath, 'utf8'));
    const avatarPath = path.join(root, exp.vrm);
    const { vrm } = (await parse(strip(fs.readFileSync(avatarPath)))).userData;
    const clip = createVRMAnimationClip(animation, vrm);
    const mixer = new THREE.AnimationMixer(vrm.scene);
    mixer.clipAction(clip).play();

    let worst = 0;
    let worstJoint = '';
    let worstFrame = 0;
    for (let f = 0; f < exp.frameCount; f++) {
      mixer.setTime(Math.min(f / exp.fps, clip.duration - 1e-6));
      vrm.humanoid.update();
      vrm.scene.updateMatrixWorld(true);
      exp.joints.forEach((bone, i) => {
        const node = bone.endsWith('Eye') ? null : vrm.humanoid.getRawBoneNode(bone);
        if (!node) return;
        const p = new THREE.Vector3().setFromMatrixPosition(node.matrixWorld);
        if (vrm.meta.metaVersion === '0') { p.x *= -1; p.z *= -1; } // VRM 0.x faces -Z
        const q = exp.frames[f].p;
        const error = Math.hypot(p.x - q[3 * i], p.y - q[3 * i + 1], p.z - q[3 * i + 2]);
        if (error > worst) {
          worst = error;
          worstJoint = bone;
          worstFrame = f;
        }
      });
    }

    overallWorst = Math.max(overallWorst, worst);
    const ok = worst <= tolerance;
    if (!ok) failed += 1;
    console.log(`${ok ? 'ok  ' : 'FAIL'}  ${relative}  (${exp.frameCount} frames, ${exp.joints.length} joints, worst joint error ${worst.toExponential(2)} m at ${worstJoint} frame ${worstFrame})`);
  } catch (error) {
    failed += 1;
    console.log(`FAIL  ${relative}  (${error.message})`);
  }
}

console.log(`${files.length} files played, worst joint error ${overallWorst.toExponential(2)} m, tolerance ${tolerance.toExponential(0)} m`);
if (files.length === 0 || failed > 0) process.exitCode = 1;
