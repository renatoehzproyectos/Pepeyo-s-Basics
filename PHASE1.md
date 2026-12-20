# Fase 1 – Base común (modding + multiplayer)

Nuevo: `Assets/Scripts/Modding/`
- `EventBus` / `GameEvents` – los scripts publican eventos; nadie se llama entre sí.
  Publicados hoy: `notebook.collected`, `game.spoop_mode` (aparece Baldi), `game.finale_mode`,
  `game.exit_reached`, `entity.spawned/despawned`, `property.changed`.
- `EntityId` – id estable por entidad/objeto (registro + `Find`). `entity.spawned` se dispara al activarse
  (así "aparece Baldi" = `entity.spawned` con id `Baldi`).
- `[Expose]` + `ExposedProperties` – leer/escribir propiedades por clave `"BaldiScript.speed"`
  (Studio, intérprete de mods, ajustes de sala del host). BaldiScript ya expone 7 propiedades.
- `Assets/link.xml` – evita que IL2CPP/WebGL recorte lo que usa la reflexión.

Editor: menú **Pepeyo > Modding > Assign Entity IDs (open scene)** y **Validate Entity IDs**.
Pasos en Unity: abrir `School.unity` → Assign → Validate → guardar la escena. (Repetir en TestRoom si se usa.)
Los ids ya asignados nunca se cambian.

Siguiente: Fase 2 – Mod Manager mínimo (menú + importar .zip + lista + activar sprites/propiedades).

---
# Fase 2 – Mod Manager mínimo

Nuevo (`Assets/Scripts/Modding/`): `ModManifest`, `ModStore` (instalar/validar/listar/activar/exportar/borrar),
`ModRuntime` (aplica sprites por nombre + propiedades al aparecer la entidad), `WebFileSystem` + `Plugins/WebGL/PepeyoMods.jslib`
(selector de .zip, descarga, flush a IndexedDB) y `UI/` (`ModManagerUI`, `ModMenuBootstrap`, `ModUISkin`).
Arte nuevo (misma fuente COMIC, mismo estilo y variante `_Selected`): `Texture2D/MenuTextures/ButtonTextures/Mods/`.
`Resources/ModUISkin.asset` referencia el arte por GUID (igual que MobileUISkin).

Formato (`mod.json` en la raíz del zip, solo .json y .png): id, name, version, author, description, dependencies,
spriteOverrides[{target,file}], propertyOverrides[{entity,key,value}].
Límites: zip 8 MB, 200 archivos, 4 MB/archivo, PNG ≤ 1024 px, sin rutas ".." ni extensiones raras.

El botón se añade solo al PlayMenu de la escena MainMenu (si ya existe un botón con el texto "mod manager", lo reutiliza).
Prueba rápida: importa `SampleMods/blue_shirt_baldi.zip` (Baldi con polera azul/pantalón verde) y `fast_baldi.zip`
(depende del anterior), actívalos y empieza una partida.

---
# Fase 3 – Logic Creator

Nuevo: `LogicEngine` (intérprete: evento → condiciones → acciones, solo datos), `ModValidator`, `LogicSchema` (catálogos cerrados),
`UI/ModCreatorUI` (Studio: pestañas Info / Entities / Logic) y `UI/StudioKit` (texto Comic, subrayado al seleccionar).
`mod.json` suma `entities[]` (copias de entidades con sus propios sprites/propiedades) y `logic[]` (reglas).
Eventos: game.start, entity.spawned/despawned, notebook.collected, game.spoop_mode, game.finale_mode, game.exit_reached.
Condiciones: notebooks_at_least, chance, entity_exists, property_compare.
Acciones: spawn_entity, set_property, teleport, despawn_entity, log.
Límites: 16 entidades creadas por mods a la vez, 64 ejecuciones por regla, ids reservados, máx. 128 reglas / 64 entidades.
Clones de Baldi: mismo nombre de GameObject ("Baldi", así el juego lo reconoce) y heredan enojo, oído y cinta anti-oído del original.
Entrada de texto: `window.prompt` en WebGL (funciona en móviles); campo uGUI en editor/escritorio.
Ejemplo: `SampleMods/double_trouble.zip` (regla "cuando aparece Baldi → generar BaldiClone", 4 m a su lado hasta tener el Map Editor).

---
# Fase 4 – Asset Library

Editor: menú **Pepeyo > Modding > Export Asset Catalog (with previews)** (o "metadata only").
Recorre todo el proyecto (sprites, sonidos, prefabs) y todas las escenas del Build Settings (entidades y objetos con EntityId,
sus propiedades [Expose] con valor actual y rango, y los sprites/sonidos que usan, incluidos los frames de animación).
Genera `Assets/Resources/catalog.json` y, con previews, `Assets/Resources/AssetLibraryData.asset` (referencias a sprites y sonidos;
entran en el build, así que ocupa algo más). Orden recomendado: Assign Entity IDs en cada escena -> Export Asset Catalog -> build.

Runtime: `AssetCatalog` (lee el catálogo; `LogicSchema` ya lo usa para la lista de entidades duplicables y las propiedades),
`SpriteExport` (cualquier Sprite -> PNG, incluso de atlas o texturas no legibles) y `UI/AssetLibraryUI`
(pestañas Entities / Objects / Sprites / Sounds, búsqueda, paginado, miniaturas, reproducir sonidos, exportar sprite como PNG).
Desde una entidad: "CREATE A MOD TEMPLATE" crea un mod con la copia de ese personaje y PNGs con sus sprites originales listos para editar.
Se abre desde Mod Creator > ASSET LIBRARY. Sin catálogo, el Studio usa la lista interna de respaldo.

---
# Fase 5 – Map Editor (sobre la escena School real)

Entrada: Mod Creator > pestaña **MAP** > "OPEN THE MAP EDITOR", o en una acción de generar/teletransportar > "PICK ON THE MAP".
Carga `School` con `MapEditorSession.Active = true`; `MapEditorController` apaga el juego (todos los scripts del juego salvo `Billboard`,
agentes NavMesh, HUD, controles táctiles, música, oclusión), muestra a todos los personajes (incluido Baldi) y crea una cámara libre.

- Cámara: 1 dedo = orbitar, pellizco = zoom, 2 dedos = desplazar. Ratón: botón izq./der. orbitar, rueda zoom, central/Shift = desplazar. TOP VIEW / RESET VIEW / FOCUS / CEILING (techos ocultos por defecto).
- Tocar: raycast (con SphereCast más grande si el dedo falla) -> **punto** (COPY COORDINATES; si viene del Logic Creator, USE THESE COORDINATES y vuelve con la acción rellenada) y **objeto** (cuerpo de Baldi = Baldi, por su EntityId; SELECT PARENT para subir en la jerarquía).
- Editar: mover con el dedo, nudges por eje con paso configurable, rotar 15°, escribir posición/rotación, ocultar/mostrar, BLOCK AI PATHS (NavMeshObstacle que carva), RESET, y propiedades `[Expose]` de personajes (se ven al instante).
- Todo se guarda en el mod: `mapPatches[]` (ruta de jerarquía estable `Environment/Objects/Locker#3`, valores en mundo) y `propertyOverrides`. Se aplican al cargar School antes de cualquier Start(), así que los NPC movidos empiezan en su nuevo sitio.
- Limitación conocida: el NavMesh horneado no se regenera; un objeto movido deja su hueco antiguo "caminable". BLOCK AI PATHS cubre el sitio nuevo.
- Volver (BACK) guarda si hay cambios y reabre el Studio donde estabas.
- Nuevos: `MapPatch` en el manifiesto, `MapEditor/` (Session, Patcher+MapPath, Controller, UI), `Resources/MapEditorLine.mat`, `PepeyoMods_Copy` (portapapeles) en el jslib. `MobileControls` se aparta mientras el editor está activo.

---
# Fase 6 – Mod Manager final (formato 2)
Ver `MODDING.md`: sonidos (.wav), importar PNG/WAV, propiedades del jugador y de todos los personajes/objetos, nuevos eventos/condiciones/acciones,
Mod Creator con categorías y subcategorías, Mod Manager con orden de carga/Check/duplicar, Asset Library con "use in a mod" y Prefabs.
Nuevos: `WavTools`, `ModCheck`, `ModSpeedScale`, `ModOverlay`. Eventos publicados por el juego: `item.collected` (GameControllerScript.CollectItem), `door.opened` (DoorScript.OpenDoor).

---
# Fase 5 – Ficha por entidad (ENTITIES > Sheet)
Solo cambia `UI/ModCreatorUI.cs` (la categoría CHARACTERS pasa a ENTITIES y gana la pestaña Sheet; Copies y Tuning siguen igual).
Una entidad elegida concentra copias (xN), sprites, sonidos, propiedades (con `max`/`inf`), reglas rápidas y activar/exportar.
BuildSprites/BuildSounds aceptan un filtro por entidad; el formato de mod.json no cambia (los mods existentes funcionan igual).
Pendiente (siguientes fases): evento "intento de abrir puerta", soda infinita (propiedad de ítems), reglas rápidas generales (mensaje, ítem), cambio de sprites en bloque.

---
# Fase 6 – Modo visual (riel de iconos y fichas)
Nuevos: `UI/VisualKit.cs`, `UI/ModCreatorVisual.cs` (ModCreatorUI ahora es `partial`), 29 iconos en `Resources/ModIcons/`.
ModCreatorUI: abre en modo visual salvo cuando se vuelve del Map Editor o de una regla; la pestaña "VISUAL" y el icono ADVANCED alternan entre ambos modos.
Pendiente: editor de reglas por bloques, editor de mapa con paleta de iconos, lista de mods visual, reglas rápidas generales.

---
# Fase 6.1 – Arreglos del modo visual
- Scroll: `ScrollKeep` (VisualKit.cs) recuerda la posición al reconstruir una pantalla tras un toque (Creator y Asset Library); solo vuelve arriba si cambia de página/entidad/pestaña.
- Selectores en fichas (`DrawVisualPicker`), lista de mods en fichas (`VisModList`), Asset Library en fichas (`AssetLibraryUI` reescrita; tocar un sonido lo reproduce).
- Se quitó ADVANCED del riel y la pestaña de texto "Sheet"; el modo texto queda en FINISH > EXPERT TEXT MODE hasta que existan el editor de reglas por bloques y el de mapa.

---
# Fase 6.2 – Iconos de PlusLevelStudio
197 PNG en `Resources/ModIcons/Studio/` (+ .meta con filtro Point). `VisualKit.Glyph` busca primero en ModIcons y luego en Studio; `VisualKit.StudioIcon(id)` elige el icono de un personaje/objeto por su id (Baldi→npc_baldi, FirstPrize→npc_prize, puertas, cuadernos, casilleros...). Usado en fichas de entidades, rail, selectores y Asset Library.
