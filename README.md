## Core Abstractions

### `SystemBehaviour<T>`

Abstract singleton base class for systems. Subclasses inherit lifecycle hooks and registry integration from `BaseSystemBehaviour`, reject duplicate instances on `Awake`, and expose a typed `Instance`.

* **Abstract base class:** `BaseSystemBehaviour` (inherits `MonoBehaviour`)
* **Virtual hooks (from `BaseSystemBehaviour`):** `Priority`, `TryClaimInstance()`, `ReleaseInstance()`, `OnAwake()`, `OnInitialize()`, `PostInitialize()`, `OnSystemDestroy()`

```csharp
using Generic.System;

public sealed class ExampleSystem : SystemBehaviour<ExampleSystem>
{
    public override int Priority => 10;

    public override void OnInitialize(){

    }

    public override void PostInitialize(){
        // Safe to read other Ready systems here.
    }
}

```

### `PausableBehaviour`

Abstract `MonoBehaviour` base class for scene-scoped pauseable objects. It registers with `PauseSystem` on enable, guards duplicate pause/resume calls, and auto-resumes before unregistering on disable.

* **Abstract base class:** `MonoBehaviour` (implements `IPausable`)
* **Virtual hooks:** `OnEnable()`, `OnDisable()`

```csharp
using Generic.Core.Abstract;

public sealed class EnemyAI : PausableBehaviour
{
    protected override void HandlePause(){
        // Stop movement, timers, or animations.
    }

    protected override void HandleResume(){
        // Restore movement, timers, or animations.
    }
}

```

## Systems, Bridges & UI

* **`LoadingSystem`**: Initializes registered systems in priority order with timeouts and late-loading batch support.
* **`SceneSystem`**: Manages gameplay scene replacements and additive menu scene loading, unloading, and switching.
* **`AudioSystem`**: Plays crossfaded music, pooled SFX/UI audio, and applies mixer volume changes.
* **`SceneBridge`**: Forwards validated scene-load requests from Unity/UI events to `SceneSystem`.
* **`LoadingScreen`**: Displays progress and status for initial loading and scene transitions.
* **`LateLoadingScreen`**: Shows a compact indicator for runtime late-loading batches outside scene transitions.