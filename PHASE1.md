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
