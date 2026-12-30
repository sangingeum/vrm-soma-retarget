# Dynamic garment behaviour: the seated skirt, contact friction and a hybrid garment architecture

Research note for a seated skirt that ends on the floor instead of draping over the lap. It
answers what the references say about the mechanisms involved, what the current constraint
architecture actually is, why the seated skirt goes to the floor, which hypotheses the evidence
ranks where, the minimal one-variable experiments that test them, and the reusable
character-garment architecture the evidence supports. It changes no production default: the
local Obi rig gained sweep switches only, and every production value is unchanged.

**Sources.** The installed Obi 7.2 source (`tools/unity-visual-check/Assets/Obi/`, a paid package
that is git-ignored and not part of this repository) is the authority for every API, formula and
constraint-order claim below and is cited by file and type; the public Obi manual (7.1 edition:
Skin constraints, Character clothing tutorial, Collisions, Convergence, ObiSolver, Attachments)
is cited for the parameter meanings. Where the 7.2 source differs from the manual the source
wins and the text says so. The other engines are quoted from their public documentation: Unity
Cloth (`ClothSkinningCoefficient.maxDistance`, `Cloth.friction`, capsule and sphere colliders
only), PhysX cloth (motion constraints, collision), Marvelous Designer's Animation mode (Avatar
Tape, Tack on Avatar, Simulation Quality) and NVIDIA APEX Clothing. Papers: Cordier and
Magnenat-Thalmann, *Real-time Animation of Dressed Virtual Humans*, Computer Graphics Forum
21(3), 2002; Bridson, Marino and Fedkiw, *Simulation of Clothing with Folds and Wrinkles*,
SCA 2003; Steele, Leprevost, Gossart and Henderson, *A position-based dynamics system for
animated character effects*, SIGGRAPH 2014 Talks; Ali, Mohammed, Al-Sharify and Kolivand,
*Real-Time Cloth Simulation on Virtual Human Character Using Enhanced Position Based Dynamic
Framework Technique*, Baghdad Science Journal 17(4), 2020; Wolff, Herholz, Ziegler, Link,
Brügel and Sorkine-Hornung, *Designing Personalized Garments with Body Movement*, Computer
Graphics Forum 42(1), 2023.

The measured numbers are the validation record's: the `pose_puppet` clip on `humanis-default`,
re-authored in smoother pose_puppet and measured in seated-skirt floor (per-frame lap and floor contact), grounded sit_floor / skin-compliance
(skin compliance and radius, the grounded `sit_floor` clip) and the cloth-friction and leash sweep below. The
report fields named in the text are the local Obi rig's (`sequence-report.json`, the `skirtCloth`
object), documented in the tool README.

## 1. What the references say

### 1.1 The animation term is a leash around the skinned position, not an attachment

The manual's skin constraints "prevent particles from deviating too much from their skinned
position, and give fine control over how animation and simulation blend together". The *skin
radius* is a sphere centred at the particle's skinned position — "the only area where the
particle can move freely"; radius 0 makes the particle 100 % skinned (no simulation at all) and a
larger radius "throws more simulation into the mix". *Skin backstop* and *backstop radius* are a
collision sphere around the skinned surface that limits how far a particle may sink into it.
*Skin compliance* is a compliance in m/N; 0 tries to be complete stiffness.

The installed 7.2 Burst implementation (`BurstSkinConstraintsBatch.SkinConstraintsBatchJob`,
`Scripts/Common/Backends/Burst/Constraints/Skin/BurstSkinConstraintsBatch.cs`) is one job per
constraint:

```
d = |particle − skinned position| // skinPoints[i] is the animated skinned position
constraint = max(0, d − radius)
compliance = skinCompliance[i] / substepTime²
dlambda = (−constraint − compliance·λ) / (1 + compliance)
deltas += dlambda · toSkin / d
```

and the backstop is a hard limit (`constraint = min(0, b − collisionRadius)`, no compliance).
Three consequences a seated skirt depends on:

1. **Below the radius the constraint contributes nothing at all.** `constraint` is clipped at 0,
   so a radius larger than a particle's distance from its skinned position is an off switch for
   that particle — any compliance, any iteration count.
2. **The compliance is divided by the substep squared.** At the rig's 1/360 s substep a
   compliance of 0.05 is 0.05 × 129 600 = 6480, and the correction factor is
   1 / (1 + 6480) = 0.00015: the soft leash corrects 0.015 % of the violation per evaluation.
   The meaningful range is around 10⁻⁵ … 10⁻³, not 0.005 … 0.05.
3. **It is not an attachment.** It pulls a particle toward an animated point, it does not pin it;
   a particle inside its radius is completely free. Attachments are pin constraints (section 1.4).

### 1.2 Constraint roles and convergence

Obi projects constraint groups in a fixed order inside each substep (the `Oni.ConstraintType`
enum: tether, volume, chain, pinhole, bending, distance, shape matching, bend/twist,
stretch/shear, pin, particle collision, density, collision, skin, aerodynamics, stitch, particle
friction, friction), each group with its own iteration count and evaluation order (sequential
Gauss–Seidel or parallel Jacobi). The solver computes `maxIterations` over the enabled groups,
visits each group at a padding interval, runs a final pass in enum order and then projects the
collision group once more at the end (worked out in
[the Obi 7.2 collision study](obi-collision-architecture.md), section 1.2). The manual's
*Convergence* page is explicit that **substeps** are the primary stiffness/quality dial and that
per-group iterations are a refinement ("you should never need to use more than 2 or 3
iterations").

The roles as a skirt feels them: *distance* — the rest edges (stretch compliance 0 makes them
inextensible; `maxCompression` allows an edge to shorten, which a closed hem ring needs to
collapse); *bending* — folds and creases; *skin* — the animation leash of section 1.1; *pin* —
the waistband attachment; *collision* — the body projections; *friction* — the tangential
response of a contact (section 1.5).

### 1.3 The solver, and what friction can see of a moving limb

Obi advances in `substeps` steps of `stepTime / substeps` and applies gravity and damping on
the solver; the rig's solver transform is the identity, so solver space is world space. The
friction batch computes its relative velocity as the particle's velocity (from
`positions` against `prevPositions`) minus the collider's rigidbody velocity — and it subtracts
nothing when the collider has no rigidbody (`rigidbodyIndex < 0` in
`BurstColliderFrictionConstraintsBatch.FrictionConstraintsBatchJob`). The rig's eleven body
capsules are kinematic objects repositioned from the bones every frame and carry no rigidbody,
so a cloth–body friction contact is evaluated against a surface the solver treats as
stationary: friction resists the cloth sliding over the body, it does not make a moving thigh
carry the cloth. A limb that moves between frames changes the contact point but does not enter
the tangential velocity.

### 1.4 Attachments and collisions

A pin constraint and a collision that overlaps it fight each other: the manual's *Attachments*
page recommends excluding the attached particles from the colliders with a collision
category/mask, or relaxing the attachment. The rig uses the compliant route: the waistband is
212 dynamic pin constraints (linear compliance 2.0, rotational compliance 10 000 — off — and
the particles keep their inverse mass) on a `SkirtPinTarget` collider that follows the Hips
bone, so a collision can push the ring out of a thigh and the pin pulls it back. A skin
constraint is not an attachment: it is the leash of section 1.1 and can only pull toward the
skinned point.

### 1.5 Collision materials, and the friction cone

`ObiCollisionMaterial` carries static friction, dynamic friction, stickiness, stick distance, a
combine mode and rolling friction; actors and colliders can each name one. The 7.2 Burst batch
(`BurstColliderFrictionConstraintsBatch.FrictionConstraintsBatchJob`) solves Coulomb friction
on every contact:

```
dynamicFrictionCone = normalLambda / dt · dynamicFriction
staticFrictionCone = normalLambda / dt · staticFriction
if (|newTangentLambda| > staticFrictionCone) clamp to ±dynamicFrictionCone
```

and returns zero when both friction coefficients are zero or when `normalLambda ≤ 0` and
`stickLambda ≤ 0` — a contact with no normal impulse has no friction. Materials combine per the
combine mode (average by default); `CombineCollisionMaterials` takes the particle's material,
the collider's, or their combination, and **falls through to `new BurstCollisionMaterial()` — a
plain struct whose fields are all zero — when neither side has one**.

Stickiness is a separate adhesive term (`BurstContact.SolveAdhesion`):
`constraint = stickiness · (1 − distance / stickDistance) · dt` within `stickDistance` (the
broadphase expands collider bounds by `stickDistance` so contacts can exist that far apart). It
is an adhesion *force*, not the dynamic sticking *constraint* of Bridson et al. (section 1.7),
which keeps a point at a fixed offset in a target triangle's own frame.

### 1.6 The other engines

- **Unity Cloth.** A skinned-mesh cloth whose per-vertex `ClothSkinningCoefficient` carries
  `maxDistance` — the distance a vertex is allowed to travel from its skinned mesh position; the
  documentation says the component makes sure the vertices *stay within* it, and a zero value is
  fully skinned. That is the skin radius as a *hard* bound, with no compliance. A per-vertex
  collision sphere (`collisionSphereRadius` / `collisionSphereDistance`) serves self collision,
  and one cloth-level `friction` covers colliding with the character. Collision is with the
  explicit capsule/sphere collider arrays only — no arbitrary world geometry.
- **PhysX cloth.** The same three-part model in a different vocabulary: per-vertex motion
  constraints (a maximum distance and a stiffness around the skinned position), collision
  against capsules/spheres/convex shapes, and friction.
- **Marvelous Designer, Animation mode.** The manual has the user attach the garment to the
  recorded avatar with *Avatar Tape* or *Tack on Avatar* ("attach shoulder and sides of the
  garment") before recording, treat a pose change as a re-simulated *transition animation*, and
  set *Simulation Quality* to Complete ("Complete increases the number of simulation checks ...
  recommended ... as motion data increases garment collision"). The garment is not left hanging
  from its waistband alone.
- **NVIDIA APEX Clothing.** Cloth collides against collision geometry taken from the character's
  physics asset (the ragdoll's capsules and convex shapes) and is skinned to the skeleton — the
  industry form of the same "animation bound + body proxies" model.

What every one of them carries that the current rig does not: a per-region animation bound, a
body collision model, and a friction term — with an authored decision about which regions follow
the animation and which are free.

### 1.7 Papers

- **Cordier and Magnenat-Thalmann 2002** split a garment by how it lies on the body into
  *tight* (follows the skeleton rigidly, no simulation), *loose* (moves near the skin: discs
  perpendicular to the limb, a control lattice on the trunk) and *floating* (free particles with
  collision against two cylinders for the legs). The regions are classified from the rest shape
  by the cloth-to-skin distance, and boundary vertices are anchored by the neighbouring region.
  It is the hybrid idea in its original form; the paper's own stated limit is that the split is
  fixed at the rest pose and does not follow the pose.
- **Bridson et al. 2003** contribute robust collision, contact and friction handling, a mixed
  explicit/implicit integrator, a bending model, and the **dynamic sticking constraint**:
  *adhering regions* on the cloth and *sticky regions* on the target geometry; when an adhering
  point comes within a tolerance of a sticky triangle its offset is recorded in that triangle's
  local frame and the constraint holds it there (translating and rotating with the target),
  fading out toward a threshold. This is the reference mechanism for "hold the skirt where it
  touches the lap and release it elsewhere", and it is positional, unlike Obi's adhesion force.
- **Steele et al. 2014** is a production position-based system for animated character effects
  (fast, stable, and built for artist control and iteration). It backs (a) the PBD/compliance
  model this rig uses and (b) explicit control constraints (sticking, attachments) as a normal
  production tool rather than a cheat.
- **Ali et al. 2020** is PBD cloth on an animated virtual human with density constraints for
  incompressibility, self collision and collision against *moving capsules*, benchmarked against
  APEX. It is the capsule-proxy plus PBD combination the rig already runs.
- **Wolff et al. 2023** designs a garment against a set of body poses, alternating cloth
  simulation with a stretch-driven rest-shape adjustment. The transfer: the skirt's rest shape
  and its per-vertex animation offsets can be solved for the seated pose instead of assuming the
  standing rest shape is a fair reference — a design-side answer where the simulation-side
  answer is the leash.

## 2. The current constraint architecture

The local Obi rig is the only place the skirt is simulated (`-vcSkirtCloth obi`); the committed
runtime keeps the VRM spring-bone skirt. Everything below is `humanis-default` (the other two
fixtures have no skirt-weighted triangles).

| Property | Value |
| --- | --- |
| cloth mesh | `Body.baked` sub-mesh 1, 138 vertices / 220 triangles; barycentric subdivision order 4 gives 1,869 vertices / 3,520 triangles, welded at 0.1 mm to **1,848 particles** |
| rest edges | 0.011–0.026 m (median 0.017), source 0.043–0.102 |
| particle collision radius | 0.004 m (the blueprint's half-shortest-edge default would be about 0.023 m) |
| waistband | **212 dynamic pin constraints** (213 ring vertices; the 33 skirt vertices weighted on the hips bone); linear compliance 2.0, rotational compliance 10 000 (off), inverse mass kept; target = a `SkirtPinTarget` collider that copies the Hips bone pose every frame |
| skin leash | radius **0.50 m**, compliance **0.05** (→ 0.05 × 129 600 = 6480 at the 1/360 s substep), backstop radius 0; 2 iterations |
| distance | stretch compliance 0, `maxCompression` 1.0, 12 iterations |
| bending | compliance 0.05, max bending 0.08, 2 iterations |
| collision | 6 iterations; 1 contact pass per 1/30 s step (contacts are generated once per step, from the positions at its start, and held through the substeps) |
| friction | **none — no `ObiCollisionMaterial` on the cloth or on any collider**; the friction group (1 parallel iteration) is enabled but its cone is zero (section 1.5) |
| solver | Burst; 12 substeps of 1/360 s per 1/30 s clip frame; gravity (0, −9.81, 0); damping 0.05; 60 warm-up steps at frame 0; `-job-worker-count 1` |
| collisions | collision margin 0.02 m, max depenetration 10 m/s |

Eleven body capsules (`CapsuleCollider` + `ObiCollider` on a child object, endpoints re-read
from the humanoid bones every frame; `ObiCollider.Thickness` is the contact offset added to the
radius in the narrowphase):

| capsule (L/R) | bones | radius | offset | effective |
| --- | --- | ---: | ---: | ---: |
| hips | hips → spine | 0.095 | 0.002 | 0.097 |
| upperLeg ×2 | upper leg → lower leg, head moved 12 % of the thigh down | 0.092 | 0.002 | 0.094 |
| lowerLeg ×2 | lower leg → foot | 0.050 | 0.006 | 0.056 |
| upperArm ×2 | upper arm → lower arm | 0.045 | 0.033 | 0.078 |
| forearm ×2 | lower arm → hand | 0.032 | 0.036 | 0.068 |
| hand ×2 | wrist → middle-finger proximal (0.065 m) | 0.039 | 0.002 | 0.041 |

There is no pelvis, torso or chest capsule (a torso capsule and a measured pelvis proxy were
swept and rejected on other clips). The floor is a 400 × 0.2 × 400 m box
with its top face at y = 0; the props are boxes from the clip's prop spec; each is mirrored into
a world-space box `ObiCollider`.

Per frame (the joint/palm/pelvis proxy synchronisation proof):

```mermaid
flowchart TD
    A["clip pose applied to the humanoid bones"] --> B["capsule endpoints from the bones,<br/>floor and prop boxes placed"]
    B --> C["Physics.SyncTransforms() then<br/>collider world update"]
    C --> D["StartSimulation(1/30 s, 1)<br/>12 substeps of 1/360 s"]
    D --> E["constraint groups in enum order,<br/>collision projected again at the end of each substep"]
    E --> F["measure: lap / floor per frame, drape,<br/>penetration, stretch, hem lift"]
```

Against the list in section 1.6 the rig has the body capsules and the pin attachment, and lacks
the other three parts: a per-region (or any) animation bound — the 0.50 m radius is larger than
the observed 0.17–0.34 m displacement — a pelvis/crease collider, and any friction.

## 3. Why the seated skirt ends on the floor

The measurements are the pose_puppet clip on humanis-default (frames 60–140 and 270–340 are the
two seated holds; 152–259 the lying frames). At the seated holds the free skirt is 89.1 / 90.3 %
within 1 cm of the floor and 4.6 / 2.3 % within 1 cm of a thigh capsule (`floorContactByFrame`,
`lapContactByFrame`); the hem ring is 0.174 m below its rigid skinned height at frame 104
(−0.204 at 110, −0.256 at 152; `hemMeanLiftByFrame`). The skirt is on the floor around the legs.

**A caveat on the lap number first.** The lap-contact test is
`distance(particle, thigh segment) − (capsule radius + particle radius) ≤ 1 cm`. At frame 104
the thigh capsule (its head 12 % of the thigh below the hip joint) has its axis at y = 0.082 →
0.110 with radius + offset 0.094, so its top line is at 0.176 → 0.204 m and its bottom at
−0.012 m: the capsule is sunk 12 mm into the floor at the hip end. A particle resting on the
floor (y = 0.004) at horizontal distance x from the axis already counts when
√(x² + (axis_y − 0.004)²) ≤ 0.092 + 0.004 + 0.01, i.e. for x ≤ 0.0525 m. **The test counts a
±5 cm strip of floor beside the thigh as lap contact**, so the lap fraction is an upper bound on
"on the lap"; the hem lift and the floor fraction are the clean statements. (In the lying
frames the capsule bottom is at +0.012 m (frame 200) and the floor strip shrinks to 1.6 cm, so
the drape numbers there are close to the intended test.)

**What happens.** The sit-down carries the skirt forward with the legs and it lands around the
thighs (lap contact 33.1 % at frame 104, the rise in seated-skirt floor); six frames later the same test
reads 0.4 % (110) and the cloth is flat on the floor, 97 % of it within 1 cm of the floor at
104. The cloth does not stay near the thighs: it spreads out on the floor around the legs, and
the hem is at the floor from frame 104 on. Nothing pulls it back:

- **The animation term is exactly zero.** Every particle's distance from its skinned position at
the seated pose is 0.17–0.34 m (hem lift 0.17 m, mean displacement 0.24 m) and the skin radius
is 0.50 m, so `max(0, d − radius) = 0` for every particle (section 1.1): the skin constraint
contributes nothing. Even past the radius, compliance 0.05 is 6480 after the 1/dt² scaling and
corrects 0.015 % of the violation.
- **The contact response is exactly normal.** No collision material is assigned, so the friction
cone `normalLambda/dt · friction` is 0 for every contact (section 1.5); the collision projects
the particles out of the capsules and nothing removes tangential velocity.
- **The only support is the floor.** The waistband pins hold the top of the skirt; the free
cloth has gravity, the distance and bending constraints and the normal collision projections.
The thigh capsule is a rounded hump 0.18–0.20 m tall (both thighs overlap across the centre
line) with no flat shelf, and the skirt is wider than it; the lower-energy state is the cloth
on the floor.
- **The skinned reference is the only other source of lift, and it is 0.17 m above the cloth.**
The skirt chains hang off the upper-leg bones, so the skinned skirt rides up on the thighs when
the legs flex; the simulated cloth has no mechanism that follows it.

**What moves it** (the numbers are section 5): the friction sweep shows the mechanism directly.
Friction 0.3 and 0.8 leave the drape on the floor (seated lap 2.8 %, hem −0.174); friction 1.5
puts the hem back at its skinned height (−0.003 m) and the seated lap at 30.7 / 41.7 %, with
the floor share falling to 0.9 % in the first hold. Friction is therefore the variable that
decides between the two states — but the coefficient the model needs is at the top of the range,
and the holding costs: skin-layer inside samples 468 379 against 24 103, edge stretch 18.2
against 13.6, mesh-surface samples deeper than 1 cm 314 against 0, and the lying-frame floor
share 23.2 % against the 57 % bar. Static 1.5 with dynamic 0.6 holds the lap further (45.1 /
51.6 %) at a worse cost (stretch 37.2×, 12 945 mesh samples deeper than 1 cm). On the leash
side, grounded sit_floor / skin-compliance pass's hard clamp (compliance 0) moves the hem to the skinned height at 4–9× the
skin penetration and 17–21× the stretch, and the cloth-friction and leash soft leash (radius 0.15, compliance
0.0005) is the graded version of the same pull (section 5).

## 4. Ranked hypotheses

Ranked by how much of the measured behaviour each one explains, with the evidence that supports
or limits it.

**1. A missing tangential contact response (no friction at all).** The rig assigns no collision
material, so the friction job falls through to the all-zero struct and every contact is a
normal projection (section 1.5). *Evidence:* friction 0.3 / 0.8 → seated lap 2.8 / 2.8 %, hem
−0.174 m (no change); friction 1.5 → seated lap 30.7 / 41.7 %, hem −0.003 m. The contact
response is the variable that decides the outcome. *Limit:* the coefficient needed is at the top
of the range and the holding comes with 19× the skin-layer inside samples, stretch 18.2× and a
lying floor share of 23.2 % — the friction holds the cloth against colliders that do not cover
the body mesh (section 1.6's missing collision model). As a single change it fails the
acceptance guards; as a mechanism it is the leading explanation.

**2. The animation leash is off — by radius and by a compliance scale.** Radius 0.50 m exceeds
every particle's distance from its skinned position at the seated pose (0.17–0.34 m), and a
compliance of 0.05 is 6480 after the solver's 1/dt² scaling (0.015 % correction per
evaluation); the grounded sit_floor / skin-compliance sweep of 0.02 / 0.01 / 0.005 was still in that inert regime (0.04 % /
0.08 % / 0.15 %). *Evidence:* compliance 0 does act — hem −0.123 m, lap 23.2 / 37.4 % at radius
0.50; −0.009 m and 19.8 / 33.5 % at radius 0.20 — and every working setting also raises the
skin-layer inside samples 4–9× and the stretch to 17–21×, because the skinned reference shape
is not collision-free at the seated pose (the cloth the thigh bones carry is inside the thigh
mesh). *Limits:* a hard clamp is not acceptable; the soft leash (section 5) is the graded form.

**3. The collision geometry leaves the lap and the hips without a supporting surface.** At
frame 104 the lap is two overlapping 0.094 m-radius capsules with a rounded top at 0.176–0.204
m, no flat shelf, a 4.3 cm crease gap where the upper-leg capsule starts 12 % below the hip
joint, and no pelvis or torso capsule (the 11 capsules cover 75 % of the rest body vertices).
*Evidence:* the levers that changed the geometry did not move the drape — hips radius 0.13 m
(lap 5.8 / 7.3 %), the measured pelvis proxy at p95 (4.9 / 5.2 %) in seated-skirt floor, and the full
0.164 m pelvis capsule collapsed the drape to 6.3 % in surface-collision sweep. *Reading:* a gap that matters
when the cloth is held against the body (the friction rows above), not the cause of the slide.

**4. The clip sinks the body 0.0296 m and buries the thigh capsule in the floor.** The sit_floor
pose puts the hips joint at 0.120 m (fingers −0.009 m below the floor); the thigh capsule's
bottom is −0.012 m at frame 104, so the lower third of the lap is inside the floor and the
lap-contact test counts a floor strip (section 3). *Evidence:* grounding the pose (+0.03 m) removes the sink (−0.0016 m) and improves the clip numbers (skin inside 17 771,
whole-body 204 453) but lowers the seated lap contact to 0.18 / 0.40 % — the skirt stays beside
the legs instead of settling over them. *Reading:* a real clip defect to fix on its own merits;
not the drape cause.

**5. The skirt's own length and rest shape.** The skirt runs from the hip joint (0.935 m at rest)
to a hem ring at 0.627–0.664 m — about 0.31 m. Seated, the hip joint is at 0.120 m, so a hem
hanging straight would be 0.19 m below the floor: the fabric must fold and spread on the floor
whatever the parameters, and the only "on the lap" reference is the skinned skirt the thigh
bones carry up. *Reading:* a design constraint on what the model can be asked to do, and the
motivation for the region design of section 6.

**Excluded by seated-skirt floor / ** penetration as the cause (0 skin-layer inside samples at
the sit_floor captures, 104 and 304); a missing collider at the lap (the levers above); contact
refresh (2 passes does not move the drape); the skin-radius window (tightens the hem radially
but not its height).

## 5. One-variable experiments

Every row is one `-vcEvery 1000` run of the pose_puppet clip on humanis-default
(`-vcSkirtCloth obi -vcSpringBones on -vcSpringGravity 0.3 -job-worker-count 1`, the smoother pose_puppet
clip data, `-vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcFollow xz`), the same flags seated-skirt floor
and grounded sit_floor / skin-compliance used. Seated numbers are the means over frames 60–140 and 270–340; drape numbers
the lying frames 152–259; all columns are `skirtCloth` report fields. The baseline row was
re-run this round with the new switches unset and reproduces the grounded sit_floor / skin-compliance numbers exactly
(lap 4.62 / 2.29 %, floor 89.10 / 90.28 %, drape 9.73 / 84.56 %, skin inside 24 103, stretch
13.58×, hem −0.174 m). The report carries the effective friction and leash values
(`clothFriction`, `clothStaticFriction`, `clothDynamicFriction`, `clothStickiness`,
`clothStickDistance`, `bodyFriction`; a value the sweep did not set is NaN).

| config (one variable) | seated lap / floor 60–140 | seated lap / floor 270–340 | drape lap / floor | skin inside / worst | stretch / >2× | hem lift @104 | mesh > 1 cm |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline (no collision material) | 4.62 / 89.10 % | 2.29 / 90.28 % | 9.73 / 84.56 % | 24 103 / 0.0510 m | 13.58× / 95 | −0.174 m | 0 |
| `-vcClothFriction 0.30` | 2.79 / 88.09 % | 4.12 / 90.52 % | 5.67 / 84.78 % | 24 260 / 0.0742 m | 21.57× / 193 | −0.175 m | 49 |
| `-vcClothFriction 0.80` | 2.80 / 89.42 % | 2.68 / 90.39 % | 3.91 / 85.34 % | 21 312 / 0.0596 m | 16.90× / 259 | −0.174 m | 57 |
| `-vcClothFriction 1.50` | 30.69 / 0.86 % | 41.70 / 26.40 % | 39.71 / 23.17 % | 468 379 / 0.0756 m | 18.20× / 214 | −0.003 m | 314 |
| `-vcClothStaticFriction 1.50 -vcClothDynamicFriction 0.60` | 45.11 / 24.98 % | 51.56 / 34.23 % | 46.38 / 39.33 % | 131 755 / 0.0664 m | 37.16× / 177 | −0.050 m | 12 945 |
| `-vcSkinRadius 0.15 -vcSkinCompliance 0.0005` | 28.68 / 30.93 % | 32.84 / 47.50 % | 31.19 / 53.41 % | 105 107 / 0.0695 m | 24.67× / 147 | +0.001 m | 1 618 |

`stretch` is `clothMeshMaxEdgeStretchRatio` (the 20× bar), `mesh > 1 cm` is
`meshSurfaceOverlapFreeDeeperThan1cm`, `skin inside` is `bodyMeshSkinSurfaceInsideSamples`
with its worst depth; the whole-body inside count is 235 883 baseline, 207 813 / 267 729 /
922 737 / 672 794 / 368 207 in row order. The mean solve time stayed 46.5–48.2 ms (the 50 ms
bar). Drape bars are lap ≥ 35 % and floor ≥ 57 %: the baseline meets the floor and not the lap,
and no new row meets both.

**Reading.**

- **Friction is the switch, and it has a threshold between 0.8 and 1.5.** 0.3 and 0.8 leave
the drape where it was (seated lap 2.8 %, hem −0.174 m) and cost stretch and mesh samples;
1.5 lifts the hem to its skinned height (−0.003 m) and holds the seated lap at 30.7 / 41.7 %.
The slip is slower but not stopped at 0.8 (lap by frame 104→112: 35 → 17 → 7 → 4 → 3 → 2 → 1 %, against
33 → 8 → 3 → 2 % at baseline).
- **At 1.5 the holding is bought against the body.** Skin-layer inside samples rise 19×, the
edge stretch to 18.2×, mesh-surface samples deeper than 1 cm from 0 to 314, and the lying-frame
floor share falls to 23.2 % (the skirt stays on the legs when the character lies down). The
static-high / dynamic-low pair reaches a higher lap (45.1 / 51.6 %) at 37.16× stretch and
12 945 mesh samples: it is the static coefficient that grips, and a low dynamic one lets the
cloth slip again once gripped.
- **The soft leash is the graded version of the grounded sit_floor / skin-compliance clamp and costs the same way.** With
radius 0.15 m and compliance 0.0005 (0.0005 × 129 600 = 64.8, a 1.5 % correction per substep)
the hem sits at the skinned height (+0.001 m), the seated lap is 28.7 / 32.8 %, but the skin
inside rises 4.4×, the stretch to 24.67×, the mesh samples to 1 618 and the lying floor share
falls to 53.4 % (below the 57 % bar). Radius 0.50 m at any compliance tested is
inert; the 0.005–0.02 compliance values were inert too.
- **seated-skirt floor/grounded sit_floor / skin-compliance for the same yardstick** (all fail the drape floor bar or raise the skin
numbers; a pair is the seated lap 60–140 / 270–340, then the drape lap / floor): skin-radius
window 44–164 (min 0.10) → 5.47 / 1.90 %, drape 11.25 / 84.75 %; contact
passes 2 → 3.70 / 3.10 %, drape 12.28 / 83.33 % (stretch 4.94×); pelvis proxy at p95 →
4.89 / 5.19 %, drape 9.71 / 83.11 %; hips radius 0.13 m → 5.82 / 7.28 %, drape 10.50 / 80.46 %;
compliance 0 → 23.15 / 37.41 %, drape 38.94 / 51.06 %, skin 114 535; compliance 0 radius
0.20 → 19.82 / 33.52 %, drape 33.80 / 53.77 %, skin 218 815, stretch 21.22×; the grounded
sit_floor clip → 0.18 / 0.40 %, drape 11.42 / 84.71 %.

**What is not measured yet.** Body-only friction (`-vcBodyFriction`, the switch exists),
stickiness (`-vcClothStickiness` / `-vcClothStickDistance`, the switch exists), the friction
values between 0.8 and 1.5, and any combination of the two mechanisms (friction and leash are
each single-variable rows here). The switches are in the local rig and are documented in the
tool README.

## 6. Recommendation: a reusable character-garment architecture

Engine-independent, in the order the evidence ranks the gaps.

1. **A per-vertex garment behaviour map, authored rather than one global constant.** Every
garment vertex carries a region class and the parameters that go with it: *pinned* (waistband,
straps — attached to a bone-driven anchor, compliant enough that a collision can push it out of
a limb), *leashed* (hip and upper garment — animation-driven: a soft position spring around the
skinned position with an explicit slack radius and compliance), *free* (lower skirt and hem —
simulation only). The boundary between classes is a ramp of radius/compliance rather than a
step, so the free boundary is anchored by its neighbour the way a hybrid garment anchors its
floating region to the layer above it. *Evidence:* the rig runs one radius (0.50 m) and one
compliance (0.05) for 1,848 particles whose displacement spans 0–0.34 m.
2. **The leash radius is the garment's slack; the compliance is a spring, in the solver's own
units.** Derive the radius from the design ease (rest gap between garment and body plus the
allowed motion) instead of a round number; express the compliance after the solver's time
scaling (the compliance is divided by the substep squared — 0.05 became 6480 at 1/360 s, 0.015 % of a
correction). A radius larger than the displacement is an off switch; an unscaled compliance is
a zero. *Evidence:* radius 0.50 m inert for every particle (0.17–0.34 m), compliance
0.005–0.05 inert; radius 0.15 m with compliance 0.0005 acts (hem +0.001 m).
3. **Author the contact response; zero friction must not be the default.** Static and dynamic
friction belong to a collision material on the cloth and the body, set per surface pair
(cloth–body, cloth–floor) and combined explicitly. A neutral contact model with no material
is ice. *Evidence:* absent material → friction cone 0 → the seated lap 2.3–4.6 %, hem −0.174 m;
material 1.5 → lap 30.7–41.7 %, hem −0.003 m.
4. **Hold the cloth where it must stay with a positional sticking constraint, not with a global
coefficient.** A dynamic sticking constraint — a point held at a fixed offset in the target
surface's own frame and released past a tolerance, limited to an authored region — is the
mechanism for "the lap band stays until pulled away". Where only a force is available, an
adhesion with a short reach is the fallback. *Evidence:* global friction 1.5 holds the lap at
19× the skin penetration and 18.2× the stretch; static 1.5 / dynamic 0.6 at 37×; the hold needs
to be local and releasable.
5. **The collision geometry covers the joints and the seat, and the clip is validated before the
cloth is tuned.** Capsules that stop at joint centres leave the hip crease open; the pelvis and
torso need a collider (the 11 capsules cover 75 % of the rest body vertices); and a pose that
sinks into the floor (0.0296 m here) buries the thigh capsule (bottom −0.012 m) and corrupts the
lap-contact test (it counts a ±5.25 cm floor strip). A pose change that only grounds the clip
does not fix the drape (0.18 / 0.40 %), so it is a cleanliness fix, not a cloth fix.
6. **Measure per frame, and keep the reference shape as the yardstick.** Report the contact
share on the support surface, the floor share, the hem's lift against the skinned reference and
the edge stretch; reject a change that only lowers penetration. The hem lift is one number that
tells the two states apart (−0.174 m vs −0.003 m) and cannot be satisfied by floor contact.
7. **Design the garment against the poses it must hold, and tack it like a studio would.** A
skirt whose rest shape is designed standing is 0.19 m too long for a seated hip (hip joint
0.120 m, hem ring 0.627–0.664 m at rest); solve the rest shape (or the per-vertex offsets)
against the seated and lying poses, and author an explicit tack/attachment region for the
poses that need one (the reference studio workflow tacks shoulder and sides before recording;
a seated skirt needs its lap band or its side seams).

Taken together, the smallest set the evidence backs is: a per-region leash (radius ≈ design ease,
compliance in the 10⁻⁴ range), a real friction material, a pelvis/crease collider and a grounded
seated pose — each measured alone in this round has been insufficient or has traded the drape
for penetration and stretch, so they are a combination to measure together next, not a set of
alternatives.

## 7. Validation round: behaviour map, separated contact response and region sticking (2026-12-30)

Three small-scope experiments were run separately on the same `pose_puppet` clip
(`humanis-default`, the smoother pose_puppet clip data), one conceptual variable per row: **A** the
per-vertex garment behaviour map, **B** the separated static / dynamic / adhesive contact
response, and **C** a region-limited positional sticking constraint. No experiment combines with
another, no production default is changed (every new switch defaults off), and the committed
clip data, media, sequence reports and production cloth configuration are unchanged. The rows
and their reports are in the local sweep artifacts; the switches and report fields are in the
tool README.

### 7.1 Metrics and their definitions

Every row reports the following; the windows are the clip's two seated holds (frames 60–140 and
270–340) and the lying frames (152–259).

| metric | report field | definition |
| --- | --- | --- |
| lap contact retention time | `lapContactByFrame` | per frame, the fraction of free particles whose sphere is within 1 cm of either thigh capsule; the retention time is the number of frames from the hold's lap-contact peak to the first frame below 1 % of free particles (written `>N`, the frames still at or above 5 % after the peak, when it never falls below 1 % before the window ends). Baseline: peak 33.13 % @104 then 0.42 % @110 = 6 frames; second hold 26.41 % @304 then 0.61 % @308 = 4 frames. |
| hem height vs skinned reference | `hemMeanLiftByFrame` | mean over the 124 hem-ring particles (lowest 15 % of the rest skirt) of simulated y minus rigid skinned y; negative = below the skinned reference. Reported at frames 104 and 304 and as the first-hold mean. |
| cloth stretch | `clothMeshMaxEdgeStretchRatio` | maximum over the 3,520 fine skirt triangles' edges of (deformed edge length / rest edge length) at the worst frame of the clip, from the cloth-deformed rendered mesh vertices. **It is a geometric rest-length stretch ratio, not a constraint residual.** `clothMeshStretchEdgesOver2x` counts edges above 2× at that frame. Constraint residuals are reported separately in the diagnostics below. |
| floor contact ratio | `floorContactByFrame`, `drapeFloorContactFraction` | free particles whose sphere is within 1 cm of the floor plane as a fraction: seated-hold mean and lying-frame mean. |
| skin penetration | `bodyMeshSkinSurfaceInsideSamples`, `bodyMeshSkinSurfaceWorstDepthM`, `meshSurfaceOverlapFreeDeeperThan1cm` | 9 900 skirt-surface samples per frame inside the actual body mesh's skin layer (clip count and worst depth), and free skirt-surface samples deeper than 1 cm inside a body capsule. |
| sitting-to-standing transitions | transition windows 0–104 (sit down) and 327–384 (stand up) | mean lap / floor contact and hem lift over each window, and the frames / samples of free skirt surface inside the body mesh with the worst depth. Every run also rendered every 50th clip frame to the local sweep artifacts (no committed media). |
| active constraint ratio | `constraintDiagnostics.<group>.activeConstraintRatio` / `activeParticleRatio` | constraint instances (or particle-frame samples with an incident constraint) whose violation exceeds 1e-4 m over all instances / particle-frame samples. |
| maximum / mean constraint error | `.maxErrorM` / `.meanErrorM` | violation in metres beyond the constraint's allowed band: skin `max(0, |p − skinned| − radius)`; pin `|p − target|`; distance `|(d − rest) beyond the compression slack|`; bend `|bend − restBend| beyond maxBending`. |
| constraint correction magnitude | `.correctionMean` / `.correctionMax` | the per-particle position correction in metres the frame's solver multiplier represents: `|λ|` for the skin constraint, `|λ| × inverse mass` for the mass-weighted groups (pin, sticking, distance, bend; the cloth particles all carry inverse mass 1e4). It is a multiplier amplitude, not a distance moved: an overshooting constraint can read above its frame's error. |
| constraint conflict | `.conflictRatio` | fraction of particle-frame samples in which the group is active on a particle whose sphere overlaps a body capsule (the constraint is working against the collision projection). |

### 7.2 Experiment A — the garment behaviour map

The map classifies every particle by its rest-height fraction `h = (rest y − hem min y) /
(free max y − hem min y)` over the rest range 0.627–0.878 m: the pinned region is the 212-particle
waistband ring plus a soft-pin band above h = 0.82 (146 particles, compliance 2.0–138.5 in the
ramp); the leashed hip / upper-thigh region has weight 1 above h = 0.62 and ramps to 0 at
h = 0.42 (smoothstep); below h = 0.42 is the free lower skirt / hem. Counts: 810 leashed, 391
on the ramp, 647 free, mean weight 0.548. The weight semantics are per constraint: **skin**
radius `lerp(0.50, 0.15 m, w)` and compliance geometric blend `0.05 → 0.0005` (the waistband ring
carries weight 0 because the pin holds it); **pin** ring compliance 2.0 and soft-pin compliance
`2.0 / weight²`; **distance** compression slack `(1 − mean edge weight) × rest length`
(0–0.0255 m; stretch compliance stays 0); **bend** compliance `0.05 → 0.005` and max bending
`0.08 → 0.02` (written to the solver's merged distance and bending batches after the first step
because the solver's merge re-creates those groups from the actor-wide properties). The `step`
row uses the same weights and values with a hard boundary (thresholds at h = 0.52 and 0.91).

| row | seated lap / floor 60–140 | seated lap / floor 270–340 | retention hold1 / hold2 | hem @104 / @304 | stretch / >2× | skin inside / worst | mesh > 1 cm | drape lap / floor | solve ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline | 4.62 / 89.10 % | 2.29 / 90.28 % | 6 / 4 frames | −0.174 / −0.174 m | 13.58× / 95 | 24 103 / 0.0510 m | 0 | 9.73 / 84.56 % | 48.6 |
| behaviour map, ramp | 15.59 / 78.00 % | 15.97 / 77.98 % | >37 / >37 frames | −0.174 / −0.174 m | 22.19× / 279 | 18 204 / 0.0555 m | 38 | 17.55 / 77.88 % | 51.8 |
| behaviour map, step | 30.77 / 44.03 % | 41.58 / 49.99 % | >37 / >37 frames | −0.034 / −0.072 m | 17.71× / 138 | 91 247 / 0.0581 m | 727 | 41.08 / 47.67 % | 51.4 |

The retention detail: the ramp row's peaks are 35.76 % @104 and 42.79 % @304, never below
9.84 % / 7.95 % after the peak and at or above 5 % on all 37 frames to the window end; the step
row peaks at 77.20 % @104 and 70.11 % @304 with 31.72 % / 28.36 % minimum after the peak. The
baseline's minimum after the peak is 0.18 % / 0.00 %.

Diagnostics (active particle share, max error, correction): baseline skin 0.65 % / 0.179 m /
~0, distance 4.54 % / 0.158 m / 0.36 mm; map-ramp skin 14.15 % / 0.414 m / 0.12 mm, distance
40.63 % / 0.284 m / 2.24 mm, bend 0.04 %; map-step skin 16.79 % / 0.310 m, distance 46.09 % /
0.190 m, conflict 0.49 % (distance) and 0.17 % (skin).

Reading:

- **The map holds the seat lap for the whole seated hold — the first mechanism that does.** The
  ramp row lifts the seated lap contact from 4.62 / 2.29 % to 15.59 / 15.97 % and never falls
  below 9.8 % after the peak (baseline 0.2 %), with the hem still at its skinned-relative floor
  position (−0.174 m) because the free lower skirt stays free: the upper, leashed band is what
  stays on the thighs while the hem still lies on the floor.
- **The ramp row improves the skin numbers** (18 204 against 24 103 baseline, worst 0.0555 vs
  0.0510 m) and keeps the lying drape floor bar (77.88 % against 57 %), but it fails the stretch
  bar (22.19× against 20×; 279 edges > 2× against 95), adds 38 free mesh samples deeper than
  1 cm, and its drape lap is 17.55 % against the 35 % bar. Solve time 51.8 ms (50 ms bar).
- **The boundary ramp matters.** With the same weights and values but a hard boundary, the
  step row holds more (30.77 / 41.58 %, peaks 77 / 70 %, minimum after peak > 28 %) and keeps
  stretch under the bar (17.71×), but it costs 5× the skin samples (91 247), 19× the deep mesh
  samples (727 against 38), raises conflict to 0.17–0.49 %, and falls below the lying drape
  floor bar (47.67 % against 57 %). The continuous ramp spreads the transition so the free
  region is not dragged by a hard boundary.
- **The map is visible in the diagnostics.** Skin active particle share goes 0.65 % → 14.15 %
  (ramp) / 16.79 % (step), distance 4.54 % → 40.6 / 46.1 %, while bending stays near inert
  (0.04 %): the bend constraint's maxBending (0.08 m baseline, 0.02 m leashed) is still larger
  than almost every bend deviation of the fine mesh, which is why the bend weights barely act in
  either mode (section 7.5).

### 7.3 Experiment B — static friction, dynamic friction and adhesion are three different roles

The cloth-friction and leash switches separate the slopes (`-vcClothStaticFriction` / `-vcClothDynamicFriction`),
the adhesion (`-vcClothStickiness` / `-vcClothStickDistance`), the body capsules
(`-vcBodyFriction`) and this round adds the floor and prop obstacles alone
(`-vcObstacleFriction`). One variable per row; the cloth-friction and leash `-vcClothFriction 1.50` row is quoted
for comparison.

| row | seated lap / floor 60–140 | seated lap / floor 270–340 | retention hold1 / hold2 | hem @104 / @304 | stretch / >2× | skin inside / worst | mesh > 1 cm | drape lap / floor | solve ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline | 4.62 / 89.10 % | 2.29 / 90.28 % | 6 / 4 frames | −0.174 / −0.174 m | 13.58× / 95 | 24 103 / 0.0510 m | 0 | 9.73 / 84.56 % | 48.6 |
| cloth-friction and leash `-vcClothFriction 1.50` (quoted) | 30.69 / 0.86 % | 41.70 / 26.40 % | >69 / >19 frames | −0.003 / −0.020 m | 18.20× / 214 | 468 379 / 0.0756 m | 314 | 39.71 / 23.17 % | 46.5 |
| dynamic-only (static 0, dynamic 1.5) | 30.69 / 0.86 % | 41.70 / 26.40 % | >69 / >19 frames | −0.003 / −0.020 m | 18.20× / 214 | 468 379 / 0.0756 m | 314 | 39.71 / 23.17 % | 49.8 |
| static-only (static 1.5, dynamic 0) | 43.62 / 29.90 % | 49.99 / 37.74 % | >38 / >36 frames | −0.033 / −0.062 m | 50.23× / 242 | 118 369 / 0.0757 m | 11 989 | 45.24 / 42.03 % | 51.2 |
| stickiness 1.0, distance 0.02 m | 0.02 / 0.51 % | 0.32 / 2.22 % | 1 / 1 frames | −0.209 / −0.221 m | 124.36× / 5 174 | 257 635 / 0.0358 m | 332 469 | 0.01 / 5.21 % | 65.6 |
| body-only friction 1.5 | 30.70 / 0.83 % | 42.14 / 26.06 % | >69 / >36 frames | −0.003 / −0.019 m | 18.20× / 214 | 474 698 / 0.0756 m | 314 | 40.48 / 23.21 % | 49.5 |
| obstacle-only friction 1.5 | 4.20 / 89.42 % | 3.80 / 90.41 % | 31 / 21 frames | −0.177 / −0.176 m | 13.58× / 95 | 16 592 / 0.0510 m | 6 | 7.72 / 84.19 % | 49.5 |

All three contact materials use the same value for static and dynamic friction except the
separated rows (the cloth-friction and leash static 1.5 / dynamic 0.6 row is quoted in section 5: 45.11 / 51.56 %
seated lap, 37.16× stretch, 12 945 mesh samples).

Reading:

- **The cloth-friction and leash friction-1.50 row was pure dynamic friction.** The dynamic-only row reproduces
  it to the printed digits (30.69 / 0.86 %, 41.70 / 26.40 %, 468 379 skin, 18.20×, 314 mesh).
  With static equal to dynamic the static cone equals the dynamic cone, so the row never used
  static grip; with static 0 the result is the same pure dynamic cone. Its cost is the one
  already recorded: 19× the skin samples, stretch 18.20×, 314 mesh samples deeper than 1 cm and
  the lying floor share at 23.2 % (the skirt stays on the legs when the character lies down).
- **Static friction is a stronger grip with a heavier cliff.** Static-only 1.5 holds 43.62 /
  49.99 % for the whole hold (minimum after peak 42.9 % / 43.2 %), but it needs 50.23× stretch
  (>2× on 242 edges), 11 989 free mesh samples deeper than 1 cm, 118 369 skin samples and its
  distance constraint error reaches 0.597 m (conflict 0.27 %). Static grip without kinetic
  friction lets the cloth lock against colliders and stretch against them.
- **The hold is a cloth–body contact, not cloth–floor.** Body-only friction 1.5 reproduces the
  full friction-1.50 row within half a percentage point (30.70 / 42.14 %, 474 698 skin, 18.20×,
  lying floor 23.21 %), while obstacle-only friction 1.5 leaves the skirt on the floor (4.20 /
  3.80 %, drape floor 84.19 %, stretch at baseline 13.58×, skin 16 592) and only slows the fall
  (retention 31 / 21 frames against 6 / 4). Floor friction is a drag, not a hold.
- **Adhesion at stickiness 1.0 over 2 cm is unusable alone.** The stickiness row collapses the
  drape: lap 0.02 / 0.32 %, floor 0.5 / 2.2 %, stretch 124.36× (5 174 edges > 2×), 332 469 mesh
  samples deeper than 1 cm, skin 257 635, solve 65.6 ms. Obi's stickiness is an adhesion force
  with no memory of the contact's frame; it glued the skirt onto the body instead of holding a
  lap band. It is not the positional sticking constraint of section 7.4 and is not a candidate at
  these values.
- **Stretch definition check.** The `stretch` column is the geometric rest-length ratio of the
  fine edges (section 7.1), not a constraint residual: the 18.20× / 50.23× numbers are real
  stretched edges of the rendered mesh. The distance residual is reported separately
  (dynamic-only 17.3 % of constraints active, max 0.200 m, mean 0.26 mm; static-only max
  0.597 m, mean 1.47 mm; baseline 4.5 % active, max 0.158 m, mean 0.06 mm). The two numbers are
  not the same quantity and only the ratio speaks to what the mesh surface looks like.

### 7.4 Experiment C — region-limited sticking

The sticking constraint (`-vcRegionSticking on`) is a positional pin limited to the top-facing
thigh and knee-collar regions of the limb capsules: a free particle with collision clearance
≤ 1 cm, axial parameter 0.05–0.95 on an upper-leg capsule (0.00–0.25 on a lower-leg knee
collar) and a radial up component ≥ 0.2 gets a pin whose offset is recorded in that capsule
collider's local frame; the pin compliance is 0.001 (129.6 after the solver's 1/dt² scaling).
It is released when the particle is pulled more than 0.05 m from its recorded target, or when
the limb rotates so the held point leaves the top-facing region / axial band, or (with
`-vcStickMaxFrames`) by age.

A first pass without the top-face release rule recorded the need for it: 3 920 activations,
3 428 error releases, max 714 active, mean hold 54.5 and max hold 316 frames — held particles
survived the whole clip and carried the skirt into the stand-up (seated lap 38.26 / 42.78 %,
stretch 24.20×, skin 105 456, mesh 15 210, stand-up free penetration 36 679 samples, solve
53.8 ms). The committed implementation adds the region-exit release; the table gives that row
and a tighter-release row (`-vcStickRelease 0.02`).

| row | seated lap / floor 60–140 | seated lap / floor 270–340 | retention hold1 / hold2 | hem @104 / @304 | stretch / >2× | skin inside / worst | mesh > 1 cm | drape lap / floor | solve ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline | 4.62 / 89.10 % | 2.29 / 90.28 % | 6 / 4 frames | −0.174 / −0.174 m | 13.58× / 95 | 24 103 / 0.0510 m | 0 | 9.73 / 84.56 % | 48.6 |
| region sticking on, release 0.05 m | 32.22 / 14.50 % | 40.31 / 18.35 % | >37 / >37 frames | −0.030 / −0.023 m | 20.35× / 225 | 58 239 / 0.0739 m | 3 060 | 45.57 / 31.02 % | 52.3 |
| region sticking on, release 0.02 m | 3.53 / 88.91 % | 1.72 / 90.32 % | 7 / 3 frames | −0.174 / −0.174 m | 23.19× / 88 | 25 121 / 0.0694 m | 9 | 12.54 / 84.64 % | 49.0 |

Sticking counters: release-0.05 row: 5 307 activations, 1 217 error + 4 090 region releases, max
652 active, mean hold 27.7 frames, max hold 269 frames, sticking group active on 18.12 % of
particle-frame samples (87.60 % of its evaluations), max error 0.197 m, conflict 0.34 %;
release-0.02 row: 2 160 activations, 1 857 error + 303 region releases, mean hold 5.9 frames,
max hold 27 frames, 1.60 % active particle share.

Reading:

- **The positional constraint works: it holds the lap for the whole hold.** Peaks 64.79 % @104
  and 68.64 % @304, minimum after peak 37.29 % / 27.75 %, seated means 32.22 / 40.31 % against
  4.62 / 2.29 baseline. It is the strongest hold of the three experiments that is not a friction
  coefficient or an adhesion force.
- **The costs:** stretch 20.35× against the 20× bar (1.7 % over), 3 060 free mesh samples deeper
  than 1 cm, skin 58 239 (2.4× baseline, worst 0.0739 m), lying drape floor 31.02 % against the
  57 % bar, solve mean 52.3 ms against the 50 ms bar, and the stand-up transition body
  penetration 4 476 samples against 4 149 baseline (sit-down 24 368 against 9 458). It is not a
  standalone solution.
- **The release rule is the lever.** Dropping the top-face release let held points survive up
  to 316 frames and degraded stretch (24.20×), skin (105 456), mesh (15 210) and the stand-up
  transition (36 679 samples). Tightening the distance release to 0.02 m reverses it too far:
  1 857 of 2 160 activations release by error, mean hold 5.9 frames, and the lap is lost
  (3.53 / 1.72 %, retention 7 / 3 frames). There is a working window between the two; the
  pose-exit rule is the right kind of release, and the distance tolerance needs a value between
  0.02 and 0.05 m (or a smaller tolerance combined with a per-pose hold cap).

### 7.5 What the constraint diagnostics show

Baseline: skin active on 0.65 % of particle-frames (max 0.179 m, correction ~0; the 0.50 m radius
leaves the constraint inert), pin active on 100 % of constraints (mean error 0.066 m,
correction mean 2.5 mm per evaluation; the soft pin always carries a small error), distance
active on 4.54 % of constraints (max 0.158 m, mean 0.06 mm) and **bend active on 0.00 % — the
bending constraint is enabled but never active, because its maxBending (0.08 m) is larger than
every bend deviation of the fine mesh**. Map-ramp makes skin (14.15 %) and distance (40.63 %)
really act and lifts bend to 0.04 %; map-step adds conflict (0.17 % skin, 0.49 % distance);
static-only raises the distance conflict to 0.27 %; stickiness 1.0 raises skin active to 34.6 %
and distance conflict to 8.73 %; region sticking (release 0.05) has 0.53 % distance conflict and
0.34 % sticking conflict. The diagnostics turn "the constraint is configured but contributes
nothing" into a measured 0 before any tuning starts, and the constraint conflict share exposes
when a group is active against the collision projection.

### 7.6 Recommendation and the reusable garment physics profile

1. **The behaviour map is the right direction; its values are not settled.** The per-vertex,
   per-constraint map with a continuous boundary ramp is the first mechanism that keeps the
   seat lap for the whole hold without the friction blow-up (lap 15.59 / 15.97 % against
   4.62 / 2.29 baseline, whole-hold retention, skin below baseline, lying floor above the bar).
   It still misses the stretch bar (22.19× against 20×), the drape lap bar (17.55 % against
   35 %) and adds 38 deep mesh samples. Next single-variable step: tune the leash radius /
   compliance and the ramp band (the step ablation shows the boundary shape is a real lever but
   a hard boundary is not acceptable), and treat the bend/distance coupling (bend is still
   inert at 0.02 m maxBending) as its own measurement.
2. **Do not ship a global friction coefficient or adhesion.** Dynamic 1.5, static 1.5 and
   stickiness 1.0 each hold more but fail the guard set worse (stretch 18–124×, skin up to
   468 379–257 635, mesh up to 332 469, lying floor 5–23 %). Friction is a cloth–body contact
   response and the roles (static, dynamic, adhesion) are not interchangeable; adhesion force is
   not a positional sticking constraint.
3. **Region-limited sticking is validated as a mechanism, not as a setting.** It holds the lap
   for the whole hold (32–40 %) and its pose-exit release is necessary; it has to be tuned on
   the release tolerance and the held region before it is a candidate, and it should not be
   combined with the map until each passes alone.
4. **Record the diagnostics with every profile.** Active constraint ratio, max / mean constraint
   error, correction magnitude and constraint conflict per group, with the stretch definition
   (rest-length ratio, not a residual) stated next to them.

**Reusable structure.** The engine-independent form the evidence supports (one instance per
garment; the character's collider profile stays a separate asset):

```
GarmentPhysicsProfile
├── Regions Waistband | Hip | UpperThigh | Hem
│ per-vertex region label + boundary ramp weight w(v) in [0, 1]
├── ConstraintProfiles Pin | Skin | Distance | Bend
│ each with its own weight semantic:
│ Pin attachment compliance (strong at the waistband, soft below)
│ Skin leash slack radius (design ease) + spring compliance
│ Distance rest-length hold: stretch compliance + compression slack
│ Bend fold stiffness: compliance + allowed bend deviation
├── ContactProfiles SkinMaterial | ClothingMaterial | EnvironmentMaterial
│ static friction, dynamic friction, adhesion per surface pair
│ (body, garment, floor/props) with an explicit combine rule
└── ValidationProfile Drape | ContactRetention | Penetration | Performance
                        plus ConstraintDiagnostics per constraint group
```

`CharacterColliderProfile` (the capsules, joint proxies and boxes of one character) is a separate
asset from `GarmentPhysicsProfile`: the same garment profile applies across VRM models once
each model carries its own collider profile, and the region bands adapt to the garment: a long
skirt raises the Hem freedom (lower leash band, larger free region); a short skirt emphasises
the Hip / UpperThigh interaction; a coat sets shoulder and sleeve attachments; a cape pins the
shoulders and leaves the rest free. Mapping to this rig's controls and report fields: Regions ←
the rest-height fraction and `-vcBehaviourMap`; ConstraintProfiles ← the `Behaviour*` constants
and `behaviour*` report ranges; ContactProfiles ← `-vcClothFriction`, `-vcClothStaticFriction`,
`-vcClothDynamicFriction`, `-vcClothStickiness`, `-vcClothStickDistance`, `-vcBodyFriction`,
`-vcObstacleFriction`; ValidationProfile ← `lapContactByFrame`, `floorContactByFrame`,
`hemMeanLiftByFrame`, `clothMeshMaxEdgeStretchRatio`, `bodyMeshSkinSurfaceInsideSamples`,
`solveMeanMsPerFrame` and `constraintDiagnostics`. The region-limited sticking constraint of
section 7.4 is a separate per-constraint option (`-vcRegionSticking`) that reads the same
Regions/ConstraintProfiles split; it is not part of the base profile yet.

### 7.7 Single-variable tuning of the behaviour map, bend scaling and sticking release (2026-12-30)

Following section 7.6, ten single-variable override switches (all defaulting to `NaN`, leaving the
rig's compiled-in values and `c0e0c9c` behaviour untouched when unset) were added to
`tools/unity-visual-check` (`-vcMaxBending`, `-vcBendCompliance`, `-vcBehaviourLeashRadius`,
`-vcBehaviourLeashCompliance`, `-vcBehaviourLeashBottom`, `-vcBehaviourLeashTop`,
`-vcBehaviourPinBottom`, `-vcBehaviourDistanceMinSlack`, `-vcBehaviourMaxBending`,
`-vcBehaviourBendCompliance`) and swept one parameter at a time on `pose_puppet` (385 frames,
`humanis-default`, `-vcEvery 50`, `-vcSkirtCloth obi -vcSpringBones on -vcSpringGravity 0.3
-job-worker-count 1 -vcDirection 0.80,0.10,0.60 -vcDistance 5.6 -vcFollow xz`).

**Why bend was inert — geometric sagitta bound of Obi 7.2 on the 4× subdivided skirt.** In Obi 7.2
(`BurstBendConstraintsBatch`), the bending constraint measures the centroid displacement
`bend = |p3 − (p1 + p2 + p3) / 3| = (2/3) |p3 − (p1 + p2) / 2|` against `restBend + maxBending`. On
the order-4 subdivided skirt (rest edges `L` in `0.0106..0.026 m`, ~`0.018 m` typical), even a 180°
fold of an unstretched triangle pair is geometrically bounded by `(2/3) L <= 0.0173 m` (`0.0120 m`
typical, `0.0071 m` at the shortest edge). Both the baseline `MaxBending = 0.08 m` (`0.00 %` active)
and the section 7.2 leashed `BehaviourLeashMaxBending = 0.02 m` (`0.04 %` active) therefore exceed
the 180°-fold bound of unstretched fine triangles. Scaling `maxBending` down into the millimetre
range wakes the constraint immediately: `-vcMaxBending 0.004` alone (behaviour map off) activates
bend on `7.39 %` of particle-frames (`1.02 %` of constraint evaluations), extends seated lap
retention from `6 / 4` to `32 / 23` frames and reduces skin-layer inside samples from `24 103` to
`22 591` (at `1` free mesh sample > 1 cm); `-vcBehaviourMap ramp -vcBehaviourMaxBending 0.002`
activates bend on `22.00 %` of particle-frames (`4.83 %` of evaluations) and cuts the ramp map's max
edge stretch from `22.19×` (`279` edges > 2×) to `17.90×` (`129` edges > 2×).

**Behaviour-map and bend single-variable sweep:**

| row (one variable changed from `ramp` control, or map off) | seated lap / floor 60–140 | seated lap / floor 270–340 | retention hold1 / hold2 | hem @104 / @304 | stretch / >2× | skin inside / worst | free > 1 cm (all > 1 cm) | drape lap / floor | solve ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| baseline (map off) | 4.62 / 89.10 % | 2.29 / 90.28 % | 6 / 4 frames | −0.174 / −0.174 m | 13.58× / 95 | 24 103 / 0.0510 m | 0 (4) | 9.73 / 84.56 % | 48.6 |
| map off, `-vcMaxBending 0.004` | 5.47 / 89.03 % | 2.65 / 90.28 % | 32 / 23 frames | −0.175 / −0.174 m | 13.78× / 99 | 22 591 / 0.0524 m | 1 (7) | 11.97 / 84.59 % | 51.5 |
| `ramp` control (`[0.42,0.62]`, `r=0.15`, `c=0.0005`, `pin=0.82`, `slack=0`, `bend=0.02`) | 15.59 / 78.00 % | 15.97 / 77.98 % | >37 / >37 frames | −0.174 / −0.174 m | 22.19× / 279 | 18 204 / 0.0555 m | 38 (193) | 17.55 / 77.88 % | 51.8 |
| `ramp`, `-vcBehaviourLeashCompliance 0.002` (quiet repeat) | 12.34 / 79.90 % | 13.70 / 80.29 % | >37 / >25 frames | −0.239 / −0.239 m | 18.72× / 78 | 17 898 / 0.0526 m | 0 (11) | 19.07 / 77.01 % | 48.6 |
| `ramp`, `-vcBehaviourLeashRadius 0.08` | 22.53 / 37.79 % | 34.93 / 47.46 % | >34 / >37 frames | +0.045 / −0.058 m | 26.44× / 108 | 160 966 / 0.0658 m | 371 | 29.71 / 54.25 % | 52.3 |
| `ramp`, `-vcBehaviourLeashRadius 0.22` | 10.03 / 81.58 % | 10.09 / 82.23 % | >37 / >26 frames | −0.205 / −0.205 m | 18.60× / 140 | 23 249 / 0.0446 m | 2 (16) | 14.10 / 80.02 % | 52.7 |
| `ramp`, band `[0.22, 0.48]` (`1 103` leashed / `516` ramp / `229` free) | 30.95 / 42.56 % | 40.64 / 49.07 % | >37 / >37 frames | −0.039 / −0.049 m | 18.10× / 116 | 90 152 / 0.0556 m | 1 106 | 41.64 / 46.43 % | 53.0 |
| `ramp`, band `[0.28, 0.52]` (`1 021` leashed / `473` ramp / `354` free, quiet) | 30.87 / 43.54 % | 41.54 / 49.85 % | >37 / >40 frames | −0.039 / −0.050 m | 18.10× / 116 | 90 832 / 0.0552 m | 1 120 | 40.84 / 46.92 % | 49.0 |
| `ramp`, `-vcBehaviourPinBottom 1.0` (`0` soft pins) | 15.36 / 77.41 % | 16.76 / 77.71 % | >37 / >37 frames | −0.196 / −0.196 m | 18.26× / 198 | 19 748 / 0.0545 m | 38 | 17.09 / 76.83 % | 52.9 |
| `ramp`, `-vcBehaviourDistanceMinSlack 1.0` (baseline slack everywhere) | 20.64 / 77.87 % | 16.69 / 77.96 % | >37 / >37 frames | −0.194 / −0.194 m | 24.35× / 338 | 24 871 / 0.0557 m | 46 | 18.83 / 77.85 % | 57.7 |
| `ramp`, `-vcBehaviourMaxBending 0.002` | 15.20 / 77.63 % | 16.17 / 77.93 % | >38 / >37 frames | −0.174 / −0.174 m | 17.90× / 129 | 18 937 / 0.0559 m | 40 (192) | 16.31 / 77.87 % | 55.3 |

**Region-sticking release-tolerance sweep (`-vcRegionSticking on`, map off):**

| `-vcStickRelease` | activations (`error` + `region` releases) | max active / mean hold | seated lap / floor 60–140 | seated lap / floor 270–340 | retention hold1 / hold2 | stretch / >2× | skin inside / worst | free > 1 cm (all > 1 cm) | drape lap / floor | solve ms |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| `0.020 m` (§7.4) | 2 160 (1 857 + 303) | — / 5.9 f | 3.53 / 88.91 % | 1.72 / 90.32 % | 7 / 3 frames | 23.19× / 88 | 25 121 / 0.0694 m | 9 | 12.54 / 84.64 % | 49.0 |
| `0.030 m` | 6 081 (2 622 + 3 459) | 647 / 22.1 f | 33.28 / 14.80 % | 38.38 / 20.96 % | >37 / >37 frames | 19.37× / 353 | 41 365 / 0.0749 m | 1 066 (2 031) | 48.85 / 32.04 % | 54.4 |
| `0.035 m` | 2 889 (692 + 2 197) | 650 / 18.8 f | 10.09 / 35.30 % | 13.68 / 34.81 % | >37 / >31 frames | 19.63× / 430 | 21 481 / 0.0758 m | 462 (960) | 17.50 / 43.26 % | 50.8 |
| `0.040 m` | 6 117 (1 699 + 4 418) | 652 / 24.2 f | 38.15 / 10.79 % | 44.24 / 11.63 % | >37 / >37 frames | 22.18× / 508 | 41 841 / 0.0758 m | 2 097 (4 659) | 53.73 / 22.61 % | 54.2 |
| `0.050 m` (§7.4) | 5 307 (1 217 + 4 090) | 652 / 27.7 f | 32.22 / 14.50 % | 40.31 / 18.35 % | >37 / >37 frames | 20.35× / 225 | 58 239 / 0.0739 m | 3 060 | 45.57 / 31.02 % | 52.3 |

*(Parallel sweep cells ran 3-at-a-time on the host; `-vcBehaviourLeashCompliance 0.002` read `56.3 ms`
under 3-way load and `48.6 ms` on the quiet-host repeat with bit-identical simulation fields, matching
the `48.6 ms` quiet baseline.)*

Reading:

1. **Four independent single-variable edits bring the ramp map's stretch under the `20×` critical
   bar**, identifying the sources of the `22.19×` spike in section 7.2: softening the leash
   compliance `0.0005 → 0.002` (`18.72×`, `78` edges > 2× — fewer than baseline's `95`), widening
   the leash radius `0.15 → 0.22 m` (`18.60×`, skin worst depth improved `0.0510 → 0.0446 m`),
   dropping the 146 upper-hip soft pins via `-vcBehaviourPinBottom 1.0` (`18.26×`), and activating
   fine-mesh bending via `-vcBehaviourMaxBending 0.002` (`17.90×`, `129` edges > 2×). Conversely,
   restoring full compression slack in the leashed band (`-vcBehaviourDistanceMinSlack 1.0`)
   **raises** stretch to `24.35×` (`338` edges > 2×): holding zero compression slack on the upper
   band prevents buckling rather than causing the stretch.
2. **`-vcBehaviourMap ramp -vcBehaviourLeashCompliance 0.002` is the cleanest overall candidate.**
   It retains whole-hold seated lap contact (`12.34 / 13.70 %`, peaks `38.88 % @ 104` and
   `44.62 % @ 304`, never falling below `1 %`, minima after peak `6.78 % / 2.14 %`), clears the
   `20×` stretch bar (`18.72×`), eliminates all `38` free capsule-surface overlaps deeper than 1 cm
   (`0` free > 1 cm, `0.00 %` constraint conflict across all five groups), reduces skin-layer inside
   samples by `25.7 %` (`24 103 → 17 898`), keeps lying drape floor at `77.01 %` (≥ `57 %`), and
   solves in `48.6 ms` on a quiet host (≤ `50 ms`). It is **not adopted into production defaults**
   because three ratified guards in [acceptance-guard-tiers.md](acceptance-guard-tiers.md) remain
   unmet: lying `drapeLap` `19.07 % < 35 %` (Tier-3 absolute bar, though above the `9.73 %`
   385-frame baseline), total proxy samples > 1 cm `4 → 11` (+7 pinned waistband samples, Tier-2),
   and `skinWorst` `0.0510 → 0.0526 m` (+1.6 mm > 1 mm, Tier-2).
3. **Why no single ramp band simultaneously satisfies `drapeLap >= 35 %` and `drapeFloor >= 57 %` on
   the 385-frame `pose_puppet` clip.** Lowering the ramp band to `[0.22, 0.48]` or `[0.28, 0.52]`
   clears the `35 %` lap bar (`41.64 %` and `40.84 %`) and the `20×` stretch bar (`18.10×`), but
   lying `drapeFloor` drops to `46.43 %` and `46.92 %`: on the 385-frame lying pose, `drapeLap +
   drapeFloor = 87.76 %`, because `12.24 %` of free particles form the vertical bridge suspended
   between the elevated thigh tops and the floor plane (outside the 1 cm contact band of both). Any
   partition of `87.76 %` between lap and floor cannot simultaneously reach `35 % + 57 % = 92.00 %`.
4. **Region-limited sticking (`0.030–0.040 m`) confirms a working stretch window below `20×`
   (`19.37×` at `0.030 m`, `19.63×` at `0.035 m` with `21 481` skin samples, below baseline),**
   with a sharp bifurcation around `0.035 m` where error releases drop (`2 622 → 692`) while
   top-face region releases still shed the hold before lying (`drapeFloor` `32.04 % → 43.26 %`),
   yet every setting adds `462–2 097` free capsule samples > 1 cm (and `3` arm sweep crossings at
   `0.035 m`) and misses the `57 %` lying floor bar. All ten new switches therefore remain
   default-off in the harness.
