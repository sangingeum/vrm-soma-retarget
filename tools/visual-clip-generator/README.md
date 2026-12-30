# Visual clip generator

Builds the synthetic check clip, the authored walk demo clip and the expected data for the Unity
visual check and the README demo media ([`tools/unity-visual-check`](../unity-visual-check)).

```sh
dotnet run --project tools/visual-clip-generator -c Release
```

Options: `--clip <path>` (default `source-clip.json` next to this README), `--characters a,b,c`
(default `Seed-san,humanis-default,Sakurada_Fumiriya`), `--fixtures <dir>` (default `fixtures/`),
`--out <dir>` (default `tools/unity-visual-check/Assets/VisualCheckData`), `--contact-ik` (default
off; apply the opt-in foot-contact solve, see below), `--contact-ik-inplace` (default off; the same
solve for an in-place clip in its ground frame, see below), `--floor-clamp` (default off; the
floor-clamp pass, usable alone or with either contact switch, see below), `--soma77` (default off;
expand the SOMA-30 clip onto the 77-joint SOMA skeleton via `Soma77Adapter.ExpandClip` and drive
all 30 VRM finger bones directly from Kimodo's relaxed-hands template),
`--author-demo <path>` / `--author-demo-inplace <path>` (write the walk demo / its in-place
one-stride fixture).

## What it does

1. Reads `source-clip.json`: a list of keyframes, each a set of rest-normalised rotations on SOMA
   joints (axis-angle in degrees, in the SOMA rest-world frame) plus a root offset in metres.
   The frames between keyframes are interpolated (slerp for rotations, linear for the root offset).
   The pose angles compose down the SOMA hierarchy, so a key that bends a limb also carries an
   ankle key to keep the foot level: `LeftShin` +100° with `LeftFoot` −30° in the knee lift, and
   `LeftShin` / `RightShin` +80° with `LeftFoot` / `RightFoot` −35° in the root steps. Joints not
   named in a keyframe are at rest.
   The clip is 61 frames at 30 fps (2.0 s): rest, left arm raise, head nod, left knee lift, then
   three root advances with a downward root dip.
2. Samples the clip into a `SomaClip` (SOMA poses at the clip frame rate, with the source contact
   labels, phases and captures) and runs `TransferClip.Transfer` onto each character's canonical
   VRM skeleton read from the fixture (`VrmAdapter.ReadFile`). The clip result's quaternions are
   sign-continuous across frames and its diagnostics are reported once per clip.
3. Writes per character:
   - `<character>.vrma` — the retargeted clip through `VrmaExporter.Export(skeleton, clipResult)`
     (at the clip frame rate).
   - `<character>.expected.json` — the per-frame world position and local rotation of every
     humanoid joint (canonical model space, glTF right-handed, metres), the joint hierarchy
     (`parents`), the rest positions, the clip's phases with the contact joints the source
     keeps planted, and the frames to render.
4. Reads each `.vrma` back with `VrmaReader` and exits non-zero unless its forward kinematics
   reproduces the expected positions to 1e-4 m.

The tool is deterministic: the same `source-clip.json` and fixtures give the same bytes.

## The walk demo clip

`source-clip-demo.json` is a second, authored clip in the same keyframe format: a natural-looking
walk cycle of two strides — 91 frames at 30 fps (3.0 s), with alternating hip, knee and ankle
flexion, opposite arm swing, torso counter-rotation, a hip bob and a straight root advance
(2 × 1.20 m, 0.80 m/s on the SOMA skeleton). Frame 0 and frame 90 are the same pose, so frames 0–89
loop seamlessly. It was added for the README demo media; the check clip above is unchanged.

Its keyframes are generated deterministically from an analytic gait description (one keyframe per
frame, so the generator's slerp reproduces the authored curve):

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --author-demo tools/visual-clip-generator/source-clip-demo.json
```

and the retargeted demo data for the Unity sequence render is written to a separate directory
(with the recorded per-clip default `--contact-ik`, see "Foot-contact IK (opt-in)" below):

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/source-clip-demo.json \
  --out tools/unity-visual-check/Assets/VisualCheckDataDemo \
  --contact-ik
```

Every joint angle is a periodic function of the gait phase `p` (0 = left heel strike, 1 = the next
left heel strike): the thigh swings ±24° with a near-linear sweep through stance (so the stance
foot tracks the root speed), the knee flexes 8–14° in stance and up to 42° in swing, the foot
rolls from 12° toes-up at heel strike to 20° toes-down at toe-off, the arms hang 78° down from
the T-pose and swing ±19° opposite to the same-side leg, the pelvis yaws ±4° and rolls ±2°, the
spine chain counter-rotates 3° per torso joint and leans 6° forward, and the neck and head bring
the head back level. The ankle key takes the remainder of the chain so the foot holds the intended
world pitch. The root height of every keyframe is solved from the skeleton's own forward
kinematics so that the lowest sole proxy (heel or toe tip of either foot) rests on the ground
plane, and the root sways ±1.8 cm sideways toward the stance leg.

**The walk demo's per-clip default is `--contact-ik`.** The clip is authored without foot IK — as
with the check clip the stance foot is only held roughly: the flat-stance ankle slides about
0.04 m/s against the 0.80 m/s root speed on the SOMA skeleton, the heel and toe roll over their
contact points, and the retargeted stride scales with each character's hip height (1.909 m /
2.243 m / 2.753 m of travel over the 3.0 s for Seed-san / humanis-default / Sakurada_Fumiriya) —
and the recorded per-clip default applies the opt-in foot-contact solve when it is retargeted
(`--contact-ik`, command above); without the switch the output is the IK-off transfer. The clip
is procedural authoring, not motion capture and not model-generated.

## The MotionBricks demo clips

`demo-clips/` holds three SOMA clips generated by the public MotionBricks SOMA ONNX model (see
[`docs/validation/motionbricks-demos.md`](../../docs/validation/motionbricks-demos.md)):
`pose_puppet.json` (385 frames), `moving_chair.json` (280 frames) and `parkour.json` (411 frames),
each with the same keyframe schema as `source-clip-demo.json`. Retarget one onto the three fixtures
with:

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/demo-clips/<clip>.json --out artifacts/unity-visual-demo/<clip>
```

The per-clip foot-contact default for these three clips and `parkour-repaired.json` is IK off:
with the solve on, each fails at least one of the four foot-contact bars on the three demo
characters ([docs/validation/foot-contact.md](../../docs/validation/foot-contact.md)).

Each clip has a sibling `<clip>.props.json` with the primitive prop boxes the Unity demo sequence
renderer draws for it (`name`, `size`, `position`, `rotation` yaw in degrees, `visibleFrom`,
`visibleTo`, `color`, in clip model space, metres): two chairs for `moving_chair`, a duck bar on two
posts, a vault box at z 5.5 and no seat for `parkour`, and none for `pose_puppet`. The boxes are visual props
only (no contact simulation). `DemoClipPropsTests` checks the specs against the clip data and
[`tools/demo-clip-checks`](../demo-clip-checks/README.md) checks the clips against the boxes
geometrically.

`parkour-repaired.json` (411 frames) is a repaired variant of `parkour.json`: the same course,
captures and props, with the vault keyframes (frames 268-327) re-authored so the tucked legs clear
the vault box and the forearms clear the thighs (`docs/validation/motionbricks-demos.md`,
"Proper-keyframe parkour repair"). `parkour.json` is the generated MotionBricks output and stays
unchanged; `parkour-repaired.props.json` carries the same four boxes as `parkour.props.json`.

## The validation scenario clips

`scenario-clips/` holds four synthetic validation scenarios authored by `ScenarioClips.cs`
(61 frames at 30 fps, one keyframe per frame in the same schema as `source-clip-demo.json`;
poses are specified as world-space aims for the arms, Euler pitches for hips/spine/head and leg
directions, solved through the SOMA rest-normalised rotations). The root height is grounded on
the `humanis-default` fixture (`fixtures/humanis-default/humanis-default.vrm`, read by
`--author-scenarios`): the pose's rest-normalised rotations are applied to the humanis-default
skeleton — the forward kinematics the retarget performs — and the lowest of the fixture's
measured rest-mesh contact proxies is set on the floor plane: the shoe sole corners (heel and
ball on the foot bone blended into the shin and the toes, toe tip on the toes bone), the pelvis
underside (crotch on Hips, back of the pelvis blended into the upper legs) and the thigh and
shin radial profiles (ten spheres along each bone segment, measured from the skin mesh). The
SOMA skeleton alone cannot ground the posed humanis body (its upper-leg joint sits 0.084 m below
the hips where humanis-default's sits 0.040 m below, and its ankle is 0.062 m above the sole
where humanis-default's is 0.135 m); the previous SOMA-space capsule proxies put the seated
humanis-default legs 4–5 cm above the floor and a pitched foot 2–3 cm below it.

- `arms_crossing.json` — the arms rise and both hands sweep across the front of the skirt
  (crossing at the centre) and back;
- `hand_on_thigh.json` — the right hand comes down onto the front of the right thigh, presses the
  skirt against the thigh and holds, then lifts back to the side;
- `sit_on_floor.json` — standing (0–2), crouch at 14, seated at 56, hold to 60. The seated pose
  keeps the pelvis upright (`HipsPitch 0`), reclines the torso 52° through the spine, pitches
  the head 40°, the legs forward (thighs (0.12, −0.02, 0.99), shins (0.05, 0, 0.999), feet
  toes-up (0.04, 0.42, 0.91)) and the hands beside the hips; grounding rests the shoe heel at
  0.000 m and sets the seated hips at 0.151 m. An upright pelvis keeps the flared skirt's
  waistband ring (pinned to the Hips rigid ring; its front and back chains hang from the
  upper-leg bones) above the floor — a reclined pelvis swings the ring 0.18 m below it;
- `stand_up.json` — the same seated pose (0–4), crouch at 46, rest at 58, hold to 60.

The 42-frame sit/stand transition (12-frame rest↔crouch segments) is the slowest that fits the
61-frame clip and keeps the per-substep arm-end motion under the 4 mm cloth particle radius:
0.78 m shoulder drop, worst frame move 0.043 m = 3.59 mm/substep (0.90× the particle radius,
0.34× the 10.6 mm minimum rest edge).

Author them deterministically with:

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --author-scenarios tools/visual-clip-generator/scenario-clips
```

These clips are validation artifacts for the local Obi skirt cloth check (see
[docs/validation/unity-visual.md](../../docs/validation/unity-visual.md)), not README demo media.
Retarget one like the demo clips:

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/scenario-clips/<clip>.json \
  --characters humanis-default --out artifacts/unity-visual-scenarios/<clip>
```

The recorded per-clip foot-contact default is `--contact-ik` for `sit_on_floor` (all four bars
pass on the three demo characters) and IK off for `stand_up` (planted-foot drift fails on all
three); the other two scenario clips keep the library default (IK off).

## Foot-contact IK (opt-in)

Pass `--contact-ik` to apply the library's opt-in foot-contact solve
(`TransferClip.Transfer(clip, target, new ContactIkOptions())`, `docs/MATH.md` section 11.8) to every
character instead of the IK-off transfer. Without the switch the tool passes no options and its
`.vrma` and `.expected.json` output is byte-identical to the pre-switch pipeline
(`VisualClipGeneratorContactIkTests`). With the switch only the two leg chains and the root height
change — the planted foot is held at its anchor and the root height is corrected; arms, spine,
head, fingers and toes keep the FK pose.

`--contact-ik-inplace` passes `new ContactIkOptions { InPlace = true }` instead: the ground-frame
solve for an in-place clip, where the planted-contact rule is evaluated against the ground
velocity (derived from the clip when `ContactIkOptions.GroundVelocity` is not set) and the planted
foot anchors travel with the ground. Its blend frames follow the source foot's ankle height
instead of holding the planted height (the root-motion path still holds it). Use it with the
in-place fixture below; on a root-motion clip use `--contact-ik`.

`--floor-clamp` turns on the floor-clamp pass (`ContactIkOptions.FloorClamp`, `docs/MATH.md`
section 11.8): after the planted-foot IK and before the pose is stored, every foot whose rest
heel or ball sole point lies below `y = 0` under the foot's current world orientation is lifted
onto the floor plane (`lift = max(0, -min(heel_y, ball_y))`, the leg solved at full weight with
the FK foot world orientation kept and an anatomy-safe knee pole). The pass is independent of the planted-contact classification:
`--floor-clamp` alone passes `new ContactIkOptions { Enable = false, FloorClamp = true }` (no
planted solve), and with `--contact-ik` or `--contact-ik-inplace` it runs after the planted solve.
The library default (`FloorClamp = false`) and the no-switch output are unchanged. Measured on
`pose_puppet` with the planted solve on, the rest-height stand-up depth (3.50 / 13.69 / 7.39 cm for
Seed-san / humanis-default / Sakurada_Fumiriya) and the sit-floor depth (8.16 / 18.34 / 11.43 cm)
drop to the rest plane with the sole-plane clamp (the lowest sole point is 0.00 mm below `y = 0` in
every region); the stand-up leg frame-to-frame rotation is 4.98 degrees before and 5.61-6.67
degrees after the clamp. The rows, the four-bar regression check on the passing clips and the
residual are in
[`docs/validation/foot-contact.md`](../../docs/validation/foot-contact.md) section "Floor-clamp
pass".

**Per-clip default (recorded 2026-12-29).** The library default and the no-switch tool path stay
unchanged (IK off, byte-identical output); the recorded per-clip default is which switch to pass
for each committed clip:

| clip | per-clip default |
| --- | --- |
| `source-clip-demo.json` (`soma_walk_demo`) | `--contact-ik` |
| `scenario-clips/sit_on_floor.json` | `--contact-ik` |
| `source-clip-demo-inplace.json` | `--contact-ik-inplace` |
| `demo-clips/pose_puppet.json`, `moving_chair.json`, `parkour.json`, `parkour-repaired.json` | IK off |
| `scenario-clips/stand_up.json` | IK off |

Any clip not listed keeps the library default (IK off). `--floor-clamp` is opt-in for every clip and
is not part of the planted-solve defaults above: the committed `pose_puppet` and `parkour` demo
renders use `--floor-clamp` (clamp alone, removing below-floor sole penetration without planted
anchors), whereas `moving_chair` stays unclamped because lifting its seated feet raises the thighs
into the Obi skirt cloth (`docs/validation/unity-visual.md`). Since the 2026-12-29 media refresh the
committed walk demo data (`tools/unity-visual-check/Assets/VisualCheckDataDemo/`) and the README
walk media are the `--contact-ik` output; the three MotionBricks demo clips stay IK off. The measured IK-off vs IK-on numbers for the four demo
clips, the two scenario clips and the repaired parkour clip on the three demo characters, the
in-place fixture on the three demo characters, the four bars and the per-clip basis are in
[`docs/validation/foot-contact.md`](../../docs/validation/foot-contact.md).

## The in-place walk fixture

`source-clip-demo-inplace.json` is the walk demo made in place: one stride (frames 0–45, 46 frames
at 30 fps, frame 0 and frame 45 are the same pose so it loops exactly), the same rest-normalised
rotations as `source-clip-demo.json` with the root's forward advance removed and its lateral sway
kept. The ground moves backwards under the fixed root at 0.80 m/s, so the stance foot travels
backwards at that speed and the library's in-place ground-frame contact solve holds it; the
committed fixture is what `tests/VrmSomaRetarget.Tests/InPlaceFootContactTests.cs` measures. It is
generated deterministically from the same analytic gait as the demo:

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --author-demo-inplace tools/visual-clip-generator/source-clip-demo-inplace.json
```

Retarget it with `--contact-ik-inplace` (the in-place ground-frame solve):

```sh
dotnet run --project tools/visual-clip-generator -c Release -- \
  --clip tools/visual-clip-generator/source-clip-demo-inplace.json \
  --characters humanis-default --out artifacts/in-place-walk --contact-ik-inplace
```

## The clip has no foot IK

The arm raise, head nod and knee lift keep the root still, so the feet stay at their rest
position. The root steps translate the root forward and dip it 2 cm; the feet are not
re-planted (the default tool path passes no contact options), so in that phase the feet slide, and
the dip pushes the mesh below the ground plane. That is deliberate: it gives the contact and
penetration measurements a non-trivial signal to report. `--contact-ik` applies the opt-in solve
described above when a contact-preserving clip is wanted.
