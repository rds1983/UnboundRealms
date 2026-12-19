# Camera

`Rendering/Camera.cs` and `Rendering/CameraController.cs` provide the forward-rendering camera.

## Camera

`CameraMode`: `FreeFly`, `FirstPerson`, `ThirdPerson`.

| Property | Default | Notes |
|---|---|---|
| `Mode` | `FreeFly` | selects how `Position` is interpreted |
| `Position` | `(0, 0, 0)` | free-fly position, or player ground anchor in first/third person |
| `Yaw` | `0` | radians; 0 faces `-Z` |
| `Pitch` | `0` | radians, clamped to `±(π/2 - 0.01)` |
| `FieldOfView` | `π/4` | vertical FOV in `(0, π)` |
| `NearPlane` / `FarPlane` | `0.1` / `5000` | `0 < near < far` |
| `AspectRatio` | `16:9` | positive; use `SetAspectRatio(width, height)` |
| `EyeHeight` | `1.7` | meters; first-person eye and third-person pivot height |
| `ThirdPersonDistance` | `8` | meters behind the pivot |

Basis vectors: `Forward` from yaw/pitch (yaw 0 → `-Z`), `Right = normalize(cross(Forward, Up))`,
`Up = normalize(cross(Right, Forward))`.

View positions per mode:

- **FreeFly** — `ViewPosition = Position`, `ViewTarget = ViewPosition + Forward`.
- **FirstPerson** — `ViewPosition = Position + WorldUp * EyeHeight`,
  `ViewTarget = ViewPosition + Forward`.
- **ThirdPerson** — `pivot = Position + WorldUp * EyeHeight`,
  `ViewPosition = pivot - Forward * ThirdPersonDistance`, `ViewTarget = pivot`.

`View = Matrix.CreateLookAt(ViewPosition, ViewTarget, Vector3.Up)`,
`Projection = Matrix.CreatePerspectiveFieldOfView(FieldOfView, AspectRatio, NearPlane, FarPlane)`,
`ViewProjection = View * Projection`.

Movement helpers: `Move(delta)`, `MoveFreeFly(forward, right, up)` along the camera basis, and
`MoveGround(forward, right)` on the XZ plane using yaw only (first/third person).

## CameraController

`CameraController` wraps a `Camera`:

- `MoveSpeed` (25 m/s), `FastMoveMultiplier` (4), `LookSensitivity` (0.0025 rad/pixel).
- `Look(pixelDelta)` — `Yaw += dx * sensitivity`, `Pitch -= dy * sensitivity` (pitch clamped).
- `Update(deltaTime, forward, right, up, fast)` — normalizes input length to ≤ 1 (no faster
  diagonals), scales by speed × delta, and applies free-fly (3D) or ground (XZ) movement.
  `fast` multiplies speed by `FastMoveMultiplier`.
- `CycleMode()` / `SetMode(mode)`.

## Game Input

`UnboundRealmsGame` updates the controller each frame:

- `F1` — cycle free-fly → first person → third person.
- `W/A/S/D` — forward/back/left/right.
- `E` or `Space` / `Q` or `LeftControl` — up/down (free-fly only).
- `Shift` — fast movement.
- Hold right mouse button — mouse look (pixel delta).
- Aspect ratio is refreshed from the viewport each frame.

The camera is not drawn yet; terrain meshing and the 3D renderer consume it next.
