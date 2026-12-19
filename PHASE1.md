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
