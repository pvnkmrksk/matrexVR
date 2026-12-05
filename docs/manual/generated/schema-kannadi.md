# Kannadi schema fields

This atlas lists **1579 emitted property paths** from the current `kannadi` runtime/UI schema. It is generated from the actual bundled JSON rather than a second handwritten parameter list.

The schema default is a serialized type default, not a guarantee that it overrides an authored scene/prefab or a field retained by an in-place controller. Production loaders also enforce cross-field rules. A UI slider is a convenience range, not a runtime clamp. See [parameter semantics](../../configuration-reference.md) and [the exact emitted schema](schema-source.json).

Every field has a deep link and is indexed by the manual search. Array items use `[]` in their path. Nested pre/stimulus/post fields are listed where the schema emits them; repeated names in different phases are distinct paths.

## populationMode group

### `populationMode`

Kannadi multiplayer (Mirror) shows other tracked animals and their ring copies. Generated swarm (Swarm) supplies a private simulated or replayed population to each rig. Mixed shows a single shared generated swarm together with other tracked animals and their copies.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Mirror"` |
| `enum` | `["Mirror","Swarm","Mixed"]` |

## kannadiModelPath group

### `kannadiModelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

## objects group

### `objects`

Omitted, null or [] means environment-only flight/migration; sky and movement settings still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |

## objects[] group

### `objects[].enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `objects[].modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `objects[].animationClip`

Optional animation clip in the imported model. Leave blank to use its first clip.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `objects[].animationSpeed`

Model animation playback multiplier. 1 uses the model's authored timing; 0 freezes it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `objects[].enableCollider`

Generate or keep physics colliders on this stimulus object so walking/flying collision and spatial triggers interact with its geometry.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].groundOnTerrain`

Place this object on the active terrain at its X/Z position. Its configured Y becomes an extra height above terrain. Off uses the explicit world position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `objects[].type`

Built-in scene object or catalog prefab (for example VerticalBar, Sphere, Cylinder, tree01, or LocustBand_black). Overridden when a custom modelPath (.glb) is set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `objects[].position`

Cartesian 3D world coordinates {x, y, z} in scene units (cm in walking arenas, m on terrain). +Z is forward/North (0°), +X is right/East (+90°), +Y is up.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `objects[].position.radius`

Horizontal radius (in scene units: cm for walking arenas) of a cylindrical spatial decision zone, or radial distance in polar coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].position.angle`

Polar angle in degrees. Zero points along Unity +Z/north; positive 90 points +X/east. Positive yaw is clockwise from above.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].position.height`

Vertical height in scene units (for cylindrical zones or polar object elevation).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].position.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].position.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].position.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].material`

Optional registered Unity material name from the scene catalog (leave blank to keep the object's default material or use appearance overrides).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `objects[].appearance`

Non-destructive visual material override (albedo color tint, unlit shading, brightness) applied on top of built-in prefabs or imported .glb assets.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `objects[].appearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].appearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `objects[].appearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `objects[].appearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `objects[].appearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `objects[].appearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `objects[].appearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `objects[].appearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `objects[].appearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `objects[].appearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `objects[].appearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `objects[].appearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `objects[].appearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `objects[].scale`

3D object scale {x, y, z}. For a built-in Cylinder or VerticalBar in a walking Choice arena, x/z set width (cm) and y sets height. Omitted scale defaults to (1, 1, 1).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `objects[].scale.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].scale.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].scale.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].rotation`

Explicit 3D orientation {x, y, z} in Euler degrees. When all three axes are provided, overrides scalar yaw (mu).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `objects[].rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].flip`

Mirror the object horizontally by negating its local X scale.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].speed`

cm/s on LocustMover/band movement components; example 2.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `objects[].mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `objects[].visualAngleDegrees`

Angular size for prefabs with ScaleWithDistance; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].meanBlueA`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].meanBlueB`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].switchInterval`

Color switching period, seconds; set positive for switching.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].numberOfInstances`

Band population; example 32.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `objects[].spawnLengthX`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].spawnLengthZ`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].gridType`

Spatial arrangement for locust band instances: 0 = Hexagonal lattice, 1 = Rectangular (Manhattan) grid, 2 = Uniform random placement.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Hexagonal"` |
| `enum` | `["Hexagonal","Manhattan","Random",0,1,2]` |

### `objects[].kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `objects[].visibleOffDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].visibleOnDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].lockBoundaryWithAnimalPosition`

Translate band boundary with tracked animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].lockAgentWithAnimalPosition`

Translate agents with their parent animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].prioritizeNumbers`

Prefer requested count over geometric grid filling.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `objects[].hexRadius`

Band grid spacing parameter in world units; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].sectionLengthZ`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].sectionLengthX`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `objects[].rotationAngle`

Band layout rotation in degrees.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## sun group

### `sun`

Optional directional sunlight. Configure brightness, color and angle; position does not affect directional lighting. Omitted preserves the scene’s authored sun.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `sun.enabled`

Enable the directional sun. Disabled settings stay in this configuration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `sun.intensity`

Brightness of the directional sun. Zero gives no direct illumination.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |

### `sun.color`

Sunlight color. Choose a color or enter its hexadecimal RGB value.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `sun.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `sun.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `sun.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `sun.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `sun.rotation`

Sun direction as X/Y/Z Euler angles in degrees. Position does not affect directional lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 50.0,
  "y": 330.0,
  "z": 0.0
}
```

</details>

### `sun.rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `sun.rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `sun.rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

## headingReference group

### `headingReference`

Measure each animal’s circular mean virtual yaw over an observation window. Save it for later heading-aligned presentations. Observation cannot extend the scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `headingReference.enabled`

Enable per-rig virtual-yaw circular observation.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `headingReference.windowSeconds`

Requested heading-observation window in seconds. The scene or phase duration is the hard limit; an oversized window is shortened for execution while JSON stays unchanged.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `180.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":600.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `headingReference.startOffsetSeconds`

Seconds to wait after the scene/phase starts before observing yaw. Must leave some time before the presentation ends.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |

### `headingReference.measureDuringPresentation`

Retained legacy setting. Observation now fits within the configured scene duration; it never extends a scene. False still permits spawners to reapply the completed reference.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `headingReference.saveAs`

Save this mean separately for each VR, for later swarm.headingReferenceId. Cleared at restart and each sequence loop.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

## resetPositionOnStart group

### `resetPositionOnStart`

Apply the configured initial position when this experiment begins. When disabled, retain the current position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

## resetRotationOnStart group

### `resetRotationOnStart`

Apply the initial orientation when this experiment begins. When disabled, retain the current orientation unless the experiment requests randomization.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

## randomInitialRotation group

### `randomInitialRotation`

Sample a random starting yaw at the start of the trial so directional preferences are not confounded with arena coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

## initialHeadingDistribution group

### `initialHeadingDistribution`

Random starting yaw for Swarm/Kannadi. Cardinal independently samples 0, 90, 180 or 270 degrees for each rig; Continuous preserves the historical 0–360 degree draw. Used only when random rotation and reset rotation are enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Continuous"` |
| `enum` | `["Continuous","Cardinal",0,1]` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[true]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

## uniformSkyColor group

### `uniformSkyColor`

Uniform sky background with RGB channels in 0–1. Replaces the Milky Way when the sky configuration requests a uniform background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `uniformSkyColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `uniformSkyColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `uniformSkyColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `uniformSkyColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

## groundAppearance group

### `groundAppearance`

Ground surface preset (Sand or Grass) or custom texture material settings for open-arena walking locust and ant experiments.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `groundAppearance.texture`

Ground surface preset for open walking arenas: Default (scene material), Sand, Grass, or Custom image.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"SceneDefault"` |
| `enum` | `["SceneDefault","Sand","Grass","Custom",0,1,2,3]` |

### `groundAppearance.groundTexturePath`

PNG or JPEG path relative to the configuration folder, or an absolute path. The file is archived for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `groundAppearance.tilingX`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `groundAppearance.tilingY`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

## initialHeadingSeed group

### `initialHeadingSeed`

Optional seed for matching randomized per-rig headings across conditions within each sequence cycle. Headings are resampled when the cycle repeats.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

## numberOfRings group

### `numberOfRings`

Extra hexagonal rings of copies that follow each tracked animal. Zero shows only its central body. One gives seven bodies per visible peer; two give nineteen.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

## hexRadius group

### `hexRadius`

Scale of the spacing between ring copies. The periodic arena can wrap these copies back into view.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## spacing group

### `spacing`

Legacy alias, overridden by hexRadius.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## mirrorSpawn group

### `mirrorSpawn`

Optional layout for tracked animals. Grid places rigs in index order and spreads their headings over 360 degrees. Random samples each pose in the spawn area. Shared initial position sets the center; explicit per-rig poses override the layout. The position and rotation reset switches still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `mirrorSpawn.layout`

Spatial arrangement of tracked animals inside the start area: Grid spreads rigs and headings evenly; Random samples independent poses.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Grid"` |
| `enum` | `["Random","Grid",0,1]` |

### `mirrorSpawn.width`

Full X width of the tracked start area. Must fit inside the periodic X length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `mirrorSpawn.depth`

Full Z depth of the tracked start area. Must fit inside the periodic Z length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

## avatarCopyOffsets group

### `avatarCopyOffsets`

Ordered X/Z offsets active for this step. Each tracked locust has a central avatar at zero plus one copy per offset. Keep earlier offsets in the same order when appending copies.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

## avatarCopyOffsets[] group

### `avatarCopyOffsets[].x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `avatarCopyOffsets[].y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `avatarCopyOffsets[].z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## seamlessPeriodicView group

### `seamlessPeriodicView`

Draw periodic images of locusts across arena borders in each rig's view. The viewing range and recorded populations stay the same.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

## hideInactiveAnimals group

### `hideInactiveAnimals`

Show a tracked animal and its copies only while its tracker is sending fresh poses. A tracker can go one second without a pose before its animal is hidden.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

## hideStationaryAnimals group

### `hideStationaryAnimals`

Show a tracked animal and its copies after one continuous second above the animation speed threshold. Hide them after one continuous second below 80% of that threshold. The visibility rule uses smoothed horizontal speed.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

## kannadiTilePrefab group

### `kannadiTilePrefab`

Catalog name, e.g. SimulatedLocust or LocustBand_black. Catalog is a build-safe Resources asset.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

## skyboxPath group

### `skyboxPath`

Equirectangular 360° panorama image path (2:1 aspect ratio, PNG/JPG/EXR/HDR) relative to StreamingAssets or imported into Skyboxes/. Takes precedence over nightSky when set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

## nightSky group

### `nightSky`

Generated astronomical sky and RunData archive, with the same location/time settings as Swarm. Used when skyboxPath is empty. Omitted/disabled restores the scene background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `nightSky.enabled`

Render the astronomical night sky using the configured location and time. Disabled sky settings are retained in the file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `nightSky.latitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `47.6896` |
| `minimum` | `-90` |
| `maximum` | `90` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `nightSky.longitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `9.1881` |
| `minimum` | `-180` |
| `maximum` | `180` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `nightSky.timeZoneId`

Optional legacy/advanced named-zone input for automatic daylight saving. Fallback is Europe/Berlin when no offset is supplied (Konstanz default). Coordinates do not infer a zone. Berlin and Sydney have cross-platform Windows aliases. No zone ID is required when supplying utcOffsetHours.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Europe/Berlin"` |

### `nightSky.utcOffsetHours`

Preferred fixed offset east of UTC, e.g. 11, -5, 5.5, or 5.75. Range −14…+14 in whole-minute increments. Overrides any named zone; no seasonal rules. Active Adaminaby config uses 11.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |

### `nightSky.utcOffsetMinutes`

Legacy equivalent, e.g. 660 for UTC+11. Use either hours or minutes, not both.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `nightSky.date`

Optional yyyy-MM-dd; omitted means today's date in the selected zone.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `nightSky.localTime`

Default "now"; omitted, null or blank also means now. Otherwise "22:30", "22:30:15", or "22:30:15.125" starts at that exact local time on date (or today).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"now"` |

### `nightSky.advanceWithRealTime`

true: advances from the resolved start using an unscaled monotonic clock. False freezes the sampled sky.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `nightSky.updateIntervalMinutes`

30; integer 1…60. Regenerates and archives a panorama each interval. The image is static between updates.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `30` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `nightSky.roundToInterval`

false: exact starting instant, then start+30 minutes, start+60 minutes, etc. Opt into true for nearest UTC interval, ties forward; this can round an explicitly supplied time.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `nightSky.northYawDegrees`

0: north +Z, east +X, zenith +Y. Positive yaw rotates north toward +X. Calibrate against the physical arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `nightSky.skyEulerOffset`

3D celestial orientation offset {x, y, z} in degrees applied to the rendered sky sphere (for tilted arenas or custom celestial pole experiments).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `nightSky.skyEulerOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `nightSky.skyEulerOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `nightSky.skyEulerOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `nightSky.exposure`

1; linear-source multiplier in (0,100], before clipping and conversion to 8-bit sRGB.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `nightSky.faintDetailCutoff`

0 preserves all source detail. Range 0…1; active preview uses 0.15 to suppress faint texture detail. Pixels at/below the cutoff are black, those at twice the cutoff or above are unchanged, with a smooth fade between, measured on the maximum linear source RGB channel before exposure. Not a magnitude or Bortle scale.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `nightSky.maskBelowHorizon`

true: black below zero altitude. False shows the whole celestial sphere. Scene geometry can still occlude it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `nightSky.horizonMaskDegrees`

Elevation cutoff angle in degrees for sky masking (0° masks below the mathematical horizon; positive values mask higher above the horizon, negative values reveal below).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-90` |
| `maximum` | `90` |

### `nightSky.imageWidth`

4096; also accepts 2048 or 1024. Height is half width.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `4096` |
| `enum` | `[1024,2048,4096]` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

## windSpeed group

### `windSpeed`

Nonnegative world units/s, independent of FicTrac position gain. Zero disables drift.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":20.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

## windDirection group

### `windDirection`

Degrees wind comes FROM: 0 from +Z, 90 from +X. Motion is opposite.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

## aglHeight group

### `aglHeight`

Target height above ground level (AGL) in scene units (metres on terrain). Set positive to regulate flight altitude over hills; set 0 to disable altitude regulation.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

## groundLayerMask group

### `groundLayerMask`

Unity physics layer bitmask used to find terrain below the flying animal for altitude control. -1 includes every layer. Use a mask containing your ground/terrain layers; it is not a distance.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

## autopilotEnabled group

### `autopilotEnabled`

Move continuously forward while the animal controls steering through closed loop orientation. Default depends on the experiment; flying templates enable it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

## autopilotSpeed group

### `autopilotSpeed`

Forward autopilot speed in scene units per second: m/s on terrain, cm/s for walking. Applies when autopilot is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10.0` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"autopilotEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

## backgroundColor group

### `backgroundColor`

Solid camera background color {r, g, b, a} with normalized 0–1 channels. Null retains the scene camera's default background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `backgroundColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `backgroundColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `backgroundColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `backgroundColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

## vrConfigs group

### `vrConfigs`

Optional per-rig pose/gain overrides below.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

## vrConfigs[] group

### `vrConfigs[].vrIndex`

One-based animal rig index. VR1 is index 1, VR10 is index 10. The system configuration determines which rigs exist.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `vrConfigs[].initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `vrConfigs[].initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `vrConfigs[].initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `vrConfigs[].initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `vrConfigs[].initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `vrConfigs[].initialRotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `vrConfigs[].initialRotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `vrConfigs[].initialRotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `vrConfigs[].watchIndex`

One-based target animal rig index in Kannadi. Omit to see other configured animals; select the same index for self mirrors with the central copy omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `vrConfigs[].closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `vrConfigs[].closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

## closedLoopPosition group

### `closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

## closedLoopOrientation group

### `closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

## modelPath group

### `modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

## targetSizeMeters group

### `targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## modelAppearance group

### `modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

## trajectoryFile group

### `trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

## playback group

### `playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `playback.periodicBoundary`

Wrap recorded trajectories within their playback volume. Leave this off when continuing tracks beyond their last recorded sample.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

## worldUnitsPerMetre group

### `worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## nearClipMetres group

### `nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## farClipMetres group

### `farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## useHeadingReference group

### `useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

## headingReferenceId group

### `headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

## directionDistribution group

### `directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

## spawnRelativeToAnimal group

### `spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

## followAnimalPosition group

### `followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

## numberOfLocusts group

### `numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

## agentCount group

### `agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

## density group

### `density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## spawnType group

### `spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

## spawnAreaSize group

### `spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

## mu group

### `mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

## kappa group

### `kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

## locustSpeed group

### `locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

## locustSpeedStdDev group

### `locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

## agentSpeed group

### `agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

## agentSpeedStdDev group

### `agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

## locoSpeed group

### `locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

## agentGroups group

### `agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

## agentGroups[] group

### `agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

## volumeHalfExtentMetres group

### `volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

## preserveBoundaryOvershoot group

### `preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

## dimension group

### `dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

## spawnCenter group

### `spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## spawnVolumeSize group

### `spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## muElevation group

### `muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

## kappaElevation group

### `kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

## boundaryHeight group

### `boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

## wrapY group

### `wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

## agentVisual group

### `agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

## bogongVisual group

### `bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `bogongVisual.shape`

Dot draws a sphere-like patch. Moth draws a cigar body and one coupled wing pair with simple GPU flapping.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `bogongVisual.sizeMode`

World uses normal perspective: agents become smaller with distance. Angular maintains the specified angular diameter independently of distance.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `bogongVisual.size`

Diameter of a Dot in scene units when sizeMode is World. Moth uses physical body/wing dimensions instead.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `bogongVisual.color`

Normalized moth albedo RGB (0–1) and optional alpha. Rendering reduces effective contrast when the projected moth is smaller than a pixel.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

## periodicBoundary group

### `periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

## boundaryLengthX group

### `boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

## boundaryLengthZ group

### `boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

## animateOnMove group

### `animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

## animationSpeedThreshold group

### `animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

## initialPosition group

### `initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"property":"resetPositionOnStart","oneOf":[true]}`. This governs the form, not removal of stored values.

### `initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## initialRotation group

### `initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[false]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

### `initialRotation.x`

Initial Euler pitch about Unity +X, in degrees.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `initialRotation.y`

Initial Euler yaw about Unity +Y, in degrees. 0 faces +Z/north; +90 faces +X/east. Positive yaw is clockwise from above.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `initialRotation.z`

Initial Euler roll about Unity +Z, in degrees.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## title group

### `title`

Optional human-readable experiment or paradigm name. The file path remains visible separately.

| Contract | Emitted value |
| --- | --- |
| Type | `string` |
| Required by parent schema | No |
| Default | `""` |

## comments group

### `comments`

Optional notes retained in this configuration and the run archive.

| Contract | Emitted value |
| --- | --- |
| Type | `string` |
| Required by parent schema | No |
| Default | `""` |

## nearClipPlane group

### `nearClipPlane`

Optional rig camera near clip plane override (e.g. 0.05 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

## farClipPlane group

### `farClipPlane`

Optional rig camera far clip plane override (e.g. 65000 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

## panoramaRotationDegrees group

### `panoramaRotationDegrees`

Rotate an imported panorama horizontally. Zero preserves its original orientation; 360 is one complete turn.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0` |
| UI unit label | degrees |
| `minimum` | `0` |
| `maximum` | `360` |

## visibilityMatrix group

### `visibilityMatrix`

Rows are observers VR1–VR16; columns are the VR population layers they see. The matrix changes no ground, sky, or private Choice-object layers. Disabled preserves the normal scene visibility.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "enabled": false,
  "rows": [
    [
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false
    ]
  ]
}
```

</details>

### `visibilityMatrix.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `visibilityMatrix.rows`

Boolean N×N observer-by-target visibility matrix where rows[observer][target] controls whether observer VR sees target VR's population.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |
| `maxItems` | `16` |

## autoTrimSettings group

### `autoTrimSettings`

Per-rig flight classification and automatic yaw-bias compensation. These settings apply while auto-trim is enabled for the sequence block.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `autoTrimSettings.windowSeconds`

Qualified L−R sampling window for yaw-bias compensation, in seconds. It can grow toward maxWindowSeconds when noise-aware trimming needs more data.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `15.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `autoTrimSettings.maxWindowSeconds`

Maximum yaw-trim observation window in seconds. Used by noise-aware compensation.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `120.0` |
| UI unit label | seconds |

### `autoTrimSettings.centerStatistic`

mean removes expected heading drift; median retains median centering.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"mean"` |
| `enum` | `["mean","median"]` |

### `autoTrimSettings.noiseAware`

Extend measurements and suppress corrections within the approximate noise band.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `autoTrimSettings.flightWindowSeconds`

0.2–30 s raw-signal variance window.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":0.2,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `autoTrimSettings.flightCheckEnabled`

Set false to bypass nonflight while retaining measured flight status.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `autoTrimSettings.flightVarianceThreshold`

0–1,000,000 rad²; entry requires variance strictly above it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `autoTrimSettings.flightConfirmationSeconds`

0–30 s continuously above entry threshold before declaring flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | seconds |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `autoTrimSettings.flightVarianceHysteresis`

0–1 multiplier of entry threshold for exiting flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `autoTrimSettings.updateIntervalSeconds`

0.1–60 s between center evaluations.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| UI unit label | seconds |

### `autoTrimSettings.aggressiveness`

0.001–1 fraction of selected residual removed per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI soft slider range | `{"min":0.001,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `autoTrimSettings.maxStepRadians`

0.000001–10 rad maximum DC change per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

### `autoTrimSettings.maxOffsetRadians`

0.000001–10 rad maximum absolute automatic offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI soft slider range | `{"min":0.01,"max":2.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `autoTrimSettings.settleSeconds`

0–300 s adaptation time after corrections or gain/manual-offset changes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `3.0` |
| UI unit label | seconds |

### `autoTrimSettings.toleranceDegPerSecond`

0–1,000,000 deg/s effective center tolerance after gain.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

## preStimulus group

### `preStimulus`

Optional phase before the main stimulus. It retains its own duration, movement, sky and stimulus settings when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `preStimulus.populationMode`

Kannadi multiplayer (Mirror) shows other tracked animals and their ring copies. Generated swarm (Swarm) supplies a private simulated or replayed population to each rig. Mixed shows a single shared generated swarm together with other tracked animals and their copies.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Mirror"` |
| `enum` | `["Mirror","Swarm","Mixed"]` |

### `preStimulus.kannadiModelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.objects`

Omitted, null or [] means environment-only flight/migration; sky and movement settings still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |

### `preStimulus.objects[].enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.objects[].modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.objects[].animationClip`

Optional animation clip in the imported model. Leave blank to use its first clip.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.objects[].animationSpeed`

Model animation playback multiplier. 1 uses the model's authored timing; 0 freezes it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.objects[].enableCollider`

Generate or keep physics colliders on this stimulus object so walking/flying collision and spatial triggers interact with its geometry.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].groundOnTerrain`

Place this object on the active terrain at its X/Z position. Its configured Y becomes an extra height above terrain. Off uses the explicit world position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.objects[].type`

Built-in scene object or catalog prefab (for example VerticalBar, Sphere, Cylinder, tree01, or LocustBand_black). Overridden when a custom modelPath (.glb) is set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.objects[].position`

Cartesian 3D world coordinates {x, y, z} in scene units (cm in walking arenas, m on terrain). +Z is forward/North (0°), +X is right/East (+90°), +Y is up.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.objects[].position.radius`

Horizontal radius (in scene units: cm for walking arenas) of a cylindrical spatial decision zone, or radial distance in polar coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].position.angle`

Polar angle in degrees. Zero points along Unity +Z/north; positive 90 points +X/east. Positive yaw is clockwise from above.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].position.height`

Vertical height in scene units (for cylindrical zones or polar object elevation).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].position.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].position.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].position.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].material`

Optional registered Unity material name from the scene catalog (leave blank to keep the object's default material or use appearance overrides).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.objects[].appearance`

Non-destructive visual material override (albedo color tint, unlit shading, brightness) applied on top of built-in prefabs or imported .glb assets.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.objects[].appearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].appearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `preStimulus.objects[].appearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.objects[].appearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.objects[].appearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.objects[].appearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.objects[].appearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.objects[].appearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `preStimulus.objects[].appearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `preStimulus.objects[].appearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.objects[].appearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.objects[].appearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.objects[].appearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.objects[].scale`

3D object scale {x, y, z}. For a built-in Cylinder or VerticalBar in a walking Choice arena, x/z set width (cm) and y sets height. Omitted scale defaults to (1, 1, 1).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.objects[].scale.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].scale.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].scale.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].rotation`

Explicit 3D orientation {x, y, z} in Euler degrees. When all three axes are provided, overrides scalar yaw (mu).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.objects[].rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].flip`

Mirror the object horizontally by negating its local X scale.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].speed`

cm/s on LocustMover/band movement components; example 2.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.objects[].mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.objects[].visualAngleDegrees`

Angular size for prefabs with ScaleWithDistance; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].meanBlueA`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].meanBlueB`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].switchInterval`

Color switching period, seconds; set positive for switching.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].numberOfInstances`

Band population; example 32.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `preStimulus.objects[].spawnLengthX`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].spawnLengthZ`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].gridType`

Spatial arrangement for locust band instances: 0 = Hexagonal lattice, 1 = Rectangular (Manhattan) grid, 2 = Uniform random placement.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Hexagonal"` |
| `enum` | `["Hexagonal","Manhattan","Random",0,1,2]` |

### `preStimulus.objects[].kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.objects[].visibleOffDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].visibleOnDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].lockBoundaryWithAnimalPosition`

Translate band boundary with tracked animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].lockAgentWithAnimalPosition`

Translate agents with their parent animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].prioritizeNumbers`

Prefer requested count over geometric grid filling.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.objects[].hexRadius`

Band grid spacing parameter in world units; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].sectionLengthZ`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].sectionLengthX`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.objects[].rotationAngle`

Band layout rotation in degrees.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.sun`

Optional directional sunlight. Configure brightness, color and angle; position does not affect directional lighting. Omitted preserves the scene’s authored sun.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `preStimulus.sun.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.sun.intensity`

Brightness of the directional sun. Zero gives no direct illumination.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.sun.color`

Sunlight color. Choose a color or enter its hexadecimal RGB value.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `preStimulus.sun.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.sun.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.sun.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.sun.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.sun.rotation`

Sun direction as X/Y/Z Euler angles in degrees. Position does not affect directional lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 50.0,
  "y": 330.0,
  "z": 0.0
}
```

</details>

### `preStimulus.sun.rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `preStimulus.sun.rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `preStimulus.sun.rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `preStimulus.headingReference`

Measure each animal’s circular mean virtual yaw over an observation window. Save it for later heading-aligned presentations. Observation cannot extend the scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `preStimulus.headingReference.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.headingReference.windowSeconds`

Positive finite observation window, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `180.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":600.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.headingReference.startOffsetSeconds`

Nonnegative finite delay after configuration, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |

### `preStimulus.headingReference.measureDuringPresentation`

Retained legacy setting. Observation now fits within the configured scene duration; it never extends a scene. False still permits spawners to reapply the completed reference.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.headingReference.saveAs`

Save this mean separately for each VR, for later swarm.headingReferenceId. Cleared at restart and each sequence loop.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.resetPositionOnStart`

Apply the configured initial position when this experiment begins. When disabled, retain the current position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.resetRotationOnStart`

Apply the initial orientation when this experiment begins. When disabled, retain the current orientation unless the experiment requests randomization.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.randomInitialRotation`

Sample a random starting yaw at the start of the trial so directional preferences are not confounded with arena coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.initialHeadingDistribution`

Random starting yaw for Swarm/Kannadi. Cardinal independently samples 0, 90, 180 or 270 degrees for each rig; Continuous preserves the historical 0–360 degree draw. Used only when random rotation and reset rotation are enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Continuous"` |
| `enum` | `["Continuous","Cardinal",0,1]` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[true]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

### `preStimulus.uniformSkyColor`

Uniform sky background with RGB channels in 0–1. Replaces the Milky Way when the sky configuration requests a uniform background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.uniformSkyColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.uniformSkyColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.uniformSkyColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.uniformSkyColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.groundAppearance`

Ground surface preset (Sand or Grass) or custom texture material settings for open-arena walking locust and ant experiments.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.groundAppearance.texture`

Ground surface preset for open walking arenas: Default (scene material), Sand, Grass, or Custom image.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"SceneDefault"` |
| `enum` | `["SceneDefault","Sand","Grass","Custom",0,1,2,3]` |

### `preStimulus.groundAppearance.groundTexturePath`

PNG or JPEG path relative to the configuration folder, or an absolute path. The file is archived for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.groundAppearance.tilingX`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.groundAppearance.tilingY`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.initialHeadingSeed`

Optional seed for matching randomized per-rig headings across conditions within each sequence cycle. Headings are resampled when the cycle repeats.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `preStimulus.numberOfRings`

Extra hexagonal rings of copies that follow each tracked animal. Zero shows only its central body. One gives seven bodies per visible peer; two give nineteen.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.hexRadius`

Scale of the spacing between ring copies. The periodic arena can wrap these copies back into view.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.spacing`

Legacy alias, overridden by hexRadius.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.mirrorSpawn`

Optional layout for tracked animals. Grid places rigs in index order and spreads their headings over 360 degrees. Random samples each pose in the spawn area. Shared initial position sets the center; explicit per-rig poses override the layout. The position and rotation reset switches still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.mirrorSpawn.layout`

Spatial arrangement of tracked animals inside the start area: Grid spreads rigs and headings evenly; Random samples independent poses.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Grid"` |
| `enum` | `["Random","Grid",0,1]` |

### `preStimulus.mirrorSpawn.width`

Full X width of the tracked start area. Must fit inside the periodic X length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.mirrorSpawn.depth`

Full Z depth of the tracked start area. Must fit inside the periodic Z length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.avatarCopyOffsets`

Ordered X/Z offsets active for this step. Each tracked locust has a central avatar at zero plus one copy per offset. Keep earlier offsets in the same order when appending copies.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

### `preStimulus.avatarCopyOffsets[].x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.avatarCopyOffsets[].y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.avatarCopyOffsets[].z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.seamlessPeriodicView`

Draw periodic images of locusts across arena borders in each rig's view. The viewing range and recorded populations stay the same.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

### `preStimulus.hideInactiveAnimals`

Show a tracked animal and its copies only while its tracker is sending fresh poses. A tracker can go one second without a pose before its animal is hidden.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

### `preStimulus.hideStationaryAnimals`

Show a tracked animal and its copies after one continuous second above the animation speed threshold. Hide them after one continuous second below 80% of that threshold. The visibility rule uses smoothed horizontal speed.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

### `preStimulus.kannadiTilePrefab`

Catalog name, e.g. SimulatedLocust or LocustBand_black. Catalog is a build-safe Resources asset.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.skyboxPath`

Equirectangular 360° panorama image path (2:1 aspect ratio, PNG/JPG/EXR/HDR) relative to StreamingAssets or imported into Skyboxes/. Takes precedence over nightSky when set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.nightSky`

Generated astronomical sky and RunData archive, with the same location/time settings as Swarm. Used when skyboxPath is empty. Omitted/disabled restores the scene background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.nightSky.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.nightSky.latitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `47.6896` |
| `minimum` | `-90` |
| `maximum` | `90` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.nightSky.longitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `9.1881` |
| `minimum` | `-180` |
| `maximum` | `180` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.nightSky.timeZoneId`

Optional legacy/advanced named-zone input for automatic daylight saving. Fallback is Europe/Berlin when no offset is supplied (Konstanz default). Coordinates do not infer a zone. Berlin and Sydney have cross-platform Windows aliases. No zone ID is required when supplying utcOffsetHours.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Europe/Berlin"` |

### `preStimulus.nightSky.utcOffsetHours`

Preferred fixed offset east of UTC, e.g. 11, -5, 5.5, or 5.75. Range −14…+14 in whole-minute increments. Overrides any named zone; no seasonal rules. Active Adaminaby config uses 11.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.nightSky.utcOffsetMinutes`

Legacy equivalent, e.g. 660 for UTC+11. Use either hours or minutes, not both.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `preStimulus.nightSky.date`

Optional yyyy-MM-dd; omitted means today's date in the selected zone.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.nightSky.localTime`

Default "now"; omitted, null or blank also means now. Otherwise "22:30", "22:30:15", or "22:30:15.125" starts at that exact local time on date (or today).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"now"` |

### `preStimulus.nightSky.advanceWithRealTime`

true: advances from the resolved start using an unscaled monotonic clock. False freezes the sampled sky.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.nightSky.updateIntervalMinutes`

30; integer 1…60. Regenerates and archives a panorama each interval. The image is static between updates.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `30` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `preStimulus.nightSky.roundToInterval`

false: exact starting instant, then start+30 minutes, start+60 minutes, etc. Opt into true for nearest UTC interval, ties forward; this can round an explicitly supplied time.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.nightSky.northYawDegrees`

0: north +Z, east +X, zenith +Y. Positive yaw rotates north toward +X. Calibrate against the physical arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.nightSky.skyEulerOffset`

3D celestial orientation offset {x, y, z} in degrees applied to the rendered sky sphere (for tilted arenas or custom celestial pole experiments).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.nightSky.skyEulerOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.nightSky.skyEulerOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.nightSky.skyEulerOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.nightSky.exposure`

1; linear-source multiplier in (0,100], before clipping and conversion to 8-bit sRGB.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.nightSky.faintDetailCutoff`

0 preserves all source detail. Range 0…1; active preview uses 0.15 to suppress faint texture detail. Pixels at/below the cutoff are black, those at twice the cutoff or above are unchanged, with a smooth fade between, measured on the maximum linear source RGB channel before exposure. Not a magnitude or Bortle scale.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.nightSky.maskBelowHorizon`

true: black below zero altitude. False shows the whole celestial sphere. Scene geometry can still occlude it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.nightSky.horizonMaskDegrees`

Elevation cutoff angle in degrees for sky masking (0° masks below the mathematical horizon; positive values mask higher above the horizon, negative values reveal below).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-90` |
| `maximum` | `90` |

### `preStimulus.nightSky.imageWidth`

4096; also accepts 2048 or 1024. Height is half width.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `4096` |
| `enum` | `[1024,2048,4096]` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `preStimulus.windSpeed`

Nonnegative world units/s, independent of FicTrac position gain. Zero disables drift.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":20.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.windDirection`

Degrees wind comes FROM: 0 from +Z, 90 from +X. Motion is opposite.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.aglHeight`

Target height above ground level (AGL) in scene units (metres on terrain). Set positive to regulate flight altitude over hills; set 0 to disable altitude regulation.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.groundLayerMask`

Unity physics layer bitmask used to find terrain below the flying animal for altitude control. -1 includes every layer. Use a mask containing your ground/terrain layers; it is not a distance.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `preStimulus.autopilotEnabled`

Move continuously forward while the animal controls steering through closed loop orientation. Default depends on the experiment; flying templates enable it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.autopilotSpeed`

Forward autopilot speed in scene units per second: m/s on terrain, cm/s for walking. Applies when autopilot is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10.0` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"autopilotEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.backgroundColor`

Solid camera background color {r, g, b, a} with normalized 0–1 channels. Null retains the scene camera's default background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.backgroundColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.backgroundColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.backgroundColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.backgroundColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.vrConfigs`

Optional per-rig pose/gain overrides below.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.vrConfigs[].vrIndex`

One-based animal rig index. VR1 is index 1, VR10 is index 10. The system configuration determines which rigs exist.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `preStimulus.vrConfigs[].initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.vrConfigs[].initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.vrConfigs[].initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.vrConfigs[].initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.vrConfigs[].initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.vrConfigs[].initialRotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.vrConfigs[].initialRotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.vrConfigs[].initialRotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.vrConfigs[].watchIndex`

One-based target animal rig index in Kannadi. Omit to see other configured animals; select the same index for self mirrors with the central copy omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `preStimulus.vrConfigs[].closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.vrConfigs[].closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `preStimulus.modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `preStimulus.modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `preStimulus.modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `preStimulus.playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.playback.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

### `preStimulus.spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

### `preStimulus.spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

### `preStimulus.agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `preStimulus.agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `preStimulus.agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

### `preStimulus.volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

### `preStimulus.spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

### `preStimulus.bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `preStimulus.bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.sizeMode`

Physical distance scaling, or Angular for constant apparent nominal body length.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `preStimulus.bogongVisual.size`

Legacy scalar size field retained for compatibility; prefer explicit trigger.size or trigger.boxSize for spatial trigger zones, or bogongVisual.size for dot diameter.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `preStimulus.bogongVisual.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `preStimulus.bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"property":"resetPositionOnStart","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[false]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

### `preStimulus.initialRotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.initialRotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.initialRotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.nearClipPlane`

Optional rig camera near clip plane override (e.g. 0.05 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

### `preStimulus.farClipPlane`

Optional rig camera far clip plane override (e.g. 65000 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

### `preStimulus.panoramaRotationDegrees`

Rotate an imported panorama horizontally. Zero preserves its original orientation; 360 is one complete turn.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0` |
| UI unit label | degrees |
| `minimum` | `0` |
| `maximum` | `360` |

### `preStimulus.visibilityMatrix`

Rows are observers VR1–VR16; columns are the VR population layers they see. The matrix changes no ground, sky, or private Choice-object layers. Disabled preserves the normal scene visibility.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "enabled": false,
  "rows": [
    [
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false
    ]
  ]
}
```

</details>

### `preStimulus.visibilityMatrix.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.visibilityMatrix.rows`

Boolean N×N observer-by-target visibility matrix where rows[observer][target] controls whether observer VR sees target VR's population.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |
| `maxItems` | `16` |

### `preStimulus.autoTrimSettings`

Per-rig flight classification and automatic yaw-bias compensation. These settings apply while auto-trim is enabled for the sequence block.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `preStimulus.autoTrimSettings.windowSeconds`

Positive finite observation window, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `15.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.autoTrimSettings.maxWindowSeconds`

1–300 s maximum noise-verification window, at least the initial window in effect.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `120.0` |
| UI unit label | seconds |

### `preStimulus.autoTrimSettings.centerStatistic`

mean removes expected heading drift; median retains median centering.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"mean"` |
| `enum` | `["mean","median"]` |

### `preStimulus.autoTrimSettings.noiseAware`

Extend measurements and suppress corrections within the approximate noise band.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.autoTrimSettings.flightWindowSeconds`

0.2–30 s raw-signal variance window.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":0.2,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.autoTrimSettings.flightCheckEnabled`

Set false to bypass nonflight while retaining measured flight status.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.autoTrimSettings.flightVarianceThreshold`

0–1,000,000 rad²; entry requires variance strictly above it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.autoTrimSettings.flightConfirmationSeconds`

0–30 s continuously above entry threshold before declaring flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | seconds |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.autoTrimSettings.flightVarianceHysteresis`

0–1 multiplier of entry threshold for exiting flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.autoTrimSettings.updateIntervalSeconds`

0.1–60 s between center evaluations.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| UI unit label | seconds |

### `preStimulus.autoTrimSettings.aggressiveness`

0.001–1 fraction of selected residual removed per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI soft slider range | `{"min":0.001,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.autoTrimSettings.maxStepRadians`

0.000001–10 rad maximum DC change per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

### `preStimulus.autoTrimSettings.maxOffsetRadians`

0.000001–10 rad maximum absolute automatic offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI soft slider range | `{"min":0.01,"max":2.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.autoTrimSettings.settleSeconds`

0–300 s adaptation time after corrections or gain/manual-offset changes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `3.0` |
| UI unit label | seconds |

### `preStimulus.autoTrimSettings.toleranceDegPerSecond`

0–1,000,000 deg/s effective center tolerance after gain.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

### `preStimulus.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.durationSeconds`

Duration of this phase, in seconds. Its clock takes priority over the heading observation window; oversized windows are shortened with a warning.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10` |
| UI unit label | seconds |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":1,"max":3600,"step":1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm`

Conspecific swarm stimulus. Contains population, size, direction, speed distribution, boundaries and optional recorded playback settings.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `preStimulus.swarm.modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.swarm.targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.swarm.modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.swarm.modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `preStimulus.swarm.modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.swarm.modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `preStimulus.swarm.modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `preStimulus.swarm.modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.swarm.modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.swarm.modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `preStimulus.swarm.modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.swarm.trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `preStimulus.swarm.playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.swarm.playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.swarm.playback.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.swarm.playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.swarm.playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.swarm.headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

### `preStimulus.swarm.spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.swarm.followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.swarm.numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

### `preStimulus.swarm.spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.swarm.mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

### `preStimulus.swarm.agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `preStimulus.swarm.agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `preStimulus.swarm.agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

### `preStimulus.swarm.volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

### `preStimulus.swarm.spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.swarm.spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `preStimulus.swarm.spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

### `preStimulus.swarm.bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `preStimulus.swarm.bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.sizeMode`

Physical distance scaling, or Angular for constant apparent nominal body length.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `preStimulus.swarm.bogongVisual.size`

Legacy scalar size field retained for compatibility; prefer explicit trigger.size or trigger.boxSize for spatial trigger zones, or bogongVisual.size for dot diameter.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `preStimulus.swarm.bogongVisual.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `preStimulus.swarm.bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `preStimulus.swarm.bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `preStimulus.swarm.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `preStimulus.swarm.boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.swarm.boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `preStimulus.swarm.animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `preStimulus.swarm.animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

## stimulus group

### `stimulus`

Main phase of this experiment. Duration, motion and stimuli are configured within this phase.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `stimulus.populationMode`

Kannadi multiplayer (Mirror) shows other tracked animals and their ring copies. Generated swarm (Swarm) supplies a private simulated or replayed population to each rig. Mixed shows a single shared generated swarm together with other tracked animals and their copies.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Mirror"` |
| `enum` | `["Mirror","Swarm","Mixed"]` |

### `stimulus.kannadiModelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.objects`

Omitted, null or [] means environment-only flight/migration; sky and movement settings still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |

### `stimulus.objects[].enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.objects[].modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.objects[].animationClip`

Optional animation clip in the imported model. Leave blank to use its first clip.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.objects[].animationSpeed`

Model animation playback multiplier. 1 uses the model's authored timing; 0 freezes it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.objects[].enableCollider`

Generate or keep physics colliders on this stimulus object so walking/flying collision and spatial triggers interact with its geometry.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].groundOnTerrain`

Place this object on the active terrain at its X/Z position. Its configured Y becomes an extra height above terrain. Off uses the explicit world position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.objects[].type`

Built-in scene object or catalog prefab (for example VerticalBar, Sphere, Cylinder, tree01, or LocustBand_black). Overridden when a custom modelPath (.glb) is set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.objects[].position`

Cartesian 3D world coordinates {x, y, z} in scene units (cm in walking arenas, m on terrain). +Z is forward/North (0°), +X is right/East (+90°), +Y is up.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.objects[].position.radius`

Horizontal radius (in scene units: cm for walking arenas) of a cylindrical spatial decision zone, or radial distance in polar coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].position.angle`

Polar angle in degrees. Zero points along Unity +Z/north; positive 90 points +X/east. Positive yaw is clockwise from above.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].position.height`

Vertical height in scene units (for cylindrical zones or polar object elevation).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].position.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].position.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].position.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].material`

Optional registered Unity material name from the scene catalog (leave blank to keep the object's default material or use appearance overrides).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.objects[].appearance`

Non-destructive visual material override (albedo color tint, unlit shading, brightness) applied on top of built-in prefabs or imported .glb assets.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.objects[].appearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].appearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `stimulus.objects[].appearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.objects[].appearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.objects[].appearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.objects[].appearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.objects[].appearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.objects[].appearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `stimulus.objects[].appearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `stimulus.objects[].appearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.objects[].appearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.objects[].appearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.objects[].appearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.objects[].scale`

3D object scale {x, y, z}. For a built-in Cylinder or VerticalBar in a walking Choice arena, x/z set width (cm) and y sets height. Omitted scale defaults to (1, 1, 1).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.objects[].scale.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].scale.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].scale.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].rotation`

Explicit 3D orientation {x, y, z} in Euler degrees. When all three axes are provided, overrides scalar yaw (mu).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.objects[].rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].flip`

Mirror the object horizontally by negating its local X scale.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].speed`

cm/s on LocustMover/band movement components; example 2.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.objects[].mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.objects[].visualAngleDegrees`

Angular size for prefabs with ScaleWithDistance; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].meanBlueA`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].meanBlueB`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].switchInterval`

Color switching period, seconds; set positive for switching.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].numberOfInstances`

Band population; example 32.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `stimulus.objects[].spawnLengthX`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].spawnLengthZ`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].gridType`

Spatial arrangement for locust band instances: 0 = Hexagonal lattice, 1 = Rectangular (Manhattan) grid, 2 = Uniform random placement.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Hexagonal"` |
| `enum` | `["Hexagonal","Manhattan","Random",0,1,2]` |

### `stimulus.objects[].kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.objects[].visibleOffDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].visibleOnDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].lockBoundaryWithAnimalPosition`

Translate band boundary with tracked animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].lockAgentWithAnimalPosition`

Translate agents with their parent animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].prioritizeNumbers`

Prefer requested count over geometric grid filling.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.objects[].hexRadius`

Band grid spacing parameter in world units; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].sectionLengthZ`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].sectionLengthX`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.objects[].rotationAngle`

Band layout rotation in degrees.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.sun`

Optional directional sunlight. Configure brightness, color and angle; position does not affect directional lighting. Omitted preserves the scene’s authored sun.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `stimulus.sun.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.sun.intensity`

Brightness of the directional sun. Zero gives no direct illumination.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |

### `stimulus.sun.color`

Sunlight color. Choose a color or enter its hexadecimal RGB value.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `stimulus.sun.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.sun.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.sun.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.sun.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.sun.rotation`

Sun direction as X/Y/Z Euler angles in degrees. Position does not affect directional lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 50.0,
  "y": 330.0,
  "z": 0.0
}
```

</details>

### `stimulus.sun.rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `stimulus.sun.rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `stimulus.sun.rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `stimulus.headingReference`

Measure each animal’s circular mean virtual yaw over an observation window. Save it for later heading-aligned presentations. Observation cannot extend the scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `stimulus.headingReference.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.headingReference.windowSeconds`

Positive finite observation window, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `180.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":600.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.headingReference.startOffsetSeconds`

Nonnegative finite delay after configuration, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |

### `stimulus.headingReference.measureDuringPresentation`

Retained legacy setting. Observation now fits within the configured scene duration; it never extends a scene. False still permits spawners to reapply the completed reference.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.headingReference.saveAs`

Save this mean separately for each VR, for later swarm.headingReferenceId. Cleared at restart and each sequence loop.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.resetPositionOnStart`

Apply the configured initial position when this experiment begins. When disabled, retain the current position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.resetRotationOnStart`

Apply the initial orientation when this experiment begins. When disabled, retain the current orientation unless the experiment requests randomization.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.randomInitialRotation`

Sample a random starting yaw at the start of the trial so directional preferences are not confounded with arena coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.initialHeadingDistribution`

Random starting yaw for Swarm/Kannadi. Cardinal independently samples 0, 90, 180 or 270 degrees for each rig; Continuous preserves the historical 0–360 degree draw. Used only when random rotation and reset rotation are enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Continuous"` |
| `enum` | `["Continuous","Cardinal",0,1]` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[true]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

### `stimulus.uniformSkyColor`

Uniform sky background with RGB channels in 0–1. Replaces the Milky Way when the sky configuration requests a uniform background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.uniformSkyColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.uniformSkyColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.uniformSkyColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.uniformSkyColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.groundAppearance`

Ground surface preset (Sand or Grass) or custom texture material settings for open-arena walking locust and ant experiments.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.groundAppearance.texture`

Ground surface preset for open walking arenas: Default (scene material), Sand, Grass, or Custom image.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"SceneDefault"` |
| `enum` | `["SceneDefault","Sand","Grass","Custom",0,1,2,3]` |

### `stimulus.groundAppearance.groundTexturePath`

PNG or JPEG path relative to the configuration folder, or an absolute path. The file is archived for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.groundAppearance.tilingX`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.groundAppearance.tilingY`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.initialHeadingSeed`

Optional seed for matching randomized per-rig headings across conditions within each sequence cycle. Headings are resampled when the cycle repeats.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `stimulus.numberOfRings`

Extra hexagonal rings of copies that follow each tracked animal. Zero shows only its central body. One gives seven bodies per visible peer; two give nineteen.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.hexRadius`

Scale of the spacing between ring copies. The periodic arena can wrap these copies back into view.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.spacing`

Legacy alias, overridden by hexRadius.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.mirrorSpawn`

Optional layout for tracked animals. Grid places rigs in index order and spreads their headings over 360 degrees. Random samples each pose in the spawn area. Shared initial position sets the center; explicit per-rig poses override the layout. The position and rotation reset switches still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.mirrorSpawn.layout`

Spatial arrangement of tracked animals inside the start area: Grid spreads rigs and headings evenly; Random samples independent poses.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Grid"` |
| `enum` | `["Random","Grid",0,1]` |

### `stimulus.mirrorSpawn.width`

Full X width of the tracked start area. Must fit inside the periodic X length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.mirrorSpawn.depth`

Full Z depth of the tracked start area. Must fit inside the periodic Z length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.avatarCopyOffsets`

Ordered X/Z offsets active for this step. Each tracked locust has a central avatar at zero plus one copy per offset. Keep earlier offsets in the same order when appending copies.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

### `stimulus.avatarCopyOffsets[].x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.avatarCopyOffsets[].y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.avatarCopyOffsets[].z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.seamlessPeriodicView`

Draw periodic images of locusts across arena borders in each rig's view. The viewing range and recorded populations stay the same.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

### `stimulus.hideInactiveAnimals`

Show a tracked animal and its copies only while its tracker is sending fresh poses. A tracker can go one second without a pose before its animal is hidden.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

### `stimulus.hideStationaryAnimals`

Show a tracked animal and its copies after one continuous second above the animation speed threshold. Hide them after one continuous second below 80% of that threshold. The visibility rule uses smoothed horizontal speed.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

### `stimulus.kannadiTilePrefab`

Catalog name, e.g. SimulatedLocust or LocustBand_black. Catalog is a build-safe Resources asset.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.skyboxPath`

Equirectangular 360° panorama image path (2:1 aspect ratio, PNG/JPG/EXR/HDR) relative to StreamingAssets or imported into Skyboxes/. Takes precedence over nightSky when set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.nightSky`

Generated astronomical sky and RunData archive, with the same location/time settings as Swarm. Used when skyboxPath is empty. Omitted/disabled restores the scene background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.nightSky.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.nightSky.latitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `47.6896` |
| `minimum` | `-90` |
| `maximum` | `90` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.nightSky.longitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `9.1881` |
| `minimum` | `-180` |
| `maximum` | `180` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.nightSky.timeZoneId`

Optional legacy/advanced named-zone input for automatic daylight saving. Fallback is Europe/Berlin when no offset is supplied (Konstanz default). Coordinates do not infer a zone. Berlin and Sydney have cross-platform Windows aliases. No zone ID is required when supplying utcOffsetHours.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Europe/Berlin"` |

### `stimulus.nightSky.utcOffsetHours`

Preferred fixed offset east of UTC, e.g. 11, -5, 5.5, or 5.75. Range −14…+14 in whole-minute increments. Overrides any named zone; no seasonal rules. Active Adaminaby config uses 11.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.nightSky.utcOffsetMinutes`

Legacy equivalent, e.g. 660 for UTC+11. Use either hours or minutes, not both.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `stimulus.nightSky.date`

Optional yyyy-MM-dd; omitted means today's date in the selected zone.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.nightSky.localTime`

Default "now"; omitted, null or blank also means now. Otherwise "22:30", "22:30:15", or "22:30:15.125" starts at that exact local time on date (or today).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"now"` |

### `stimulus.nightSky.advanceWithRealTime`

true: advances from the resolved start using an unscaled monotonic clock. False freezes the sampled sky.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.nightSky.updateIntervalMinutes`

30; integer 1…60. Regenerates and archives a panorama each interval. The image is static between updates.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `30` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `stimulus.nightSky.roundToInterval`

false: exact starting instant, then start+30 minutes, start+60 minutes, etc. Opt into true for nearest UTC interval, ties forward; this can round an explicitly supplied time.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.nightSky.northYawDegrees`

0: north +Z, east +X, zenith +Y. Positive yaw rotates north toward +X. Calibrate against the physical arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.nightSky.skyEulerOffset`

3D celestial orientation offset {x, y, z} in degrees applied to the rendered sky sphere (for tilted arenas or custom celestial pole experiments).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.nightSky.skyEulerOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.nightSky.skyEulerOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.nightSky.skyEulerOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.nightSky.exposure`

1; linear-source multiplier in (0,100], before clipping and conversion to 8-bit sRGB.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.nightSky.faintDetailCutoff`

0 preserves all source detail. Range 0…1; active preview uses 0.15 to suppress faint texture detail. Pixels at/below the cutoff are black, those at twice the cutoff or above are unchanged, with a smooth fade between, measured on the maximum linear source RGB channel before exposure. Not a magnitude or Bortle scale.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.nightSky.maskBelowHorizon`

true: black below zero altitude. False shows the whole celestial sphere. Scene geometry can still occlude it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.nightSky.horizonMaskDegrees`

Elevation cutoff angle in degrees for sky masking (0° masks below the mathematical horizon; positive values mask higher above the horizon, negative values reveal below).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-90` |
| `maximum` | `90` |

### `stimulus.nightSky.imageWidth`

4096; also accepts 2048 or 1024. Height is half width.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `4096` |
| `enum` | `[1024,2048,4096]` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `stimulus.windSpeed`

Nonnegative world units/s, independent of FicTrac position gain. Zero disables drift.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":20.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.windDirection`

Degrees wind comes FROM: 0 from +Z, 90 from +X. Motion is opposite.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.aglHeight`

Target height above ground level (AGL) in scene units (metres on terrain). Set positive to regulate flight altitude over hills; set 0 to disable altitude regulation.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.groundLayerMask`

Unity physics layer bitmask used to find terrain below the flying animal for altitude control. -1 includes every layer. Use a mask containing your ground/terrain layers; it is not a distance.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `stimulus.autopilotEnabled`

Move continuously forward while the animal controls steering through closed loop orientation. Default depends on the experiment; flying templates enable it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.autopilotSpeed`

Forward autopilot speed in scene units per second: m/s on terrain, cm/s for walking. Applies when autopilot is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10.0` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"autopilotEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.backgroundColor`

Solid camera background color {r, g, b, a} with normalized 0–1 channels. Null retains the scene camera's default background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.backgroundColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.backgroundColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.backgroundColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.backgroundColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.vrConfigs`

Optional per-rig pose/gain overrides below.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.vrConfigs[].vrIndex`

One-based animal rig index. VR1 is index 1, VR10 is index 10. The system configuration determines which rigs exist.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `stimulus.vrConfigs[].initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.vrConfigs[].initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.vrConfigs[].initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.vrConfigs[].initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.vrConfigs[].initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.vrConfigs[].initialRotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.vrConfigs[].initialRotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.vrConfigs[].initialRotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.vrConfigs[].watchIndex`

One-based target animal rig index in Kannadi. Omit to see other configured animals; select the same index for self mirrors with the central copy omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `stimulus.vrConfigs[].closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.vrConfigs[].closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `stimulus.modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `stimulus.modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `stimulus.modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `stimulus.playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.playback.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

### `stimulus.spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

### `stimulus.spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

### `stimulus.agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `stimulus.agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `stimulus.agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

### `stimulus.volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

### `stimulus.spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

### `stimulus.bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `stimulus.bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.sizeMode`

Physical distance scaling, or Angular for constant apparent nominal body length.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `stimulus.bogongVisual.size`

Legacy scalar size field retained for compatibility; prefer explicit trigger.size or trigger.boxSize for spatial trigger zones, or bogongVisual.size for dot diameter.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `stimulus.bogongVisual.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `stimulus.bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"property":"resetPositionOnStart","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[false]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

### `stimulus.initialRotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.initialRotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.initialRotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.nearClipPlane`

Optional rig camera near clip plane override (e.g. 0.05 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

### `stimulus.farClipPlane`

Optional rig camera far clip plane override (e.g. 65000 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

### `stimulus.panoramaRotationDegrees`

Rotate an imported panorama horizontally. Zero preserves its original orientation; 360 is one complete turn.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0` |
| UI unit label | degrees |
| `minimum` | `0` |
| `maximum` | `360` |

### `stimulus.visibilityMatrix`

Rows are observers VR1–VR16; columns are the VR population layers they see. The matrix changes no ground, sky, or private Choice-object layers. Disabled preserves the normal scene visibility.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "enabled": false,
  "rows": [
    [
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false
    ]
  ]
}
```

</details>

### `stimulus.visibilityMatrix.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.visibilityMatrix.rows`

Boolean N×N observer-by-target visibility matrix where rows[observer][target] controls whether observer VR sees target VR's population.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |
| `maxItems` | `16` |

### `stimulus.autoTrimSettings`

Per-rig flight classification and automatic yaw-bias compensation. These settings apply while auto-trim is enabled for the sequence block.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `stimulus.autoTrimSettings.windowSeconds`

Positive finite observation window, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `15.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.autoTrimSettings.maxWindowSeconds`

1–300 s maximum noise-verification window, at least the initial window in effect.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `120.0` |
| UI unit label | seconds |

### `stimulus.autoTrimSettings.centerStatistic`

mean removes expected heading drift; median retains median centering.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"mean"` |
| `enum` | `["mean","median"]` |

### `stimulus.autoTrimSettings.noiseAware`

Extend measurements and suppress corrections within the approximate noise band.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.autoTrimSettings.flightWindowSeconds`

0.2–30 s raw-signal variance window.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":0.2,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.autoTrimSettings.flightCheckEnabled`

Set false to bypass nonflight while retaining measured flight status.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.autoTrimSettings.flightVarianceThreshold`

0–1,000,000 rad²; entry requires variance strictly above it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.autoTrimSettings.flightConfirmationSeconds`

0–30 s continuously above entry threshold before declaring flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | seconds |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.autoTrimSettings.flightVarianceHysteresis`

0–1 multiplier of entry threshold for exiting flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.autoTrimSettings.updateIntervalSeconds`

0.1–60 s between center evaluations.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| UI unit label | seconds |

### `stimulus.autoTrimSettings.aggressiveness`

0.001–1 fraction of selected residual removed per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI soft slider range | `{"min":0.001,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.autoTrimSettings.maxStepRadians`

0.000001–10 rad maximum DC change per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

### `stimulus.autoTrimSettings.maxOffsetRadians`

0.000001–10 rad maximum absolute automatic offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI soft slider range | `{"min":0.01,"max":2.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.autoTrimSettings.settleSeconds`

0–300 s adaptation time after corrections or gain/manual-offset changes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `3.0` |
| UI unit label | seconds |

### `stimulus.autoTrimSettings.toleranceDegPerSecond`

0–1,000,000 deg/s effective center tolerance after gain.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

### `stimulus.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.durationSeconds`

Duration of this phase, in seconds. Its clock takes priority over the heading observation window; oversized windows are shortened with a warning.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10` |
| UI unit label | seconds |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":1,"max":3600,"step":1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm`

Conspecific swarm stimulus. Contains population, size, direction, speed distribution, boundaries and optional recorded playback settings.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `stimulus.swarm.modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.swarm.targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.swarm.modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.swarm.modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `stimulus.swarm.modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.swarm.modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `stimulus.swarm.modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `stimulus.swarm.modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.swarm.modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.swarm.modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `stimulus.swarm.modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.swarm.trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `stimulus.swarm.playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `stimulus.swarm.playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.swarm.playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.swarm.playback.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.swarm.playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.swarm.playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.swarm.headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

### `stimulus.swarm.spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.swarm.followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.swarm.numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

### `stimulus.swarm.spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.swarm.mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

### `stimulus.swarm.agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `stimulus.swarm.agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `stimulus.swarm.agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

### `stimulus.swarm.volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

### `stimulus.swarm.spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.swarm.spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `stimulus.swarm.spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

### `stimulus.swarm.bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `stimulus.swarm.bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.sizeMode`

Physical distance scaling, or Angular for constant apparent nominal body length.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `stimulus.swarm.bogongVisual.size`

Legacy scalar size field retained for compatibility; prefer explicit trigger.size or trigger.boxSize for spatial trigger zones, or bogongVisual.size for dot diameter.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `stimulus.swarm.bogongVisual.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `stimulus.swarm.bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `stimulus.swarm.bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `stimulus.swarm.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `stimulus.swarm.boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.swarm.boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `stimulus.swarm.animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `stimulus.swarm.animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

## postStimulus group

### `postStimulus`

Optional phase after the main stimulus. It retains its own duration, movement, sky and stimulus settings when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `postStimulus.populationMode`

Kannadi multiplayer (Mirror) shows other tracked animals and their ring copies. Generated swarm (Swarm) supplies a private simulated or replayed population to each rig. Mixed shows a single shared generated swarm together with other tracked animals and their copies.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Mirror"` |
| `enum` | `["Mirror","Swarm","Mixed"]` |

### `postStimulus.kannadiModelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.objects`

Omitted, null or [] means environment-only flight/migration; sky and movement settings still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |

### `postStimulus.objects[].enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.objects[].modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.objects[].animationClip`

Optional animation clip in the imported model. Leave blank to use its first clip.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.objects[].animationSpeed`

Model animation playback multiplier. 1 uses the model's authored timing; 0 freezes it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.objects[].enableCollider`

Generate or keep physics colliders on this stimulus object so walking/flying collision and spatial triggers interact with its geometry.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].groundOnTerrain`

Place this object on the active terrain at its X/Z position. Its configured Y becomes an extra height above terrain. Off uses the explicit world position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.objects[].type`

Built-in scene object or catalog prefab (for example VerticalBar, Sphere, Cylinder, tree01, or LocustBand_black). Overridden when a custom modelPath (.glb) is set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.objects[].position`

Cartesian 3D world coordinates {x, y, z} in scene units (cm in walking arenas, m on terrain). +Z is forward/North (0°), +X is right/East (+90°), +Y is up.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.objects[].position.radius`

Horizontal radius (in scene units: cm for walking arenas) of a cylindrical spatial decision zone, or radial distance in polar coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].position.angle`

Polar angle in degrees. Zero points along Unity +Z/north; positive 90 points +X/east. Positive yaw is clockwise from above.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].position.height`

Vertical height in scene units (for cylindrical zones or polar object elevation).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].position.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].position.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].position.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].material`

Optional registered Unity material name from the scene catalog (leave blank to keep the object's default material or use appearance overrides).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.objects[].appearance`

Non-destructive visual material override (albedo color tint, unlit shading, brightness) applied on top of built-in prefabs or imported .glb assets.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.objects[].appearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].appearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `postStimulus.objects[].appearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.objects[].appearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.objects[].appearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.objects[].appearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.objects[].appearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.objects[].appearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `postStimulus.objects[].appearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `postStimulus.objects[].appearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.objects[].appearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.objects[].appearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.objects[].appearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.objects[].scale`

3D object scale {x, y, z}. For a built-in Cylinder or VerticalBar in a walking Choice arena, x/z set width (cm) and y sets height. Omitted scale defaults to (1, 1, 1).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.objects[].scale.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].scale.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].scale.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].rotation`

Explicit 3D orientation {x, y, z} in Euler degrees. When all three axes are provided, overrides scalar yaw (mu).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.objects[].rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].flip`

Mirror the object horizontally by negating its local X scale.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].speed`

cm/s on LocustMover/band movement components; example 2.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.objects[].mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.objects[].visualAngleDegrees`

Angular size for prefabs with ScaleWithDistance; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].meanBlueA`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].meanBlueB`

Blue-channel means for supported color-drift stimuli; normalized 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].switchInterval`

Color switching period, seconds; set positive for switching.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].numberOfInstances`

Band population; example 32.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `postStimulus.objects[].spawnLengthX`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].spawnLengthZ`

Band spawn extent in world units; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].gridType`

Spatial arrangement for locust band instances: 0 = Hexagonal lattice, 1 = Rectangular (Manhattan) grid, 2 = Uniform random placement.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Hexagonal"` |
| `enum` | `["Hexagonal","Manhattan","Random",0,1,2]` |

### `postStimulus.objects[].kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.objects[].visibleOffDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].visibleOnDuration`

Band invisibility/visibility durations in seconds; example 0/10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].lockBoundaryWithAnimalPosition`

Translate band boundary with tracked animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].lockAgentWithAnimalPosition`

Translate agents with their parent animal.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].prioritizeNumbers`

Prefer requested count over geometric grid filling.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.objects[].hexRadius`

Band grid spacing parameter in world units; example 10.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].sectionLengthZ`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].sectionLengthX`

Band grid section dimensions; example 100 each.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.objects[].rotationAngle`

Band layout rotation in degrees.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.sun`

Optional directional sunlight. Configure brightness, color and angle; position does not affect directional lighting. Omitted preserves the scene’s authored sun.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `postStimulus.sun.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.sun.intensity`

Brightness of the directional sun. Zero gives no direct illumination.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.sun.color`

Sunlight color. Choose a color or enter its hexadecimal RGB value.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `postStimulus.sun.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.sun.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.sun.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.sun.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.sun.rotation`

Sun direction as X/Y/Z Euler angles in degrees. Position does not affect directional lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 50.0,
  "y": 330.0,
  "z": 0.0
}
```

</details>

### `postStimulus.sun.rotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `postStimulus.sun.rotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `postStimulus.sun.rotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `360` |

### `postStimulus.headingReference`

Measure each animal’s circular mean virtual yaw over an observation window. Save it for later heading-aligned presentations. Observation cannot extend the scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `postStimulus.headingReference.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.headingReference.windowSeconds`

Positive finite observation window, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `180.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":600.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.headingReference.startOffsetSeconds`

Nonnegative finite delay after configuration, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |

### `postStimulus.headingReference.measureDuringPresentation`

Retained legacy setting. Observation now fits within the configured scene duration; it never extends a scene. False still permits spawners to reapply the completed reference.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.headingReference.saveAs`

Save this mean separately for each VR, for later swarm.headingReferenceId. Cleared at restart and each sequence loop.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.resetPositionOnStart`

Apply the configured initial position when this experiment begins. When disabled, retain the current position.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.resetRotationOnStart`

Apply the initial orientation when this experiment begins. When disabled, retain the current orientation unless the experiment requests randomization.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.randomInitialRotation`

Sample a random starting yaw at the start of the trial so directional preferences are not confounded with arena coordinates.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.initialHeadingDistribution`

Random starting yaw for Swarm/Kannadi. Cardinal independently samples 0, 90, 180 or 270 degrees for each rig; Continuous preserves the historical 0–360 degree draw. Used only when random rotation and reset rotation are enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Continuous"` |
| `enum` | `["Continuous","Cardinal",0,1]` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[true]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

### `postStimulus.uniformSkyColor`

Uniform sky background with RGB channels in 0–1. Replaces the Milky Way when the sky configuration requests a uniform background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.uniformSkyColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.uniformSkyColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.uniformSkyColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.uniformSkyColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.groundAppearance`

Ground surface preset (Sand or Grass) or custom texture material settings for open-arena walking locust and ant experiments.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.groundAppearance.texture`

Ground surface preset for open walking arenas: Default (scene material), Sand, Grass, or Custom image.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"SceneDefault"` |
| `enum` | `["SceneDefault","Sand","Grass","Custom",0,1,2,3]` |

### `postStimulus.groundAppearance.groundTexturePath`

PNG or JPEG path relative to the configuration folder, or an absolute path. The file is archived for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.groundAppearance.tilingX`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.groundAppearance.tilingY`

Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `200` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.initialHeadingSeed`

Optional seed for matching randomized per-rig headings across conditions within each sequence cycle. Headings are resampled when the cycle repeats.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `postStimulus.numberOfRings`

Extra hexagonal rings of copies that follow each tracked animal. Zero shows only its central body. One gives seven bodies per visible peer; two give nineteen.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.hexRadius`

Scale of the spacing between ring copies. The periodic arena can wrap these copies back into view.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.spacing`

Legacy alias, overridden by hexRadius.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.mirrorSpawn`

Optional layout for tracked animals. Grid places rigs in index order and spreads their headings over 360 degrees. Random samples each pose in the spawn area. Shared initial position sets the center; explicit per-rig poses override the layout. The position and rotation reset switches still apply.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.mirrorSpawn.layout`

Spatial arrangement of tracked animals inside the start area: Grid spreads rigs and headings evenly; Random samples independent poses.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Grid"` |
| `enum` | `["Random","Grid",0,1]` |

### `postStimulus.mirrorSpawn.width`

Full X width of the tracked start area. Must fit inside the periodic X length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.mirrorSpawn.depth`

Full Z depth of the tracked start area. Must fit inside the periodic Z length when wrapping is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.avatarCopyOffsets`

Ordered X/Z offsets active for this step. Each tracked locust has a central avatar at zero plus one copy per offset. Keep earlier offsets in the same order when appending copies.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

### `postStimulus.avatarCopyOffsets[].x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.avatarCopyOffsets[].y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.avatarCopyOffsets[].z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.seamlessPeriodicView`

Draw periodic images of locusts across arena borders in each rig's view. The viewing range and recorded populations stay the same.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mixed"]}`. This governs the form, not removal of stored values.

### `postStimulus.hideInactiveAnimals`

Show a tracked animal and its copies only while its tracker is sending fresh poses. A tracker can go one second without a pose before its animal is hidden.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

### `postStimulus.hideStationaryAnimals`

Show a tracked animal and its copies after one continuous second above the animation speed threshold. Hide them after one continuous second below 80% of that threshold. The visibility rule uses smoothed horizontal speed.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"populationMode","oneOf":["Mirror","Mixed"]}`. This governs the form, not removal of stored values.

### `postStimulus.kannadiTilePrefab`

Catalog name, e.g. SimulatedLocust or LocustBand_black. Catalog is a build-safe Resources asset.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.skyboxPath`

Equirectangular 360° panorama image path (2:1 aspect ratio, PNG/JPG/EXR/HDR) relative to StreamingAssets or imported into Skyboxes/. Takes precedence over nightSky when set.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.nightSky`

Generated astronomical sky and RunData archive, with the same location/time settings as Swarm. Used when skyboxPath is empty. Omitted/disabled restores the scene background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.nightSky.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.nightSky.latitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `47.6896` |
| `minimum` | `-90` |
| `maximum` | `90` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.nightSky.longitude`

Approximate University of Konstanz campus location, 47.6896° N, 9.1881° E, Universitätsstraße 10. Latitude −90…90; longitude −180…180; east positive.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `9.1881` |
| `minimum` | `-180` |
| `maximum` | `180` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.nightSky.timeZoneId`

Optional legacy/advanced named-zone input for automatic daylight saving. Fallback is Europe/Berlin when no offset is supplied (Konstanz default). Coordinates do not infer a zone. Berlin and Sydney have cross-platform Windows aliases. No zone ID is required when supplying utcOffsetHours.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Europe/Berlin"` |

### `postStimulus.nightSky.utcOffsetHours`

Preferred fixed offset east of UTC, e.g. 11, -5, 5.5, or 5.75. Range −14…+14 in whole-minute increments. Overrides any named zone; no seasonal rules. Active Adaminaby config uses 11.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.nightSky.utcOffsetMinutes`

Legacy equivalent, e.g. 660 for UTC+11. Use either hours or minutes, not both.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `postStimulus.nightSky.date`

Optional yyyy-MM-dd; omitted means today's date in the selected zone.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.nightSky.localTime`

Default "now"; omitted, null or blank also means now. Otherwise "22:30", "22:30:15", or "22:30:15.125" starts at that exact local time on date (or today).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"now"` |

### `postStimulus.nightSky.advanceWithRealTime`

true: advances from the resolved start using an unscaled monotonic clock. False freezes the sampled sky.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.nightSky.updateIntervalMinutes`

30; integer 1…60. Regenerates and archives a panorama each interval. The image is static between updates.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `30` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `postStimulus.nightSky.roundToInterval`

false: exact starting instant, then start+30 minutes, start+60 minutes, etc. Opt into true for nearest UTC interval, ties forward; this can round an explicitly supplied time.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.nightSky.northYawDegrees`

0: north +Z, east +X, zenith +Y. Positive yaw rotates north toward +X. Calibrate against the physical arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.nightSky.skyEulerOffset`

3D celestial orientation offset {x, y, z} in degrees applied to the rendered sky sphere (for tilted arenas or custom celestial pole experiments).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.nightSky.skyEulerOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.nightSky.skyEulerOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.nightSky.skyEulerOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.nightSky.exposure`

1; linear-source multiplier in (0,100], before clipping and conversion to 8-bit sRGB.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.nightSky.faintDetailCutoff`

0 preserves all source detail. Range 0…1; active preview uses 0.15 to suppress faint texture detail. Pixels at/below the cutoff are black, those at twice the cutoff or above are unchanged, with a smooth fade between, measured on the maximum linear source RGB channel before exposure. Not a magnitude or Bortle scale.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.nightSky.maskBelowHorizon`

true: black below zero altitude. False shows the whole celestial sphere. Scene geometry can still occlude it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.nightSky.horizonMaskDegrees`

Elevation cutoff angle in degrees for sky masking (0° masks below the mathematical horizon; positive values mask higher above the horizon, negative values reveal below).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-90` |
| `maximum` | `90` |

### `postStimulus.nightSky.imageWidth`

4096; also accepts 2048 or 1024. Height is half width.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `4096` |
| `enum` | `[1024,2048,4096]` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `postStimulus.windSpeed`

Nonnegative world units/s, independent of FicTrac position gain. Zero disables drift.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":20.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.windDirection`

Degrees wind comes FROM: 0 from +Z, 90 from +X. Motion is opposite.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":360.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.aglHeight`

Target height above ground level (AGL) in scene units (metres on terrain). Set positive to regulate flight altitude over hills; set 0 to disable altitude regulation.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.groundLayerMask`

Unity physics layer bitmask used to find terrain below the flying animal for altitude control. -1 includes every layer. Use a mask containing your ground/terrain layers; it is not a distance.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `postStimulus.autopilotEnabled`

Move continuously forward while the animal controls steering through closed loop orientation. Default depends on the experiment; flying templates enable it.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.autopilotSpeed`

Forward autopilot speed in scene units per second: m/s on terrain, cm/s for walking. Applies when autopilot is enabled.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10.0` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"autopilotEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.backgroundColor`

Solid camera background color {r, g, b, a} with normalized 0–1 channels. Null retains the scene camera's default background.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.backgroundColor.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.backgroundColor.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.backgroundColor.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.backgroundColor.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.vrConfigs`

Optional per-rig pose/gain overrides below.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.vrConfigs[].vrIndex`

One-based animal rig index. VR1 is index 1, VR10 is index 10. The system configuration determines which rigs exist.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `postStimulus.vrConfigs[].initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.vrConfigs[].initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.vrConfigs[].initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.vrConfigs[].initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.vrConfigs[].initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.vrConfigs[].initialRotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.vrConfigs[].initialRotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.vrConfigs[].initialRotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.vrConfigs[].watchIndex`

One-based target animal rig index in Kannadi. Omit to see other configured animals; select the same index for self mirrors with the central copy omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `postStimulus.vrConfigs[].closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.vrConfigs[].closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.closedLoopPosition`

Use the animal’s measured translation to move its virtual rig. Orientation remains independent. A numeric value sets the translation gain; true uses gain 1 and false disables it. Walking uses scene units (centimetres).

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.closedLoopOrientation`

Use the animal’s measured orientation to control virtual yaw. Position is controlled separately by Closed loop position or autopilot. A numeric value sets the orientation gain; true uses gain 1 and false disables it.

| Contract | Emitted value |
| --- | --- |
| Type | `number or boolean or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `postStimulus.modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `postStimulus.modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `postStimulus.modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `postStimulus.playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.playback.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

### `postStimulus.spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

### `postStimulus.spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

### `postStimulus.agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `postStimulus.agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `postStimulus.agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

### `postStimulus.volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

### `postStimulus.spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

### `postStimulus.bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `postStimulus.bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.sizeMode`

Physical distance scaling, or Angular for constant apparent nominal body length.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `postStimulus.bogongVisual.size`

Legacy scalar size field retained for compatibility; prefer explicit trigger.size or trigger.boxSize for spatial trigger zones, or bogongVisual.size for dot diameter.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `postStimulus.bogongVisual.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `postStimulus.bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.initialPosition`

Starting world coordinates {x, y, z} in scene units (centimetres in walking arenas such as Choice, metres on outdoor terrain such as Choice_Selwyn). Typical walking eye height is y = 0.5 cm; terrain flight examples use 10–100 m.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"property":"resetPositionOnStart","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.initialPosition.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.initialPosition.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.initialPosition.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.initialRotation`

Starting orientation as Euler angles {x: pitch, y: yaw, z: roll} in degrees. Yaw 0° faces +Z (North); +90° faces +X (East).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `enabledWhen`: `{"all":[{"property":"randomInitialRotation","oneOf":[false]},{"property":"resetRotationOnStart","oneOf":[true]}]}`. This governs the form, not removal of stored values.

### `postStimulus.initialRotation.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.initialRotation.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.initialRotation.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.nearClipPlane`

Optional rig camera near clip plane override (e.g. 0.05 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

### `postStimulus.farClipPlane`

Optional rig camera far clip plane override (e.g. 65000 m on continental terrains).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| UI unit label | scene units |
| `exclusiveMinimum` | `0` |

### `postStimulus.panoramaRotationDegrees`

Rotate an imported panorama horizontally. Zero preserves its original orientation; 360 is one complete turn.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0` |
| UI unit label | degrees |
| `minimum` | `0` |
| `maximum` | `360` |

### `postStimulus.visibilityMatrix`

Rows are observers VR1–VR16; columns are the VR population layers they see. The matrix changes no ground, sky, or private Choice-object layers. Disabled preserves the normal scene visibility.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "enabled": false,
  "rows": [
    [
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false,
      true
    ],
    [
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      true,
      false
    ]
  ]
}
```

</details>

### `postStimulus.visibilityMatrix.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.visibilityMatrix.rows`

Boolean N×N observer-by-target visibility matrix where rows[observer][target] controls whether observer VR sees target VR's population.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |
| `maxItems` | `16` |

### `postStimulus.autoTrimSettings`

Per-rig flight classification and automatic yaw-bias compensation. These settings apply while auto-trim is enabled for the sequence block.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `postStimulus.autoTrimSettings.windowSeconds`

Positive finite observation window, seconds.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `15.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":1.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.autoTrimSettings.maxWindowSeconds`

1–300 s maximum noise-verification window, at least the initial window in effect.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `120.0` |
| UI unit label | seconds |

### `postStimulus.autoTrimSettings.centerStatistic`

mean removes expected heading drift; median retains median centering.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"mean"` |
| `enum` | `["mean","median"]` |

### `postStimulus.autoTrimSettings.noiseAware`

Extend measurements and suppress corrections within the approximate noise band.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.autoTrimSettings.flightWindowSeconds`

0.2–30 s raw-signal variance window.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI unit label | seconds |
| UI soft slider range | `{"min":0.2,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.autoTrimSettings.flightCheckEnabled`

Set false to bypass nonflight while retaining measured flight status.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.autoTrimSettings.flightVarianceThreshold`

0–1,000,000 rad²; entry requires variance strictly above it.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.autoTrimSettings.flightConfirmationSeconds`

0–30 s continuously above entry threshold before declaring flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | seconds |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.autoTrimSettings.flightVarianceHysteresis`

0–1 multiplier of entry threshold for exiting flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |

UI `enabledWhen`: `{"property":"flightCheckEnabled","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.autoTrimSettings.updateIntervalSeconds`

0.1–60 s between center evaluations.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| UI unit label | seconds |

### `postStimulus.autoTrimSettings.aggressiveness`

0.001–1 fraction of selected residual removed per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI soft slider range | `{"min":0.001,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.autoTrimSettings.maxStepRadians`

0.000001–10 rad maximum DC change per pass.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

### `postStimulus.autoTrimSettings.maxOffsetRadians`

0.000001–10 rad maximum absolute automatic offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2.0` |
| UI soft slider range | `{"min":0.01,"max":2.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.autoTrimSettings.settleSeconds`

0–300 s adaptation time after corrections or gain/manual-offset changes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `3.0` |
| UI unit label | seconds |

### `postStimulus.autoTrimSettings.toleranceDegPerSecond`

0–1,000,000 deg/s effective center tolerance after gain.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |

### `postStimulus.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.durationSeconds`

Duration of this phase, in seconds. Its clock takes priority over the heading observation window; oversized windows are shortened with a warning.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10` |
| UI unit label | seconds |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":1,"max":3600,"step":1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm`

Conspecific swarm stimulus. Contains population, size, direction, speed distribution, boundaries and optional recorded playback settings.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `postStimulus.swarm.modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.swarm.targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.swarm.modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.swarm.modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `postStimulus.swarm.modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.swarm.modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `postStimulus.swarm.modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `postStimulus.swarm.modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.swarm.modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.swarm.modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `postStimulus.swarm.modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.swarm.trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `postStimulus.swarm.playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.swarm.playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.swarm.playback.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.swarm.playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.swarm.playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.swarm.headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

### `postStimulus.swarm.spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.swarm.followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.swarm.numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

### `postStimulus.swarm.spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.swarm.mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

### `postStimulus.swarm.agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `postStimulus.swarm.agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `postStimulus.swarm.agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

### `postStimulus.swarm.volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

### `postStimulus.swarm.spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.swarm.spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `postStimulus.swarm.spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

### `postStimulus.swarm.bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `postStimulus.swarm.bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.sizeMode`

Physical distance scaling, or Angular for constant apparent nominal body length.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `postStimulus.swarm.bogongVisual.size`

Legacy scalar size field retained for compatibility; prefer explicit trigger.size or trigger.boxSize for spatial trigger zones, or bogongVisual.size for dot diameter.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `postStimulus.swarm.bogongVisual.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `postStimulus.swarm.bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `postStimulus.swarm.bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `postStimulus.swarm.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `postStimulus.swarm.boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.swarm.boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `postStimulus.swarm.animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `postStimulus.swarm.animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

## swarm group

### `swarm`

Conspecific swarm stimulus. Contains population, size, direction, speed distribution, boundaries and optional recorded playback settings.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `swarm.modelPath`

Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `swarm.targetSizeMeters`

Automatic physical bounding-box size in metres: scales imported .glb models or prefabs uniformly so their largest dimension matches this physical size regardless of authoring units.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.modelAppearance`

Non-destructive visual material override applied to tracked Kannadi mirror replicas and population models.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `swarm.modelAppearance.enabled`

Override this object's surface without changing the original model file.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `swarm.modelAppearance.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 1.0,
  "g": 1.0,
  "b": 1.0,
  "a": 1.0
}
```

</details>

### `swarm.modelAppearance.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.modelAppearance.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.modelAppearance.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.modelAppearance.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.modelAppearance.keepTexture`

Keep the model's base-color texture. Disable for a uniform chosen color.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `swarm.modelAppearance.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |

### `swarm.modelAppearance.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `0` |
| `maximum` | `1` |

### `swarm.modelAppearance.textureVariants`

Named replacement base-color images for this model's existing UVs. Use PNG or JPEG.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | `null` |

### `swarm.modelAppearance.textureVariants[].name`

Logged step label; keep names unique and avoid CSV delimiters.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `swarm.modelAppearance.textureVariants[].texturePath`

PNG or JPEG albedo texture path relative to the active Config / StreamingAssets folder (archived automatically with the run).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `null` |

### `swarm.modelAppearance.selectedTextureVariant`

Select a named base-color texture. An empty selection retains the original texture settings.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `swarm.trajectoryFile`

StreamingAssets-relative or absolute CSV path. Blank preserves generated motion. Supplied missing/malformed files raise errors.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `swarm.playback`

Recorded swarm trajectory playback: time mapping, anchoring, looping and continuation beyond the recorded track.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "dataUnitsPerMetre": 1.0,
  "loop": true,
  "speed": 1.0,
  "startTimeSeconds": 0.0,
  "maxGapSeconds": 0.1,
  "yawOffsetDegrees": 0.0,
  "centerOnAnimal": true,
  "periodicBoundary": true,
  "continueAfterTrack": false,
  "despawnDistanceMetres": 100.0,
  "terminalVelocityWindowSeconds": 0.1,
  "continuationSpeedMetresPerSecond": null,
  "preRollSeconds": 0.0
}
```

</details>

UI `enabledWhen`: `{"property":"trajectoryFile","nonEmpty":true}`. This governs the form, not removal of stored values.

### `swarm.playback.dataUnitsPerMetre`

Number of CSV distance units per metre. Use 1 for sanitized metre data and 1000 for millimetres. Combined with worldUnitsPerMetre during playback.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.playback.loop`

Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `swarm.playback.speed`

Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | × time |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.playback.startTimeSeconds`

Shared clock offset.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.playback.maxGapSeconds`

Interpolate across gaps no longer than this; longer missing intervals are invisible.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.playback.yawOffsetDegrees`

Clockwise presentation yaw independent of steering.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.playback.centerOnAnimal`

Align the full dataset's sample centroid with the animal at each track appearance.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `swarm.playback.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `swarm.playback.continueAfterTrack`

Continue each uninterrupted recorded segment at its terminal velocity. Requires periodicBoundary: false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `swarm.playback.despawnDistanceMetres`

In continuation mode, retire a moth when its 3D distance from the current animal exceeds this many physical metres. Scaled correctly in centimetre scenes.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `swarm.playback.terminalVelocityWindowSeconds`

Estimate outgoing velocity from approximately the final 0.1 s of each uninterrupted segment, and incoming velocity from its first 0.1 s. Short segments use available samples; zero uses the endpoint pair. Does not smooth or alter recorded positions.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `swarm.playback.continuationSpeedMetresPerSecond`

Physical speed override for extrapolated incoming/outgoing lines; positive m/s, independent of CSV/scene units. Null retains each measured endpoint velocity. Active recorded examples use 6. Recorded positions/times are unchanged. A singleton or zero-velocity endpoint stays stationary.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `swarm.playback.preRollSeconds`

Seconds of straight-line incoming extrapolation before a segment's first sample. Requires continueAfterTrack: true. The passive Selwyn example uses 5 (about 30 m at 6 m/s); active/flying examples use 0. Preserve 0 for historical first-sample spawns. No prior recording cycle is invented at startup.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `enabledWhen`: `{"property":"continueAfterTrack","oneOf":[true]}`. This governs the form, not removal of stored values.

### `swarm.worldUnitsPerMetre`

Physical scene scale: 1 terrain or 100 walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.nearClipMetres`

1 mm near plane; permits seeing a moth 1 cm ahead. Applied to stimulus cameras, preserving system camera allow-lists.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.farClipMetres`

Maximum depth rendered by stimulus cameras, in metres. Sets the camera far plane for agents and scenery. Leave empty to use the camera's original distance. This changes visibility without changing the spawn area or periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.useHeadingReference`

Add the measured per-rig heading to mu and rotate its spawn/boundary frame accordingly.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `swarm.headingReferenceId`

Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

UI `enabledWhen`: `{"property":"useHeadingReference","oneOf":[true]}`. This governs the form, not removal of stored values.

### `swarm.directionDistribution`

Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Legacy"` |
| `enum` | `["Legacy","VonMises"]` |

### `swarm.spawnRelativeToAnimal`

Center the initial spawn on the observer's starting position, plus the spawn offset. Follow Animal Position separately controls whether the periodic arena moves after the run starts.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `swarm.followAnimalPosition`

Move the periodic arena with the observer so the animal stays inside the swarm as it travels. Agents still move at their own world velocity and wrap at the moving edges. Turn this off to let the animal leave a fixed swarm. Spawn Relative to Animal sets the starting location separately.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `swarm.numberOfLocusts`

Population per rig; template 256 means 1024 total.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.agentCount`

Number of simulated agents. A nonempty agent groups list supplies the total instead.

| Contract | Emitted value |
| --- | --- |
| Type | `integer or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `0` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.density`

Optional agents per world-unit area (2D) or volume (3D). Used only when numberOfLocusts is omitted; count is rounded to the nearest whole agent.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.spawnType`

Random samples independent starting positions and configured heading distributions. Grid uses fixed cell centers and evenly spaced headings around a full turn starting at Mean heading. In 3D, Grid uses evenly spaced layers and the configured mean elevation.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Random"` |
| `enum` | `["Random","Grid",0,1]` |

### `swarm.spawnAreaSize`

Width and length of the initial square in scene units. In 3D this is also its height. Agents can leave it after spawning. It can be smaller than the periodic arena and is superseded by an explicit spawn volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `swarm.mu`

Mean heading or object yaw angle in degrees (0° = +Z / North, +90° = +X / East, clockwise from above).

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-180.0,"max":180.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.kappa`

Circular concentration parameter (κ ≥ 0) of the von Mises heading distribution: 0 gives uniform random directions, 2–5 moderate alignment, 10 strong alignment, and ≥1000 near-parallel marching/flight.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.locustSpeed`

Generated mean speed in world units/s: cm/s in walking scenes, m/s on terrain. Recorded CSV playback is unaffected.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.locustSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `swarm.agentSpeed`

Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `swarm.agentSpeedStdDev`

Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":10.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `swarm.locoSpeed`

Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units / s |
| `minimum` | `0` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":30.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `swarm.agentGroups`

Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |

<details><summary>Exact emitted default JSON</summary>

```json
[]
```

</details>

### `swarm.agentGroups[].count`

Number of generated agents belonging to this sub-population group per active VR rig.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `1` |
| `maximum` | `2147483647` |

### `swarm.agentGroups[].spawnOffset`

Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| UI unit label | scene units |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "x": 0.0,
  "y": 0.0,
  "z": 0.0
}
```

</details>

### `swarm.agentGroups[].spawnOffset.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.agentGroups[].spawnOffset.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.agentGroups[].spawnOffset.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.agentGroups[].appearance`

Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Stock"` |
| `enum` | `["Stock","Black",0,1]` |

### `swarm.volumeHalfExtentMetres`

Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `swarm.preserveBoundaryOvershoot`

Retained in existing files. Generated agents always retain excess travel across periodic edges.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"trajectoryFile","oneOf":[""]}`. This governs the form, not removal of stored values.

### `swarm.dimension`

2D preserves the historical X/Z swarm. 3D samples a volume and can wrap Y.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"2D"` |
| `enum` | `["2D","3D"]` |

### `swarm.spawnCenter`

Optional {x,y,z} center of the spawn volume. In 2D only X/Z are used.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `swarm.spawnCenter.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.spawnCenter.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.spawnCenter.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.spawnVolumeSize`

Independent X, Y and Z spawn dimensions in scene units. In 2D only X and Z are used. Leave empty to use Spawn area size. Each wrapped axis must fit within the corresponding arena length.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `swarm.spawnVolumeSize.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.spawnVolumeSize.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.spawnVolumeSize.z`

Z component. Unity +Z points forward/north. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.muElevation`

Unity X pitch in degrees: negative tilts upward, positive downward; ignored in 2D.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":-90.0,"max":90.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `swarm.kappaElevation`

3D elevation concentration. Legacy: 0 is uniform, >=10000 fixed. VonMises: concentration uses the corrected circular sampler without that cutoff.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1000.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `swarm.boundaryHeight`

Total vertical span of a 3D periodic arena. Applies when Wrap Y is enabled. An omitted height uses the spawn height unless a physical arena half extent is configured.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `swarm.wrapY`

Enable periodic Y wrapping for a 3D swarm.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

UI `visibleWhen`: `{"property":"dimension","oneOf":["3D"]}`. This governs the form, not removal of stored values.

### `swarm.agentVisual`

Existing prefab, or Bogong for an opaque, unlit circular patch.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"ScenePrefab"` |
| `enum` | `["ScenePrefab","Bogong"]` |

### `swarm.bogongVisual`

sizeMode is World (diameter size) or Angular (diameter angularSizeDegrees, 0–180 exclusive). Both draw a camera-facing circular patch of solid color RGB; alpha, metallic and smoothness have no visual effect. No lighting, fog, shadows, textures or soft edges. flickerFrequencyHz 0 disables flicker; flickerDutyCycle is the visible fraction.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

UI `visibleWhen`: `{"property":"agentVisual","oneOf":["Bogong"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"Dot"` |
| `enum` | `["Dot","Moth"]` |

### `swarm.bogongVisual.bodyLengthMetres`

Length along local +Z.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0254` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.bodyDiameterMetres`

Physical diameter of the cigar-shaped moth body, in metres. 0.01 means 1 cm. Independent of terrain/walking scene units.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.01` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.wingSpanMetres`

Total two-wing width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.04` |
| UI unit label | metres |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.flapFrequencyHz`

Flap cycles/s; zero gives a static pose.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `30.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.wingOpacity`

Faint wing blur opacity, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.subpixelVisibility`

Soft proxy below a few pixels, with opacity proportional to projected body area plus faint wings; retains subpixel flap motion.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

UI `visibleWhen`: `{"property":"shape","oneOf":["Moth"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.sizeMode`

Physical distance scaling, or Angular for constant apparent nominal body length.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"World"` |
| `enum` | `["World","Angular"]` |

### `swarm.bogongVisual.size`

Legacy scalar size field retained for compatibility; prefer explicit trigger.size or trigger.boxSize for spatial trigger zones, or bogongVisual.size for dot diameter.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.01,"max":5.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["World"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.angularSizeDegrees`

Dot diameter, or nominal moth body length, in Angular mode; orientation still changes the projected shape.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| UI unit label | degrees |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.1,"max":10.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `visibleWhen`: `{"property":"sizeMode","oneOf":["Angular"]}`. This governs the form, not removal of stored values.

### `swarm.bogongVisual.color`

Normalized color channels from 0 to 1. Use the JSON object or array format shown for this parameter; alpha is optional where supported. These are stimulus values, not calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "r": 0.12,
  "g": 0.12,
  "b": 0.12,
  "a": 1.0
}
```

</details>

### `swarm.bogongVisual.color.r`

Red channel, normalized from 0 (none) to 1 (full intensity). This is a stimulus value, not a calibrated luminance.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.bogongVisual.color.g`

Green channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.bogongVisual.color.b`

Blue channel, normalized from 0 (none) to 1 (full intensity).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.bogongVisual.color.a`

Alpha channel, from 0 (transparent) to 1 (opaque).

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `0` |
| `maximum` | `1` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.bogongVisual.metallic`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.bogongVisual.smoothness`

Legacy compatibility; unlit visual ignores PBR lighting.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.25` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.bogongVisual.flickerFrequencyHz`

Whole-agent flicker separate from flap. Zero disables.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `swarm.bogongVisual.flickerDutyCycle`

Visible fraction, 0–1.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":1.0,"step":0.01}`; display/edit convenience, not an extra runtime constraint. |

### `swarm.periodicBoundary`

Recycle generated agents at opposite arena edges. In Kannadi Mirror mode, wrap the tracked animal and its replicas in X/Z. Recorded trajectories have a separate playback boundary setting.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `swarm.boundaryLengthX`

Total periodic width along X in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The width must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `swarm.boundaryLengthZ`

Total periodic length along Z in scene units. With a fixed agent count, a smaller arena keeps more agents close to an observer inside it. The length must accommodate the spawn area or volume.

| Contract | Emitted value |
| --- | --- |
| Type | `number or null` |
| Required by parent schema | No |
| Default | `null` |
| UI unit label | scene units |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| `exclusiveMinimum` | `0` |

### `swarm.animateOnMove`

Enable leg-animation gating; templates set true.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `swarm.animationSpeedThreshold`

cm/s planar translation; animate only strictly above threshold. Rotation alone does not animate.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":5.0,"step":0.1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"animateOnMove","oneOf":[true]}`. This governs the form, not removal of stored values.

## Source

[Bundled schema source](https://github.com/pvnkmrksk/matrexVR/blob/main/Assets/Resources/ConfigurationUI/schemas.json) · [Schema generator](https://github.com/pvnkmrksk/matrexVR/blob/main/Assets/Editor/ConfigurationSchemaBuilder.cs)
