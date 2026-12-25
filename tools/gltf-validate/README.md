# Khronos glTF validator

Validates every committed `.vrma` file in the repository with the Khronos glTF Validator and
fails on any error or warning. Meshes and textures are not in the `.vrma` files; the validator
checks the glTF 2.0 structure, accessors and the VRM Animation extension.

```sh
cd tools/gltf-validate
npm ci
node validate.mjs
```

The script finds the files from its own location, so it runs from any directory. It is a CI
step (`.github/workflows/ci.yml`, job `validate-exports`).
