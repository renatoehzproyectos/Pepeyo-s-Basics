# Level Editor (port de PlusLevelStudio al Map Editor de Pepeyo)

Objetivo: hacer mapas en Pepeyo se sienta igual que en LevelStudio. Convive con el Map Editor de parches (no se toca).

## Fase A - Modelo de datos (HECHA)
`Assets/Scripts/Modding/LevelEditor/`
- `LevelData.cs`: port de `EditorLevelData` + `BaldiLevel` (celdas, salas, areas, luces, puertas, ventanas, salidas/spawn,
  items, item spawns, objetos, tile objects, posters, estructuras, NPCs, ajustes de nivel). Solo datos, serializable con JsonUtility
  (arrays planos `index = x * sizeZ + z`, mismo orden que los archivos de LevelStudio).
- `LevelOps.cs`: logica de celdas igual que LevelStudio: paredes automaticas entre salas distintas, pintar/borrar rectangulos,
  agregar/borrar salas (la sala 1 es siempre el hall), limpieza de objetos huerfanos, spawn, validacion. Celda = 10 unidades.
- `ModManifest.levels[]` (formatVersion 3) + `ModValidator` (max 8 niveles, 100x100, 255 salas, 2000 objetos).

## Fase B - Constructor + cuadricula + salas (HECHA)
- `LevelMaterialLibrary` + `Resources/LevelMaterials.asset` (generado, con los materiales de la escuela: suelos, techos, paredes, posters, puertas).
  Menu `Pepeyo > Level Editor > Rebuild Material Library` lo regenera. Los quads de la escena son de 10x10 y las paredes de 10 de alto.
- `LevelCatalog`: salas H (hall), C (class), F (faculty), O (office), CL (closet), DR (cafeteria), LB (library) con texturas por defecto.
- `LevelBuilder`: genera suelo/techo/paredes (mesh combinada por material y por chunk de 10x10; paredes miran hacia su propia sala).
- `LevelEditorController`: escena creada en runtime (`LevelEditor`), camara (rueda/pellizco = zoom, 2 dedos o boton central = mover, derecho = orbitar),
  cuadricula, pincel de salas por rectangulo, borrador, borrar sala, punto (para el Logic Creator), deshacer/rehacer (Ctrl+Z), guardar en el mod.
- `LevelEditorUI`: columna izquierda (categorias), fila superior (herramientas), fila inferior (globales), abajo-derecha (guardar/deshacer/volver).
  Iconos finales pendientes: por ahora marcos de colores + texto con la fuente del juego.
- `MapEditorSession` ahora abre el Level Editor (el Studio, MobileControls y ModRuntime no cambian). El Map Editor antiguo
  (`MapEditorController/UI`) fue eliminado; `MapPatcher` se queda para que los mods viejos con `mapPatches` sigan funcionando.

## Siguientes fases
- C: puertas, ventanas, objetos, items, NPCs, notebooks, luces, posters, salida/spawn.
- D: selector, flechas de mover, borrar, deshacer/rehacer, guardar/cargar, boton PLAY, UI identica a LevelStudio (iconos y barras).
- E: estructuras avanzadas y ajustes de nivel/eventos.
