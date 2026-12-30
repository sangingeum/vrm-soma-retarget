# Synthetic Custom Skeleton Fixture

This directory contains a **100% synthetic** non-VRM stylized biped skeleton, clip, and versioned
mapping authored in-repo under the project's Apache-2.0 licence (zero third-party assets):

- [`synthetic-stylized-biped.mapping.json`](synthetic-stylized-biped.mapping.json) —
  `"schemaVersion": "custom-skeleton-mapping/1"` mapping arbitrary non-VRM bone names
  (`pelvis_root`, `torso_low`, `torso_mid`, `neck_base`, `cranium`, `l_bicep`, `r_wrist`,
  `l_thigh`, etc.) onto the canonical humanoid vocabulary while explicitly declaring
  `upperChest`, `leftHand`, `leftToes`, and `rightToes` absent.
- [`synthetic-stylized-biped.clip.json`](synthetic-stylized-biped.clip.json) — 20-bone custom
  skeleton (18 mapped bones plus two unmapped structural nodes `rig_origin` and `torso_helper`,
  deliberately omitting the left hand bone to exercise partial-humanoid handling) and 3 frames
  (rest, posed arm-raise / knee-lift / intermediate-node twist, recovery).

See [`docs/CUSTOM-SKELETON-MAPPING.md`](../../docs/CUSTOM-SKELETON-MAPPING.md) for the mapping
schema and adapter usage.
