# Base Frametime Optimizer

Reduces frametime spikes and improves FPS in building-heavy Valheim bases without changing gameplay or breaking structural integrity.

## Optimizations (100% client-side)
- **Base Light Shadow Budget**: Keeps shadows enabled only on the closest 4 torches/braziers/hearths within 20m, eliminating hundreds of redundant point-light shadow map passes per frame.
- **Light Flicker Distance Culling**: Pauses flicker animation on base lights beyond 35m.
- **WearNTear Stagger & Frame Budget**: Staggers settled building piece structural/cover checks over a 5s interval and caps updates at 30/frame (newly placed pieces still update immediately).
- **Smoke Soft Cap**: Speeds up fadeout on excess smoke spheres above 30 active instances.
- **Base Streaming Smoothing**: Caps `ZNetScene` object instantiation per frame while playing so approaching huge bases doesn't cause hitching.
- **Configurable**: All limits can be tuned in `BepInEx/config/com.wwwubster.baseoptimizer.cfg`.
