# three-vrm playback check

Plays every committed `.vrma` file in `@pixiv/three-vrm` 3.7.0 through
`@pixiv/three-vrm-animation`'s own VRM Animation importer (`createVRMAnimationClip`) and
compares every frame's humanoid joint positions with the sibling `.expected.json` file. It fails
when the worst joint error exceeds `1e-5` m. Meshes and textures are stripped from the avatar, so
the check runs in plain Node with no browser or WebGL.

```sh
cd tools/three-vrm-check
npm ci
node check.mjs
```

The script finds the clips from its own location, so it runs from any directory. It is a CI
step (`.github/workflows/ci.yml`, job `validate-exports`).
