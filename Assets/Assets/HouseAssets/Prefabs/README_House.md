# House_Complete prefab

The whole furnished house as one prefab, with everything it needs to look and work like it does in BedroomScene1.

## Using it

1. Import `House_Complete.unitypackage` (Assets > Import Package > Custom Package).
2. Drag `Assets/HouseAssets/Prefabs/House_Complete.prefab` into your scene at position 0,0,0.
3. Put your XR rig inside the house. The coffee maker is in the kitchen at about (-2.6, 1.0, -1.0).

You don't need to bake the lighting first: the house brings its own baked lighting with it.

## What's inside the prefab

- **House**: the model (`House.fbx`) with materials, colliders and walk helpers.
  - Every door, drawer, oven and lid you can grab and pull: `HouseOpenable`.
  - The coffee maker logic: `CoffeeMoment`, the `PokeButton` brew button, the cup socket and five `Cup`s.
  - All lights (`House_Lights`, `House_OutsideLight`) plus the light and reflection probes.
- **House PostProcessing**: the global Volume (therapist-office look).
- **House Render Settings**: `ScenePipelineOverride`.
  - It swaps to `MainMenu URP Config` while the house is in the scene, for 25 m sun shadows.
  - Without it the sun shines through the roof onto the floors.
- **HouseLightmapData** (on the root): carries the baked lighting.
  - It stores which lightmap each object uses and hands it to Unity when the house loads.
  - It also marks the baked lamps as baked, so they don't light the house a second time in real time.
  - It brings the light probes along, so the cups get the room's light as well.

## Rebaking

To change the lighting, bake in your own scene as usual:
- Use the lighting settings asset `Assets/HouseAssets/3D/House/Lighting/House_Lighting.lighting`.
- After the bake, `HouseLightmapData` switches "Use House Bake" off by itself, so your bake is used.
- To make your new bake travel with the prefab again: right-click the component, choose **Capture From Current Bake**, then apply the prefab.

## Good to know

- The house is built for the scene origin. If you move the prefab, the baked lighting stays correct, but the light probes don't move with it.
  - Leave it at 0,0,0 or rebake after moving it.
- If your scene also has its own `ScenePipelineOverride`, keep only one of the two.
- Needed packages (already in the project): URP and XR Interaction Toolkit 3.x.
