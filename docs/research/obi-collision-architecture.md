# Obi 7.2 collision architecture: study and code verification

Research note for the local Obi 7.2 skirt cloth (paid package, not distributed with this
repository). It answers what the collision model actually is, what the validation rig uses
today, how the collision, depenetration and pin paths behave in the installed 7.2 source, and
which experiments are worth running next. It changes no production code.

**Sources.** The public Obi manual is the 7.1 edition (Collisions, ObiSolver, Surface
collisions, Scripting collisions, Convergence, Attachments); the installed package is 7.2. Every
API and behaviour claim below was checked against the installed source under
`tools/unity-visual-check/Assets/Obi/` (paths and line numbers are approximate to that copy;
`Assets/Obi` is git-ignored). Numbers marked *measured* come from the validation record in
[`docs/validation/unity-visual.md`](../validation/unity-visual.md) and the committed
`sequence-report.json` files. Where the 7.2 source differs from the 7.1 manual it is called out
in section 1.7.

Papers for context: Müller et al., *Position Based Dynamics* (2007); Macklin et al., *XPBD*
(2016); ElBadrawy, Hemayed and Fayek, *Rapid collision detection for deformable objects using
inclusion-fields applied to cloth simulation* (2012); Fuhrmann, Sobotka and Groß, *Distance
fields for rapid collision detection in physically based modeling* (2003). Obi is a
position-based solver with compliance parameters, so PBD and XPBD are the right mental model,
but none of these papers' formulas are claimed to be Obi's exact implementation, and Obi does
not implement inclusion fields.

## 1. The collision model Obi 7.2 offers

### 1.1 Pipeline

Obi splits every solver step into three phases (manual, *Collisions* → *How it works*):

1. **Broadphase.** Every simplex (particle, edge or triangle) gets an axis-aligned bounding box
   that is expanded by its particle radius, the collision margin (`collisionMargin`, default
   0.02 m) and a fraction of its predicted motion (`particleCCD`, default 0); the boxes are
   inserted into a multilevel grid. Colliders live in a second grid; their boxes are expanded
   by rigidbody velocity and the collision material's stick distance (in the Burst backend the
   rigidbody sweep is unconditional; `colliderCCD`, default 1, reaches only the Compute
   shaders). A grid-cell overlap and a category/mask filter test produce candidate pairs
   (`Scripts/Common/Backends/Burst/Solver/BoundsReductionJob.cs`, `CalculateSimplexBoundsJob`,
   lines 32–58; `Scripts/Common/Backends/Burst/Collisions/BurstColliderWorld.cs`,
   `GenerateContactsJob`, lines 280–377; `Scripts/Common/Backends/Burst/DataStructures/ParticleGrid.cs`,
   lines 369–417).
2. **Narrowphase.** For each pair, a contact point and normal are computed against a collider
   distance function. For a 0-simplex (a particle) this is one evaluation of the analytic
   capsule/box/sphere function (`Scripts/Common/Backends/Burst/Collisions/BurstCapsule.cs`,
   `Evaluate`, lines 14–38; the capsule radius used is `radius + shape.contactOffset`, i.e.
   `ObiCollider.Thickness`). For a 1-simplex (edge) it is a golden-ratio search and for a
   2-simplex (triangle) a Frank–Wolfe convex optimisation bounded by
   `surfaceCollisionIterations` (default 8) and stopped at `surfaceCollisionTolerance`
   (default 0.005) (`Scripts/Common/Backends/Burst/Collisions/BurstLocalOptimization.cs`,
   lines 56–141). Contacts are stored as a solver-space point on the collider, a barycentric
   point on the simplex, a normal and a distance; the contact is speculative and may have
   positive distance (`Oni.Contact`, `Scripts/Oni.cs`, lines 233–251; `BurstContact`,
   `Scripts/Common/Backends/Burst/DataStructures/Queries/BurstContact.cs`, lines 6–28).
3. **Projection.** Position corrections are computed into per-particle deltas and applied by
   the constraint solver (below). A simplex contact distributes its correction over the
   simplex's particles with the barycentric coordinates (`BurstColliderCollisionConstraintsBatch.cs`,
   lines 296–301, using `BurstMath.BaryScale(contact.pointA)`).

**Contacts are generated once per solver step, not per substep** (manual, *Surface collisions*
and the validation note's contact-pass discussion; source:
`Scripts/Common/Solver/ObiSolver.cs`, lines 1762–1789 — `UpdateBounds` then `CollisionDetection`
once, then the substeps; `BurstSolverImpl.Substep`, line 710). Inside each substep
`UpdateContactsJob` refreshes each contact's distance and tangent from the previous position
(`BurstColliderCollisionConstraintsBatch.cs`, lines 143–203, distance at line 183) and the
collision constraint group is projected according to its iteration schedule. This is why the
rig's `-vcClothContactPasses 2` (two half-steps with fresh contact generation) fixes the
fast-falling hem where one pass leaves it below the floor for a frame.

### 1.2 Solver and constraint groups

* `substeps` (default **4**, `Scripts/Common/Solver/ObiSolver.cs`, line 147) is Obi's main
  quality/cost dial; each substep re-projects every constraint group. More substeps are more
  effective than more iterations for stiffness and mass ratios (manual, *Convergence*).
* Each constraint group has `iterations`, `evaluationOrder` (Sequential = Gauss–Seidel, Parallel
  = Jacobi) and `enabled` (`Scripts/Oni.cs`, `ConstraintParameters`, lines 193–223). Defaults:
  1 iteration for every group; distance, particle collision, collision, skin, chain, stretch/
  shear and bend/twist sequential; bending, particle friction, friction, pin and most others
  parallel (`ObiSolver.cs`, lines 301–317).
* Within one substep `ApplyConstraints` runs the group loop in the fixed `Oni.ConstraintType`
  enum order (`Scripts/Oni.cs`, lines 14–34): Tether, Volume, Chain, Pinhole, Bending, Distance,
  ShapeMatching, BendTwist, StretchShear, **Pin**, ParticleCollision, Density, **Collision**,
  Skin, Aerodynamics, Stitch, ParticleFriction, Friction. It computes
  `maxIterations = max(iterations)` over enabled groups, visits each group at a padding
  interval, then runs one final pass over every group in enum order, and **then projects the
  collision group once more at the very end** (`BurstSolverImpl.cs`, lines 836–896, extra
  collision pass at lines 886–893, commented as enforcing the Signorini–Fichera conditions
  after friction). With the rig's 6 collision iterations against 12 distance iterations the
  collision group is visited at i = 2, 4, 6, 8, 10 of the iteration loop, once in the final
  pass and once in the closing pass: 7 projections per substep. Collision therefore has the
  last word in every substep.
* The solver has two contact lists: collider contacts (`OnCollision`, `colliderContacts`,
  `solver.contactCount`) and particle contacts (`OnParticleCollision`). `bodyA` is a simplex
  index into `solver.simplices`; `bodyB` is a collider handle for `OnCollision` (resolve it
  with `ObiColliderWorld.GetInstance().colliderHandles[contact.bodyB].owner`) and a simplex
  index for `OnParticleCollision`; get the particle indices with
  `solver.simplexCounts.GetSimplexStartAndSize(bodyA, out size)` then `solver.simplices[start + i]`
  (manual, *Scripting collisions*; `ObiSolver.cs`, lines 471–478, 1065–1075; `SimplexCounts`,
  `Scripts/Common/DataStructures/SimplexCounts.cs`). 7.2's `Oni.Contact` has
  `pointA`, `pointB`, `normal`, `tangent`, `distance`, `normalImpulse`, `tangentImpulse`,
  `bitangentImpulse`, `stickImpulse`, `rollingFrictionImpulse`, `bodyA`, `bodyB`; the bitangent
  is derived as `normal × tangent` (`BurstContact.cs`, line 28). The 7.1 manual's contact list
  omits `rollingFrictionImpulse` and lists a bitangent field that 7.2 does not store.
* No collision material is assigned in the skirt rig, so combined friction and stickiness are
  zero (`BurstCollisionMaterial` is a plain struct whose default is all zeros): contacts are
  normal-only, frictionless position projections.

### 1.3 Thickness, radius and the effective collision surface

`ObiCollider.Thickness` (default 0; `Scripts/Common/Collisions/ObiColliderBase.cs`, lines 13–60)
is added to the collider radius in the narrowphase (`BurstCapsule.Evaluate`, line 36), and the
particle's own `principalRadii` is added as the particle sphere. A resting particle therefore
sits at `collider radius + thickness + particle radius` from the collider axis. Thickness is
independent of Unity's own `contactOffset`. Categories and masks (16 categories, 4-bit filters)
can remove pairs before contact generation (`BurstColliderWorld.cs`, lines 352–361; manual,
*Collisions* → *Collision category / collides with*).

### 1.4 Depenetration and speculative contacts

`BurstContact.SolvePenetration` (`BurstContact.cs`, lines 72–94) projects the predicted
end-of-step position onto the contact normal with a non-negative Lagrange multiplier
(`normalLambda` can only push, never pull):

```
maxProjection = max(-distance - maxDepenetrationDelta, 0)
dlambda = -(distance + maxProjection) / normalMass
```

For collider collisions the delta passed in is `solverParameters.maxDepenetration * stepTime`
(`BurstColliderCollisionConstraintsBatch.cs`, line 291), i.e. the maximum velocity (m/s) times
the **full step** duration (1/30 s in the rig) — not the substep duration. (Particle–particle
collisions use `substepTime`, `BurstParticleCollisionConstraintsBatch.cs`, line 292.) The
default is **10 m/s** (`Scripts/Oni.cs`, lines 143–144, 180), which at 1/30 s caps one-step
depenetration at 0.333 m. Because the correction is computed from `posA` interpolated to the
end of the full step (`posA = lerp(prevPosition, position, substepsToEnd)`,
`BurstColliderCollisionConstraintsBatch.cs`, lines 278–291; `posA` is also reduced by the
simplex radius at line 280), a contact can be speculative (positive distance) and still shape
the trajectory before overlap. A contact only becomes a projection when `distance < 0`; if the
predicted distance is positive the contact is stored but its lambda stays zero.

### 1.5 Surface collisions

Surface collisions switch the actor from point simplices to edge/triangle simplices (manual,
*Surface collisions*). `PushSimplices` (`ObiSolver.cs`, lines 2228–2316) does this per actor:

* with `surfaceCollisions == false` (default) the actor contributes one point simplex per
  active particle and the solver's `SimplexCounts` is `(pointCount = particles, 0, 0)`;
* with `surfaceCollisions == true` the actor contributes whatever arrays its blueprint holds:
  `blueprint.points`, `blueprint.edges`, `blueprint.triangles` (lines 2255–2292).

**For cloth the blueprint populates only `triangles`** (`ObiClothBlueprintBase.cs`, lines 77–89;
`points` and `edges` stay `null`, as declared in `ObiActorBlueprint.cs`, lines 47–49). So a
cloth actor with surface collisions on contributes **3,520 triangle simplices and no point
simplices**; the rig's 1,848 particles are then only the vertices of those triangles. Edges
and points are for ropes/rods and not generated for cloth.

The narrowphase then uses:
* a 0-simplex (never used by cloth in surface mode): one evaluation;
* a 1-simplex (rope/rod edge): golden-ratio search, tolerance × 10;
* a 2-simplex (cloth triangle): Frank–Wolfe, up to `surfaceCollisionIterations` (default 8)
  iterations, stopping when the duality gap is below `surfaceCollisionTolerance` (default
  0.005) (`BurstLocalOptimization.cs`, lines 56–141; both parameters are solver parameters in
  `Scripts/Oni.cs`, lines 158–163, 177–178; `BurstCapsule.cs`, lines 121–123).

Known limits (manual, *Surface collisions* → *Shortcomings*): one contact per
simplex–collider pair (a simplex with several collisions against a concave collider only
reports the closest), and simplices that share a particle do not collide with each other.
Obi's own guidance is that surface collisions are for sharp/small colliders, ropes/rods and
gap-free contact; it lists "most character cloth" and dense self-colliding cloth under **when
not to use them**, because the extra cost is often not worth it where particles already give
dense coverage. The manual also recommends regenerating pre-6.0 blueprints; the rig builds its
blueprint at runtime with `GenerateImmediate`, so that is not an issue here.

### 1.6 Pin constraints and attachments

Dynamic `ObiParticleAttachment`s create an `ObiPinConstraintsBatch` with per-constraint linear
and rotational compliance (`Scripts/Common/Utils/ObiParticleAttachment.cs`, `EnableAttachment`;
`Scripts/Common/Blueprints/Constraints/Batches/ObiPinConstraintsBatch.cs`, lines 52–63). The
Burst pin job (`Scripts/Common/Backends/Burst/Constraints/Pin/BurstPinConstraintsBatch.cs`,
lines 226–330):

* scales compliance by `1 / (substepTime * substepTime)` (line 241);
* predicts the particle position to the end of the full step (line 244);
* computes `dLambda = (-constraint - compliance * lambda) / (invMass + compliance ...)` (line 282)
  and accumulates it into `lambda`;
* applies `dLambda * invMass / substepsToEnd` to the particle (line 286).

So a compliance of 2.0 m/N is soft: the per-projection correction is a small fraction of the
gap, and with the default `pinConstraintParameters` (parallel, 1 iteration) the pin is
projected once per substep in the final all-groups pass, while collision (6 iterations) is
projected five times in the iteration loop (i = 2, 4, 6, 8, 10) plus the final pass and the
extra closing pass. The
manual's Attachments page warns about attachments inside colliders: a dynamic attachment in a
collider produces a force feedback loop between the pin and the collision, and it recommends
putting the attachment's particles and the collider in different categories with no mutual
collision mask so no contacts are generated between them.

### 1.7 Where the installed 7.2 differs from the 7.1 manual

* **Version.** The local `CHANGELOG.txt` lists 7.2 as only "minimum Unity 6000.0.82f1" and
  "Unity 6.5 EntityId API"; the collision, solver and constraint code is the 7.0/7.1 code (7.1
  added solver boundary limits, dynamic-attachment `projection`, mass scale, force-zone colour
  and faster static colliders; 7.0 added the Compute GPU backend and non-manifold cloth
  blueprint support). The 7.1 manual's collision pages therefore describe the installed code.
* **No surface-collisions checkbox for skinned cloth.** The manual says "enable the Surface
  collisions checkbox in your actor's inspector". In 7.2 the field `m_SurfaceCollisions` is
  `[SerializeField][HideInInspector]` on `ObiActor` (`ObiActor.cs`, line 130), and the
  `ObiSkinnedCloth` inspector (`Editor/Cloth/ObiSkinnedClothEditor.cs`, lines 28, 137–139) shows
  only Collision material and Self collisions in its Collisions section — no surface-collisions
  checkbox. The checkbox
  exists for plain `ObiCloth` (`Editor/Cloth/ObiClothEditor.cs`, lines 28, 47, 82, 157), for
  rope/rod/bone (label "Surface-based collisions", e.g. `Editor/RopeAndRod/ObiRopeEditor.cs`,
  line 170) and even for softbody (`Editor/Softbody/ObiSoftbodyEditor.cs`, line 126), although
  the manual says softbodies do not support surface collisions. For our rig the only way to
  enable it is code: `cloth.surfaceCollisions = true` (public property, `ObiActor.cs`,
  lines 173–190, whose setter marks `solver.dirtySimplices |= simplexTypes`).
* **Cloth simplices are triangles only** (section 1.5): the manual's general picture (point,
  edge and triangle simplices) compresses for cloth to triangles only, because the cloth
  blueprint stores `triangles` but leaves `points` and `edges` null.
* **Solver inspector labels.** 7.2's `ObiSolverEditor` has a "Collision settings" foldout with
  Collider CCD, Particle CCD, Collision margin, Max depenetration, Shock propagation, Surface
  collision iterations, Surface collision tolerance and Diffusion mask
  (`Editor/Common/Solver/ObiSolverEditor.cs`, lines 278–290), and calls the constraint groups
  "Particle collision / Queries" and "Collision" (lines 295–310), while the 7.1 manual's prose
  calls them "Particle Collision Constraint Parameters" and "Collision Constraint Parameters".
* **Max depenetration is applied with the step time** in the collider path and with the substep
  time in the particle path (section 1.4) — a detail the manual does not state.
* **Contact struct** has `rollingFrictionImpulse` and no stored bitangent (section 1.2).
* **Backend.** 7.2 defaults to the Burst backend (`ObiSolver.cs`, lines 136–143); a Compute
  backend also exists. The rig uses Burst. In the Burst backend `colliderCCD` is not read by
  the collision jobs at all (the rigidbody velocity sweep is unconditional, section 1.1).

## 2. Answers

### 2.1 Is surface-based collision enabled? What model does the rig use today?

**No.** `SkirtClothRig` never sets `cloth.surfaceCollisions`; the field therefore keeps its
default `false` (`ObiActor.m_SurfaceCollisions`, `ObiActor.cs`, line 130; no occurrence of
`surfaceCollisions` in the committed rig or editor scripts). The rig is **particle-based**: the
cloth's 1,848 welded particles are 1,848 point simplices, each a 4 mm sphere, and the solver
generates contacts between those spheres and the colliders. The colliders are 11 capsules
rebuilt from the humanoid bones each frame, plus the floor and the visible demo prop boxes as
`BoxCollider`s (1 obstacle on walk and pose_puppet, 13 on moving_chair, 5 on parkour).

The rig sets (source: `tools/unity-visual-check/Assets/ObiSmoke/Editor/ObiSkirtClothRig.cs`;
report values in `docs/validation/unity-visual/scenario-*.sequence-report.json`):

| Setting | Obi 7.2 API (source) | Obi default | Rig value |
| --- | --- | --- | --- |
| Backend | `ObiSolver.m_Backend` (`ObiSolver.cs` 143) | Burst | Burst (untouched) |
| Substeps per 1/30 s step | `ObiSolver.substeps` (`ObiSolver.cs` 147) | 4 | **12** (6 with 2 contact passes) |
| Contact generation | once per `StartSimulation` | once per step | 1 pass, except the two seated scenarios (2) |
| Gravity | `ObiSolver.gravity`, `gravitySpace` (`ObiSolver.cs` 190–191) | (0, −9.81, 0), Self | (0, −9.81, 0), Self |
| Damping | `parameters.damping` (`Oni.cs` 125) | 0 | 0.05 |
| Sleep threshold | `parameters.sleepThreshold` (`Oni.cs` 132) | 0.0005 | default (only the temporary gravity probe sets 0) |
| Distance iterations / order | `distanceConstraintParameters` (`ObiSolver.cs` 301) | 1, Sequential | **12**, Sequential |
| Bending iterations / order | `bendingConstraintParameters` (302) | 1, Parallel | **2**, Parallel |
| Skin iterations / order | `skinConstraintParameters` (307) | 1, Sequential | **2**, Sequential |
| Collision iterations / order | `collisionConstraintParameters` (305) | 1, Sequential | **6**, Sequential |
| Particle-collision iterations | `particleCollisionConstraintParameters` (303) | 1, Sequential | 1, Sequential (self-collision off → no contacts) |
| Self-collisions | `ObiActor.selfCollisions` | false | false (`selfCollisionParticles` 0) |
| **Surface collisions** | `ObiActor.surfaceCollisions` (`ObiActor.cs` 173) | **false** | **false / never set** |
| Max depenetration | `parameters.maxDepenetration` (`Oni.cs` 144) | 10 m/s | **10 m/s**, set explicitly (`-vcMaxDepenetration`), reported since collision-coverage sweep |
| Collision margin | `parameters.collisionMargin` (`Oni.cs` 141) | 0.02 m | **0.02 m**, set explicitly (`-vcCollisionMargin`), reported since collision-coverage sweep |
| Collider CCD / particle CCD | `parameters.colliderCCD` / `particleCCD` (146–152) | 1 / 0 | defaults 1 / 0 (reported since collision-coverage sweep) |
| Surface collision iterations | `parameters.surfaceCollisionIterations` (`Oni.cs` 160) | 8 | **8** (set by the rig since surface-collision sweep; unused with surface off) |
| Surface collision tolerance | `parameters.surfaceCollisionTolerance` (163) | 0.005 | **0.005 m** (set by the rig since surface-collision sweep; unused) |
| Shock propagation | `parameters.shockPropagation` (156) | 0 | default |
| Particle radius | `blueprint.principalRadii` | ≈0.023 m on the source mesh | **0.004 m** for every particle |
| Blueprint weld / min particle size | `ObiSkinnedClothBlueprint.vertexWeldDistance` / `minimumParticleSize` | — | 0.0001 / 0 |
| Collider thickness | `ObiCollider.Thickness` (`ObiColliderBase.cs` 13–60) | 0 | **0.002 m** default; lower leg 0.006, upper arm 0.033, forearm 0.036, hand 0.002 m; obstacles 0.002 m |
| Collider radii | `CapsuleCollider.radius` | — | hips 0.095, upper leg 0.092 (starts 12 % of the thigh below the hip joint), lower leg 0.050, upper arm 0.045, forearm 0.032, hand 0.039 m |
| Effective collision radius (radius + thickness) | narrowphase `radius + contactOffset` | — | hips 0.097, thigh 0.094, shin 0.056, upper arm 0.078, forearm 0.068, hand 0.041 m |
| Pin constraints | `ObiPinConstraintsBatch` | — | 212 dynamic pins on a 1 mm sphere collider on the Hips bone; linear compliance 2.0, rotational 10000, particles keep inverse mass |
| Cloth material | — | — | stretch compliance 0, maxCompression 1 (default 0), bend compliance 0.05 (default 0.01), maxBending 0.08 (default 0.025), drag/lift 0.05, tethers off, skin radius 0.50 m, skin compliance 0.05, backstop off (0) |
| Mesh / particles / triangles | — | — | 1,869 vertices, **1,848 particles**, **3,520 triangles**, rest edges 0.0106–0.026 m (median 0.0173), 212 pinned |
| Collision material (friction) | `ObiCollisionMaterial` | none | none (frictionless contacts) |

Shock propagation stays at its default. The rig sets max depenetration, collision margin and
the two surface-collision parameters explicitly, and the report carries
all six solver values (`maxDepenetration`, `collisionMargin`, `colliderCCD`, `particleCCD`,
`surfaceCollisionIterations`, `surfaceCollisionTolerance`, since collision-coverage sweep). The report also
records `substeps`, `collisionIterations`, `distanceIterations`,
`bendingIterations`, `skinIterations`, `particleCollisionIterations`,
`particleCollisionRadiusM`, `colliderThicknessM`, `colliderThicknessesM`, `colliders` (11),
`colliderBones`, `colliderRadiiM`, `selfCollisions`, `contactPasses`, `solveMeanMsPerFrame`,
`solveMaxMsPerFrame`, `solveWarmupMeanMsPerStep` and `colliderContacts`
(`SkirtClothRig.ToReport`; report JSON under `docs/validation/unity-visual/`).

### 2.2 Particle-based vs surface-based; can surface collisions improve the skirt–body interaction?

Particle-based collision tests each sphere (centre + radius) against the collider. Surface
collisions test a triangle (in the cloth's case) against the collider by minimising the
signed distance over the triangle's surface with Frank–Wolfe, and distribute the correction to
the triangle's three vertices by barycentric weights. Benefits: no gap between particles where
a small or sharp collider can slip through, and the rendered triangle itself cannot cut into a
capsule while its vertices stay outside. Costs: up to 8 narrowphase evaluations per pair
instead of 1 (early exit at tolerance 0.005), 3,520 broadphase entries instead of 1,848
(1.90×), three particles touched per contact projection, one contact per simplex–collider
pair, and Obi's own manual advises against it for dense character cloth where particle
coverage is already good.

**Given our rig and the measured residuals, we expect a small and narrow benefit, not a fix
for the main leaks.** The measured body-mesh penetration (9,900 skirt-surface samples/frame,
body-mesh winding test; 10,774-triangle body mesh) is dominated by classes surface collisions
cannot address:

* **No collider / too small a proxy.** `pose_puppet`: 449,968 body-mesh samples inside, worst
  46 mm (winding 1.70) — the torso, back and pelvis have no capsule, and the clip itself puts
  the skinned body 0.408 m below the floor at frame 51. `parkour` frame 316: 1,370 body samples
  (643 pinned, 727 free), 33 mm (winding 1.73) — the hips capsule is 0.095 m while the pelvis
  mesh measures 0.164 m; frames 310–313 reach 63 mm at frame 312 (winding 1.89). Surface
  collisions add no collider.
* **Capsule–capsule squeeze.** `parkour` frame 284: the hand capsule is 93 mm inside the
  thigh capsule, the forearm 45 mm; effective gaps −0.105 and −0.091 m; 7 squeezed samples.
  `moving_chair` frame 112: hand capsule 10 mm inside the thigh capsule (effective gap
  −0.022 m), 1 squeezed sample, edge stretch 5.9×. When no particle position is outside both
  capsules, no triangle position is either; surface collisions cannot separate a squeeze. The
  deepest `parkour` frame here is 63 mm at 312, again pelvis coverage rather than a gap.
* **Pinned waistband.** The 212 pinned particles sit inside the waist skin in every clip
  (pinned body-mesh samples: `walk` 734 at most 6 mm, `arms_crossing` 198, `hand_on_thigh` 169,
  `sit_on_floor` 48, `stand_up` 202; totals 734 / 198 / 172 / 1,377 / 1,972). That is an
  anchor-vs-body geometry issue (section 2.4), not a collision-detection gap.
* **The one class surface collisions can address:** a stretched triangle cutting across a
  capsule whose vertices are outside. The residual `moving_chair` 112 hand-on-lap frame
  (worst proxy sample 0.0145 m in the hand capsule; the fine mesh stretched 5.9×, maximum
  deformed edge 0.091 m) and the `parkour` 284 squeeze frames are the candidates; the measured
  body-mesh inside samples at `moving_chair` 112 are 216 inside the blouse's open bowl (winding
  0.50, skin 0.00), not skin. At rest a 26 mm edge over the 0.039 m hand capsule sags about
  2 mm (a 92 mm thigh capsule about 0.9 mm); the measured 14.5 mm only appears when the edge
  is stretched 5.9×. So the expected gain is on a handful of frames, not on the clip totals,
  and it comes with a real chance of regression: more contacts, stiffer triangle-level pushes,
  and a different contact order (the rig already requires `-job-worker-count 1` for
  reproducibility).

**Expected cost.** The broadphase bounds pass and candidate pair count scale 1,848 → 3,520
(1.90×). The narrowphase is paid once per solver step; per candidate pair it goes from one
capsule evaluation (a point) to up to 8 Frank–Wolfe iterations over three particles (early exit
at 0.005 tolerance, so usually fewer). Contact projection runs five times in the iteration
loop (i = 2, 4, 6, 8, 10), once in the final pass and once in the closing pass of each substep
(7 projections per substep, 84 per step at 12 substeps) and touches three particles
per triangle contact instead of one; contact count per step is currently 640–3,496 on the
scenarios/clips, against 12 distance iterations × 12 substeps on 1,848 particles as the
dominant work. We expect the added solve time to be a fraction of the frame rather than a
multiple, but it could be large enough to matter: the current scenario means are 34.0 / 33.8 /
40.2 / 40.2 ms/frame (arms_crossing / hand_on_thigh / sit_on_floor / stand_up) and the demo
clips 35.8 / 39.2 / 37.5 / 45.6 ms/frame; the acceptance bar is a mean solve ≤ 50 ms/frame.
This is an estimate from the source, not a measurement: measure it first.

**How to measure it.** Add a rig option (e.g. `-vcClothSurfaceCollisions on`, default off) that
sets `_cloth.surfaceCollisions = true` and reports `surfaceCollisions`, the simplex counts
(`solver.simplexCounts.pointCount / edgeCount / triangleCount`), `surfaceCollisionIterations`
and `surfaceCollisionTolerance`; leave everything else unchanged. Run the four validation
scenarios and the four demo clips with `-job-worker-count 1` (deterministic contact order),
against the committed baseline, using the existing metrics and bars:

* proxy penetration (`meshSurface*`: samples, pinned/free split, frames, >1 cm, worst depth)
  and actual body-mesh penetration (`bodyMeshSurface*`: samples, pinned/free, frames, depths,
  winding, worst frame) — the body-mesh vote costs 0.6–1.2 s/frame and dominates wall time;
* edge stretch (`clothMeshMaxEdgeStretchRatio`, edges over 15× / 2×; bar ≤ 20×);
* arm-end overlap frames and minimum effective gap, prop/floor overlap samples, drape lap and
  floor contact fractions on pose_puppet, failures, non-finite particle samples;
* solve cost (`solveMeanMsPerFrame`, `solveMaxMsPerFrame`, `solveWarmupMeanMsPerStep`; bar ≤
  50 ms/frame mean), `colliderContacts` (last step) and the deterministic repeat of one clip.

Reject unless a scenario's or clip's worst body-mesh/surface depth and >1 cm counts improve
without breaking the solve bar, the 20× stretch bar, drape fractions or failures.

### 2.3 Collision projection, speculative contacts, depenetration; is Max Depenetration sane?

The projection is a one-sided normal constraint: `SolvePenetration` computes a lambda that
only pushes (`normalLambda` is clamped at zero, so contacts never pull; adhesion is a separate
material feature, disabled here). Contacts are speculative: the broadphase boxes include the
collision margin (0.02 m) and CCD-swept motion, the narrowphase stores the closest point,
normal and distance between the simplex and the collider before overlap, and the projection
uses the position predicted to the end of the step. The contact's distance is refreshed at
every substep from the previous position, so a speculative contact becomes active when the
predicted distance goes negative. Contact points themselves are not regenerated during the
substeps — a known limitation that `-vcClothContactPasses 2` works around by splitting the clip
step into two half-steps with fresh contact generation for the two seated scenarios.

`Max Depenetration` is a velocity cap (m/s) on how far a contact that is already deep at the
start of the step may be corrected in one step. The manual's examples: 0.1 m/s gives a gentle
push out of the ground, 10 m/s makes cloth "jump" out of the floor. In the installed 7.2 code
the collider path multiplies it by the full step time (1/30 s → 0.333 m per step at the
default 10 m/s), and only the depth beyond that cap is left for later steps
(`BurstContact.SolvePenetration`, lines 72–94; `BurstColliderCollisionConstraintsBatch.cs`,
line 291). Our deepest measured penetration is 0.0370 m into a capsule (proxy, parkour frame
284) and 0.063 m into the body mesh (parkour frame 312); both are far below 0.333 m, so the
cap never binds. **The default 10 is sane for our rig** — it means "resolve any real
penetration in one step", which matches the current behaviour and avoids leaving deep overlap
for later frames. A lower value (e.g. 1 m/s → 33 mm/step, or 0.1 m/s → 3.3 mm/step) would only
matter if we saw explosive pops from a deep contact; it would delay resolution of a 33 mm
overlap to several frames, which the body-mesh metric would report. The rig sets
`maxDepenetration` explicitly since depenetration/margin sweep and reports it (with the other five solver
values). The depenetration/margin sweep sweep found that 1 and 0.1 m/s are not inert: the cap binds
on contacts deeper than 33 mm / 3.3 mm (measured-frame contacts, and on walk and moving_chair
the 60-step warm-up) and breaks guards, so 10 m/s is kept (section 4, Status depenetration/margin sweep). The
related `collisionMargin` (0.02 m) widens the contact generation band around each particle
sphere; the depenetration/margin sweep sweep found 0.01 m shrinks the contact band (fewer contacts, deeper
penetration) and breaks guards, so 0.02 m is kept.

### 2.4 Can collision constraints conflict with the waistband pin constraints?

**Yes, structurally, and the rig's own numbers show the remaining conflict.** In 7.2 the pin
group is projected before the collision group within each substep's final pass, the collision
group is projected five times in the iteration loop plus the final and closing passes, and one extra collision pass is applied
after every group at the end of the substep (`BurstSolverImpl.ApplyConstraints`, lines
836–896). Collision therefore wins within a substep and can push the ring out of a thigh or
hand; the pin pulls the particles back toward the Hips-relative rest offset on the next
substep. With a hard pin (inverse mass 0, or compliance 0) the clash is severe: the measured
history records that in the early rounds the worst depths were exactly the pinned particles
with inverse mass 0, which a collision cannot move; the rig then made the waistband yield
with dynamic pin constraints (32 coarse pins, compliance 1.0) and in the fine-mesh round 212
pins with linear compliance 2.0 (rotational compliance off, particles keep their inverse mass).
After that change the worst pinned proxy depth on `moving_chair` fell from 0.0265 m @ frame
206 to 0.0130 m @ frame 66. The manual's Attachments page warns the same way: a dynamic
attachment inside a collider creates a force feedback loop, and the recommended remedy is a
collision category/mask that disables contacts between the pinned particles and that collider.

Our rig's pin target is a separate 1 mm `SphereCollider` + `ObiCollider` (thickness 0) that
follows the Hips bone, so the pin target itself is not a collision source; the pinned particles
still collide with the 11 body capsules. The conflict that remains is measured by the
body-mesh metric: the pinned ring is inside the waist skin in every clip — pinned body-mesh
samples: `walk` 734 (max 6 mm, winding 1.19), `arms_crossing` 198, `hand_on_thigh` 169,
`sit_on_floor` 48 (1,377 total), `stand_up` 202 (1,972 total), `moving_chair` 6,307 (8,663
total), `parkour` 26,076 (56,595 total), `pose_puppet` 84,017 (449,968 total); the counts are
surface samples, not particles, 45 samples per source triangle. On `parkour` frame 316, 643
of the 1,370 body-mesh samples are pinned. The hand-press cases show the conflict directly:
`parkour` frame 284 has 11 pinned samples inside the hand/forearm capsules while the clip's
own forearm passes through the thigh (7 squeezed samples); `moving_chair` frames 108–126
(19 frames) hold the hand on the lap with a worst sample 0.0145 m inside the hand capsule and
5.9× edge stretch, where the hand capsule overlaps the thigh capsule by 10 mm. The pins are
soft, so the ring yields to the collision projection and is pulled back when the limb moves
away (waistband maximum displacement 0.201 / 0.258 / 0.388 / 0.218 m on walk / moving_chair /
parkour / pose_puppet), but the rigid Hips-relative rest offset means the ring returns to its
rest position inside the waist skin whenever the skinned waist moves relative to the Hips
bone. No collision setting fixes that; a collision filter for the pinned particles (the
manual's advice), a softer pin, or a skin-relative pin target would change it.

### 2.5 Limits of capsule proxies — the measured evidence

The 11 capsules cover **75.1 %** of the 2,869 body vertices they are meant to proxy at rest
(2,155 vertices). Nine further proxies were measured from the mesh and then rejected because
each broke the calibrated numbers: elbow 0.065 m, wrist 0.066 m (the sleeve radii; the forearm
capsule's effective radius is already 0.068 m), palm 0.039 m, knee 0.058 m, pelvis 0.164 m
cover 89.1 % with all nine, but the pelvis capsule alone drops pose_puppet drape from 37.19 %
lap / 59.67 % floor contact to 6.31 % / 39.69 % (it engulfs the lap/floor wedge), and the
wrist/palm/elbow capsules raised the mesh-surface metric sharply (moving_chair 1,045 → 7,059
samples, pose_puppet 0 → 1,376) without adding collision coverage the forearm capsule did not
already have. The numbers are in `docs/validation/unity-visual.md`.

What the proxies cannot do, with the measured witnesses:

* **The pelvis is much wider than its capsule.** Measured pelvis depth from the Hips-dominant
  mesh is 0.164 m (105 vertices, radial median 0.068, p95 0.101, span 0.091) while the Hips
  capsule is 0.095 m and the thigh capsule starts 12 % below the hip joint. `parkour` frame 316
  reports 1,370 body-mesh samples inside the skin (643 pinned, 727 free), worst 0.033 m,
  winding 1.73; the deepest frames 310–313 reach 63 mm at 312 (winding 1.89). In
  `pose_puppet` 449,968 body-mesh samples are inside the skin, worst 46 mm, because the torso,
  back and pelvis have no capsule at all and the clip itself sinks the body 0.408 m below the
  floor (frame 51). The proxy metric reports **0** on `pose_puppet` — the capsules miss the
  whole region.
* **The thigh capsule is slightly wider than the limb.** Thigh mesh radial median 0.063, p95
  0.084, max 0.090, covered max 0.087 m; the capsule is 0.092 m (+0.002 m thickness = 0.094 m
  effective). `walk` frame 14 reports 192 proxy samples but only 39 body-mesh samples (all
  pinned, 4.3 mm, winding 1.24); the 153 free samples are the capsule shell, not the thigh.
* **The blouse is an open bowl.** The body mesh includes the top sub-mesh; its solid angle at
  the hips is 0.65 and at the thigh 0.25. Samples inside the blouse's bowl have winding
  0.49–0.58 while the body skin is 0.00 there (`moving_chair` frame 112: 216 body-mesh samples
  in the top's bowl, skin 0.00, winding 0.50). A mesh collider for the body would have to
  decide what "inside the blouse" means — the skirt is legitimately between the blouse and the
  body there.
* **The body mesh is not watertight.** 10,774 triangles, 6,642 vertices; welded at 0.1 mm it
  has 5,507 vertices, 20 components, **222 boundary edges and 40 non-manifold edges** (the body
  skin sub-mesh alone is 44 pieces with 1,480 boundary edges before the weld). The validated
  inside test is therefore a vote of the algebraic crossing count over 24 fixed directions
  (mean > 0.5), with the exact generalised winding number recorded at the worst sample; a
  signed nearest-surface-normal test failed at the top's open hem (a skirt sample 0.118 m
  below the hem read inside; exact winding 0.13; 43,907 false walk samples), and 8 directions
  still misclassified it (0.63). Using this mesh directly as a moving collision collider
  inherits the boundary/non-manifold/open-bowl ambiguity; Obi's optional distance field
  (`ObiCollider.distanceField`, Fuhrmann-style precomputed SDF) is designed for a mesh
  collider and would need a closed or oriented proxy, and it is not a deforming-skinned-mesh
  collider built into Obi.
* **Capsule–capsule overlap is outside any collider model.** `parkour` frame 284 (hand 93 mm
  inside the thigh capsule, forearm 45 mm, effective gaps −0.105 / −0.091 m) and
  `moving_chair` frame 112 (hand 10 mm inside the thigh, gap −0.022 m) have no free space
  between the two colliders; no radius, offset or surface-contact mode can place a particle
  there. This is the clip's own interpenetration, not a detection failure.

## 3. Comparison table: current settings vs options

| Area | Current rig | Options in Obi 7.2 | Trade-off |
| --- | --- | --- | --- |
| Collision model | particle (1,848 point simplices) | surface (3,520 triangle simplices, `cloth.surfaceCollisions = true`) | better triangle-vs-capsule accuracy, ~1.9× broadphase, more narrowphase work, no help for missing colliders or squeezes |
| Substeps | 12 (6 with 2 contact passes) | default 4; more substeps = stiffer/more stable, linear cost | 12 already measured to be needed for the fine mesh |
| Contact refresh | once per step; 2 passes on the seated scenarios | 1–4 passes (`-vcClothContactPasses`) | 2 passes fixes the falling hem but regressed pose_puppet and moving_chair stretch/overlaps; not free |
| Collision iterations | 6 sequential | default 1; 8 tested identical to 6 on `sit_on_floor`; parallel is stabler but slower to converge | 6 kept |
| Distance iterations | 12 sequential | default 1 | 12 kept (also sets the 12-iteration loop for other groups) |
| Max depenetration | 10 m/s (set explicitly, reported) | 0.1 m/s gentle … 10 m/s immediate | swept in not inert — 1 and 0.1 m/s bind on contacts deeper than 33 mm / 3.3 mm (including the warm-up) and break guards; 10 kept |
| Collision margin | 0.02 m (set explicitly, reported) | lower = fewer contacts/less robust | swept in 0.01 m shrinks the contact band (fewer contacts, deeper proxy penetration) and breaks guards; 0.02 kept |
| CCD | collider 1, particle 0 (defaults) | 0 static … 1 full sweep | our colliders are kinematic objects moved between steps, not rigidbodies; margin carries speculation |
| Surface iterations / tolerance | 8 / 0.005 (set by the rig, reported) | fewer iterations = cheaper; larger tolerance = stabler on flat surfaces | only relevant if surface collisions are enabled |
| Particle radius | 4 mm | blueprint default ≈23 mm | 4 mm kept for thin cloth; smaller radius also lowers simplex self-intersection |
| Collider thickness | 0.002 m default; 0.006–0.036 m on small limbs | per-collider `ObiCollider.Thickness` | covers the visible limb; larger values round corners and widen the exclusion |
| Collider set | 11 capsules + floor/props | add pelvis/torso proxies; body mesh collider or distance field | the measured penetration is dominated by missing pelvis/torso coverage |
| Pin constraints | 212 pins, compliance 2.0, inverse mass kept | hard pin (compliance 0 / invMass 0), softer sweep, collision category filter | hard pin cannot yield (measured worst depths); softer yields more but sags more; filter is the manual's advice for attachments inside colliders |
| Friction | none | `ObiCollisionMaterial` | zero friction keeps the skirt slipping; changing it changes the calibrated results |
| Self-collisions | off | on | measured: 1.9–2.4× solve, worse >1 cm counts on walk and parkour; left off |
| Backend | Burst | Burst or Compute | rig is Burst; timings and determinism are recorded for Burst |

## 4. Prioritised experiments for the implementation round

Each experiment uses the existing harness and thresholds (no non-finite samples, worst
mesh-surface ≤ 1 cm, no sequence failures, edge stretch ≤ 20×, arm-end per-substep motion ≤
4 mm and ≤ the 10.6 mm minimum rest edge, zero sweep crossings, mean solve ≤ 50 ms/frame,
contact run ≥ 5 frames on the hand scenarios), measured with `-job-worker-count 1` and the same
eight clips (four scenarios, four demo clips), against the committed baselines. The body-mesh
metric (0.6–1.2 s/frame) is on for every skirt-rig run.

**Status.** Experiment 1 was swept on humanis-default (`-vcEvery 1000`; the
instrumentation-only baseline reproduced the committed numbers exactly). No collider change was
accepted: hips radius 0.11 / 0.12 / 0.13 m fail the `pose_puppet` drape lap floor (30.6-31.3 %
against 35 %) and raise the parkour proxy deeper than 1 cm (599-746 against 555); the pelvis
capsule at the measured p95 (0.101 m) fails the drape floor (29.55 %), raises the `pose_puppet`
body-mesh count and explodes the parkour proxy (1,403 deeper than 1 cm); a Spine -> Chest torso
capsule 0.10 / 0.11 / 0.12 m cuts the parkour vault frames 311-313 (worst depth 0.063 ->
0.019-0.035 m) and improves `pose_puppet` (449,968 -> 336,098 at 0.12 m, drape 37.46 / 59.39 %),
but raises the clip-wide parkour body-mesh count (70,099-86,737 against 56,595, the added samples
in the blouse-bowl winding band) and the parkour proxy (886-1,275 against 555). The collision-
parameter instrumentation named at the end of this section is now reported (`surfaceCollisions`,
simplex counts, `maxDepenetration`, `collisionMargin`, `colliderCCD`, `particleCCD`,
`surfaceCollisionIterations`, `surfaceCollisionTolerance`, constraint-group orders and
iterations); the values are unchanged. The sweep matrix is in
[docs/validation/unity-visual.md](../validation/unity-visual.md), section "Collision coverage
sweep and collision instrumentation". Experiments 4-6 remain open. After the
surface-collision sweep and depenetration/margin sweep experiments (below) the open list is experiments 5-6.

**Status.** Experiment 2 was swept on humanis-default (`-vcEvery 1000`): waistband pin
compliance 1.0 / 4.0 / 8.0 (against 2.0) and a pin collision category/mask
(`-vcPinCollisionFilter off|hips|hips-thighs|all`: the pinned particles move to category 2, mask
0xffff, and the named colliders' mask drops that category, 0xffff -> 0xfffb). No change was
accepted. Compliance 1.0 raises `walk` worst pinned depth 0.0056 -> 0.0249 m and its proxy deeper
than 1 cm 0 -> 23, `parkour` body-mesh 56,595 -> 61,408 and proxy > 1 cm 555 -> 771, and drops
the `pose_puppet` drape lap to 34.26 % (bar 35 %). Compliance 4.0 and 8.0 let the skirt below
the ring sink into the skin (`walk` body-mesh 1,894 / 26,490, `pose_puppet` 474,889 / 532,570)
and drift the waistband up to 0.580 / 1.249 m. Filter `hips` cuts `pose_puppet` (449,968 ->
444,412, lap 37.38 %) but raises the `parkour` proxy > 1 cm 555 -> 2,662, the collider-overlap
pinned samples 236 -> 1,002 and the arm-end longest run 29 -> 42 frames; `hips-thighs` and `all`
raise the proxy > 1 cm to 48,173 / 30,865 on parkour and `pose_puppet` and to 50,726 / 34,583.
The pin stays at linear compliance 2.000 with the unfiltered masks. The rest ring against the
posed skinned skirt waistband (the skin-relative pin offset): `arms_crossing` 0.000001 m;
`walk` max 0.060 m / mean 0.011 m; `parkour` 0.294 / 0.027 m; `pose_puppet` 0.285 / 0.049 m -
the skirt's front and back chains hang from the upper-leg bones, so the skinned waistband follows
the legs while the Hips-rigid pin target does not. Ring against the posed body mesh: `walk` 287
of 19,292 samples inside (worst 0.0080 m), `parkour` 8,808 of 87,132 (0.0588 m), `pose_puppet`
9,333 of 48,548 (0.0574 m). A skin-relative pin target would move the pin by those amounts; it
is measured here and not changed. The pin sweep matrix is in
[docs/validation/unity-visual.md](../validation/unity-visual.md), section "Waistband pin sweep:
compliance, pin collision filter and skin-relative pin offset".

**Status.** Experiment 3 (surface collisions with the fine mesh) was swept on
humanis-default (`-vcEvery 1000`): surface off, on with iterations 8 / tolerance 0.005, on with
iterations 4, on with tolerance 0.01. No change was accepted. The 50 ms mean solve bar breaks on
all four clips for all three `on` configs (92.7 / 105.7 / 107.4 / 141.2 ms on walk / moving_chair
/ parkour / pose_puppet against 37.7 / 40.8 / 38.9 / 47.2 ms baseline; iterations 4 gives 92.3 /
105.8 / 104.7 / 141.8 ms and tolerance 0.01 gives 93.4 / 105.7 / 107.8 / 141.8 ms). Body-mesh
and worst depth do not improve: `parkour` 56,595 -> 132,937 / 71,752 / 163,362 with stretch
14.17 -> 28.66 / 25.50 / 27.15 (over the 20x bar), `walk` 734 -> 740 / 749 / 739, `moving_chair`
8,663 -> 8,948 / 8,935 / 8,247 (proxy > 1 cm 52 -> 803 / 717 / 460), and the targeted frames
`moving_chair` 112 and `parkour` 284 do not improve (proxy 46 -> 172 and 17 -> 41 samples; body
mesh 216 -> 214 and 15 -> 22). `pose_puppet` improves only mildly at 8 / 0.005 and 8 / 0.01
(449,968 -> 449,447 / 432,252, drape floor 59.67 -> 58.93 / 57.58 %). The switch is kept
(`-vcClothSurfaceCollisions on|off`, default off; `-vcClothSurfaceIterations`,
`-vcClothSurfaceTolerance`): `ObiSkinnedClothBlueprint` never calls `CreateSimplices`, so the rig
copies `deformableTriangles` into `blueprint.triangles` when the switch is on; surface on gives
3,520 triangle simplices (0 point / 0 edge) against 1,848 point simplices. The sweep matrix is
in [docs/validation/unity-visual.md](../validation/unity-visual.md), section "Surface collision
sweep with the fine mesh". Experiments 4-6 remain open (experiment 4 is swept in
the depenetration/margin sweep status below).

**Status.** Experiment 4 (depenetration and collision margin) was swept on
humanis-default (`-vcEvery 1000`): `maxDepenetration` 10 / 1 / 0.1 m/s x `collisionMargin`
0.02 / 0.01 m plus the baseline, with two options added at the rig's current values
(`-vcMaxDepenetration`, `-vcCollisionMargin`; the six solver values are in the report since
collision-coverage sweep and the rig now sets the first two explicitly). No change was accepted; the rig keeps
10 m/s and 0.02 m. The sweep is **not** inert: every candidate changes measurable numbers on
every clip. Margin 0.01 shrinks the contact band (`colliderContacts` walk 1,118 -> 919,
pose_puppet 844 -> 647) and deepens the proxy penetration (walk worst 0.0100 -> 0.0201 m, 196
samples deeper than 1 cm; parkour > 1 cm 555 -> 1,444). `maxDepenetration` 1 m/s (0.0333 m/step
cap) binds directly on the parkour 0.0383 m and pose_puppet 0.0563 m contacts and, on walk and
moving_chair, through the 60-step warm-up that starts from the rigid-skinned first-frame skirt
(frame-0 pixels 110,403 -> 110,397 on walk); it breaks the walk 1 cm worst-surface bar
(0.0106 m) and worsens parkour (body worst 0.0631 -> 0.0689 m, proxy worst 0.0370 -> 0.0525 m,
proxy > 1 cm 555 -> 739).

`maxDepenetration` 0.1 m/s (0.0033 m/step cap) binds on every contact (parkour body-mesh
56,595 -> 85,390, proxy 1,906 / 555 -> 6,960 / 3,008; moving_chair proxy 1,045 / 52 ->
4,347 / 717; pose_puppet proxy 0 -> 1,575). Mean solve stays 34.5-47.3 ms (bar 50 ms), no
non-finite sample, no new failure. The base configuration run twice is identical on every
report field except the wall-clock solve timings (deterministic repeat on all four clips), and
reproduces the surface-collision sweep baseline on every clip, so the committed reports and debug images are
unchanged. The sweep matrix is in
[docs/validation/unity-visual.md](../validation/unity-visual.md), section "Depenetration and
collision margin sweep". Experiments 5-6 remain open (experiment 5, collision
iterations / contact passes with surface collisions on, is moot while surface collisions stay
off; experiment 6 is exploratory).

1. **Pelvis and torso coverage (highest priority: largest measured real penetration).**
   *What to change:* sweep the hips capsule radius (0.095 → 0.11 / 0.12 / 0.13 m) and test a
   pelvis proxy sized from the mesh without repeating the rejected 0.164 m full pelvis
   capsule — e.g. a narrower pelvis capsule or a box/pair of lateral capsules spanning the
   pelvis region, or a chest/back capsule for the lying clip. *Expected effect:* cut the
   `parkour` 316/310–313 body-mesh penetration (33–63 mm) and the `pose_puppet` torso
   penetration (449,968 samples, 46 mm). *Cost:* one or two colliders, no solve-time change of
   note. *Validation:* body-mesh counts/depths/winding, proxy counts, pose_puppet drape
   (lap 37.19 %, floor 59.67 % — the 0.164 m pelvis capsule collapsed these to 6.31 % / 39.69 %
   and must be the guard), stretch, failures, solve. Coarse runs first (`-vcEvery`), then the
   full eight clips.
2. **Pinned waistband overlap and pin/collision conflict (second).**
   *What to change:* (a) sweep `WaistbandPinCompliance` (2.0 → 4.0 / 8.0, and check 1.0 for
   reference); (b) add a collision category/mask so the 212 pinned particles do not generate
   contacts against the hips/thigh capsules (or the collider that contains the rest ring),
   following the manual's attachments-inside-colliders advice; (c) measure a skin-relative pin
   offset (the rest ring's offset from the posed skinned waist) before changing the target.
   *Expected effect:* fewer pinned body-mesh samples (walk 734 at ≤ 6 mm, arms_crossing 198,
   hand_on_thigh 169, parkour 316 643) and less hand-press squeezing (parkour 284, moving_chair
   108–126), at the risk of more waistband drift or sag. *Cost:* low. *Validation:* body-mesh
   pinned counts and worst pinned depth, waistband displacement max/mean, drape fractions,
   stretch, failures.
3. **Surface collisions on/off with the fine mesh (third: test the question directly).**
   *What to change:* add the rig switch and set `_cloth.surfaceCollisions = true` (there is no
   inspector checkbox for skinned cloth in 7.2); report `surfaceCollisions`, simplex counts,
   `surfaceCollisionIterations`, `surfaceCollisionTolerance`. Sweep iterations 8 / 4 and
   tolerance 0.005 / 0.01. *Expected effect:* a small reduction in the stretched-edge
   triangle-interior frames (`moving_chair` 112, `parkour` 284) and no change in the pelvis /
   torso / pinned classes; possible regression in drape and solve time. *Cost:* measure with
   `solveMeanMsPerFrame` / `solveMaxMsPerFrame`; 1.90× simplex count, narrower but up to 8×
   narrowphase per pair, three particles per projection. *Validation:* all existing metrics and
   bars; revert if body-mesh/worst depth do not improve or the 50 ms mean bar breaks.
4. **Depenetration and margin sweep (fourth: cheap, closes the parameter questions).**
   *What to change:* expose and sweep `maxDepenetration` 10 / 1 / 0.1 m/s and
   `collisionMargin` 0.02 / 0.01 m, and add all six defaults to the report. *Expected effect:*
   none on the steady numbers (the 0.333 m/step cap never binds at 0.037 m worst), but it
   proves the current value is inert and catches any contact pop that comes from deep
   depenetration. *Cost:* none. *Validation:* same eight-clip metrics plus a deterministic
   repeat. *Result:* see Status — the sweep was not inert: 1 and 0.1 m/s and 0.01 m
   change the numbers and break guards, so 10 m/s and 0.02 m are kept.
5. **Collision iterations / contact passes only if surface collisions are kept (fifth).**
   *What to change:* with surface collisions on, re-test collision iterations 6 vs 8 and
   contact passes 1 vs 2 on the seated scenarios (6 vs 8 was identical on `sit_on_floor` with
   particles). *Expected effect:* unknown until surface contacts are measured; *cost*:
   proportional to iterations. *Validation:* solve time vs penetration.
6. **Body-mesh collider or per-bone distance field (last, exploratory).**
   *What to change:* replace or supplement the capsules with a collision surface derived from
   the body mesh (closed proxy or `ObiDistanceField` on a mesh collider). *Blockers:*
   222 boundary edges, 40 non-manifold edges, 20 components, open blouse bowl (winding
   0.49–0.58), and the body deforms every frame (a deforming mesh collider or per-bone distance
   fields would have to be rebuilt/re-transformed each frame; the measurement itself already
   costs 0.6–1.2 s/frame). *Expected effect:* the only way to cover the torso/pelvis/blouse
   bowl exactly; high risk of inside/outside errors and cost. *Validation:* treat the
   body-mesh metric as a cross-check only once it is no longer independent, and rely on proxy
   counts, drape, stretch, failures and rendered inspection.

   *Measured comparison:* [skinned-mesh-collision-detection.md](skinned-mesh-collision-detection.md)
   compares the candidate methods on this same body mesh (BakeMesh, point-in-mesh ray votes,
   generalized winding numbers, signed distance fields, inclusion fields, bone-local fields),
   with the prototype cost and accuracy of each, and proposes a per-character bone-local
   collision profile in place of a distance field of the skinned mesh.

Instrumentation to add before the experiments: `surfaceCollisions`, `simplexCount` (with
point/edge/triangle split), `maxDepenetration`, `collisionMargin`, `colliderCCD`,
`particleCCD`, `surfaceCollisionIterations`, `surfaceCollisionTolerance`, the evaluation
orders and iterations of every active group, and (for contact filtering) the pin particles'
collision category/mask. `colliderContacts` is already `solver.contactCount`; if contact
details are needed, script them through `ObiSolver.OnCollision` using `contact.bodyA` as a
simplex index and `contact.bodyB` as a collider handle.
