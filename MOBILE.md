# Mobile support

The game now runs on phones/tablets in the browser (WebGL), landscape.

## Controls
- **Left side**: floating joystick (analog movement). **Right side**: drag to look.
- **Tap** an object (notebook, door, item) to interact with it, or aim the reticle and press **ACT**.
- Hand = interact, **ITEM** uses the selected item, running legs toggle sprint, mirror (hold) looks behind, **II** pauses.
- **Inventory**: tap a slot of the game's own item bar (top-right) to select it, tap it again to use it.
- Jump rope (Playtime): a big **JUMP** button appears (or tap anywhere).
- Math notebooks use the on-screen keypad (no OS keyboard).
- Settings use the game's own menus: *Turn Sensitivity* (look speed) and *UI Size* (button size) under Options > Controls.

## What was added
- `Assets/Scripts/Mobile/*` – touch UI built at runtime (no scene edits), drawn only with the game's own art/font via `Resources/MobileUISkin.asset` (references `HudTextures/MobileSprites/*`, `OptionsTextures/Stick.png`, `Font/COMIC.ttf` by GUID; nothing duplicated).
- `InputManager` – virtual held/pulse input (also fixed `SimulateKey`, which never took effect).
- Gameplay scripts: drag-look, analog stick, tap-aimed raycasts (`MobileInput.AimRay`), no pointer-lock on touch.
- `Assets/WebGLTemplates/PepeyoMobile` – mobile page: viewport/safe areas, "Tap to play" gate (audio unlock,
  fullscreen, landscape lock, wake lock), rotate prompt, DPR cap 1.5, PWA manifest/icons.
- `Assets/Plugins/WebGL/PepeyoMobile.jslib` – touch detection + vibration.
- `BuildScript` selects the template and mobile-friendly WebGL settings (file-name hashes, memory, caching).
- Original mobile menus (`ControlsButtonMobile`, UI size) are enabled automatically on touch devices.

## Testing
- Editor: menu **Pepeyo > Mobile > Simulate Touch UI in Editor**, then Play (mouse = one finger).
- Browser: add `?mobile=1` to the URL (or `?mobile=0` to force desktop), `?dpr=1` to override render scale.
- Not compiled in Unity here: first open in Unity 6000.0.62f1 and check the Console.
