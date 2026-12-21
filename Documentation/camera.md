# Camera

`Rendering/Camera.cs` and `Rendering/CameraController.cs` provide the forward-rendering camera.

## Camera

`CameraMode`: `FreeFly` (default), `Walking`.

| Property | Default | Notes |
|---|---|---|
| `Mode` | `FreeFly` | selects how `Position` is interpreted |
| `Position` | `(0, 0, 0)` | free-fly eye position, or ground anchor in walking |
| `Yaw` | `0` | radians; 0 faces `-Z` |
| `Pitch` | `0` | radians, clamped to `±(π/2 - 0.01)` |
| `FieldOfView` | `π/4` | vertical FOV in `(0, π)` |
| `NearPlane` / `FarPlane` | `0.1` / `5000` | `0 < near < far` |
| `AspectRatio` | `16:9` | positive; use `SetAspectRatio(width, height)` |
| `EyeHeight` | `1.7` | meters; walking eye height above the ground anchor |

Basis vectors: `Forward` from yaw/pitch (yaw 0 → `-Z`), `Right = normalize(cross(Forward, Up))`,
`Up = normalize(cross(Right, Forward))`.

View positions per mode:

- **FreeFly** — `ViewPosition = Position`, `ViewTarget = ViewPosition + Forward`.
- **Walking** — `ViewPosition = Position + WorldUp * EyeHeight`,
  `ViewTarget = ViewPosition + Forward` (the camera lands on the terrain surface and follows it).

`View = Matrix.CreateLookAt(ViewPosition, ViewTarget, Vector3.Up)`,
`Projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, AspectRatio, NearPlane, FarPlane)`,
`ViewProjection = View * Projection`.

Movement helpers: `Move(delta)`, `MoveFreeFly(forward, right, up)` along the camera basis, and
`MoveGround(forward, right)` on the XZ plane using yaw only (walking).

## CameraController

`CameraController` wraps a `Camera`:

- `MoveSpeed` (25 m/s free-fly), `WalkSpeed` (5 m/s walking), `FastMoveMultiplier` (4),
  `LookSensitivity` (0.0025 rad/pixel), `KeyboardLookSpeed` (1.6 rad/s).
- `GroundSampler` — optional `(x, z) => height` delegate. `SetMode(Walking)` lands the camera on
  the terrain at the current XZ (leaving walking lifts it by eye height so the view does not
  jump), and walking updates re-sample the ground so the camera follows the surface. The game
  wires this to `Terrain.GetHeight` clamped to the world water level.
- `Look(pixelDelta)` — `Yaw += dx * sensitivity`, `Pitch -= dy * sensitivity` (pitch clamped).
- `Rotate(deltaTime, yawInput, pitchInput)` — keyboard look scaled by `KeyboardLookSpeed × deltaTime`
  (pitch clamped).
- `Update(deltaTime, forward, right, up, fast)` — normalizes input length to ≤ 1 (no faster
  diagonals), scales by speed × delta, and applies free-fly (3D) or ground (XZ) movement.
  `fast` multiplies speed by `FastMoveMultiplier`.
- `CycleMode()` / `SetMode(mode)`.

## Game Input

`UnboundRealmsGame` updates the controller each frame:

- `F1` — toggle between free-fly and walking.
- `F2` — toggle the debug overlay (FPS, position, yaw/pitch, draw calls, triangles).
- `W/A/S/D` — forward/back/left/right.
- `E` or `Space` / `Q` or `LeftControl` — up/down (free-fly only; ignored while walking).
- `Shift` — fast movement.
- `Arrow Right/Left` — rotate yaw; `Arrow Up/Down` — rotate pitch.
- Hold right mouse button — mouse look (pixel delta).
- Aspect ratio is refreshed from the viewport each frame.

Camera updates only run in the 3D terrain view. Clicking a tile on the world map enters the
terrain view with the camera placed at that tile's surface (clamped to the water level) plus eye
height in free-fly mode and a slight downward pitch; `M` returns to the map view, and `Tab`
toggles between both views. Keyboard rotation and movement are disabled while the map is shown
so map clicks are not disturbed.
