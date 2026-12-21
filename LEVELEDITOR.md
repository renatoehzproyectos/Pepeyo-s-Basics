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

## Fase C - Contenido (HECHA)
- `LevelContent`: catalogo de lo que se puede colocar. Categorias (columna izquierda): RM salas, DR puertas (puerta, puerta de facultad, puerta batiente, ventana, salida EX, inicio del jugador SP),
  IT items (los 11 del juego + punto de item aleatorio), NB notebooks, NPC personajes (Baldi, Principal, Playtime, Arts & Crafters, Gotta Sweep, 1st Prize, Bully), OBJ objetos (locker, escritorios, silla, mesa, maquinas).
- `LevelPlacement`: colocar / elegir / mover / rotar / borrar, con las mismas reglas de LevelStudio (puertas entre dos salas, salidas en el muro exterior del hall, un personaje de cada tipo, etc).
- `LevelVisuals`: lo que se ve en el editor (sprites del Asset Library cuando existen; cajas de color si no).
- `LevelPrefabLibrary` + `Resources/LevelPrefabs.asset`: prefabs de los 11 pickups (menu `Pepeyo > Level Editor > Rebuild Prefab Library`).
- Las ventanas y los posters se dibujan en el `LevelBuilder` (muro con material Window / de poster); puertas y salidas dejan el muro abierto.

## Fase D - Edicion + PLAY (HECHA)
- Herramientas: SEL (elegir y arrastrar para mover), X (borrar celdas), DEL (borrar objeto o sala), ROT (rotar lo elegido o lo que vas a colocar), DEL SEL, PT (punto del Logic Creator),
  TOP / RST (camara), CEIL (techo), SET (tamano del nivel), panel de sala (textura de suelo / pared / techo con < >), UNDO / REDO, LOAD (recargar del mod), SAVE, BACK.
- PLAY: carga la escena School, quita el edificio original y construye el nivel; clona las puertas, notebooks, muebles y salidas de la propia escuela, hornea un NavMesh en runtime para los NPC,
  coloca al jugador / NPC / items, y `GameControllerScript.requiredNotebooks` pasa a ser la cantidad de notebooks del nivel (antes era fijo 7). Boton EDITOR (F2) para volver.
- Reglas del juego: hace falta al menos 1 salida y el inicio del jugador. Baldi es obligatorio (si no pones uno, aparece en el hall mas lejano). Los NPC que no coloques no aparecen.

## Pendiente / ideas
- Luces y posters como herramientas del editor (el modelo y el builder ya los soportan).
- Estructuras avanzadas y eventos aleatorios de LevelStudio (teletransportadores, ventilas, palancas).
- Iconos finales en las fichas (ahora marcos de colores + texto, y sprites del Asset Library en items / notebooks / NPC).

## Studio y Mod Manager (visuales)
- El **Mod Manager** ahora es una cuadricula de fichas (una por mod, con ON / problemas) y un panel de acciones con fichas grandes: ON/OFF, EDIT, EXPORT, COPY, EARLIER/LATER (orden de carga), PROBLEMS, DELETE.
- El **Studio** es solo visual: carril izquierdo (CHARACTERS / RULES / MAP / FINISH) y paginas de fichas. Se quito de Pepeyo's Basics todo el modo de texto
  (Info, Dependencies, Library, Tuning, Guide, Check, Share y el "Expert text mode"); las dependencias y las comprobaciones siguen existiendo por dentro, pero se muestran como fichas (semaforo "ALL GOOD / n PROBLEMS").
- **Reglas**: editor por bloques `1. WHEN` / `2. ONLY IF` / `3. DO THIS`; cada ajuste es una ficha con icono y se elige con selectores de imagenes (`ModCreatorRules.cs`).
- **Mapa**: un mod nuevo abre el editor con el **mapa original de Baldi** (`Resources/OriginalSchoolLevel.json`, extraido de la escena School: 670 celdas, 16 salas, 23 puertas,
  4 salidas, 279 muebles, 16 items, 7 notebooks y los 7 personajes). En SET puedes volver a "ORIGINAL SCHOOL" o empezar un "BLANK LEVEL".

## Pagina GAME: modificar todo el juego (nuevo)
- `Tweaks.cs` + `Resources/TweakCatalog.json` + `UI/ModCreatorTweaks.cs`. El Studio tiene un nuevo icono GAME: grupos (jugador, reglas del juego, personajes, pantalla/HUD, mundo y luz, musica y sonido, puertas e items) -> la cosa -> el ajuste.
- Que se puede cambiar (por reflexion, sin escribir codigo): TODOS los numeros / interruptores / textos / vectores / colores publicos de los scripts del juego (PlayerScript, CameraScript, GameControllerScript, BaldiScript, Principal, Playtime...),
  y de los componentes de Unity: Camera (campo de vision, fondo), Light, AudioSource (volumen, tono, mute), CharacterController (tamano del cuerpo), NavMeshAgent (velocidad de los NPC), cualquier elemento de la
  interfaz (posicion, tamano, escala, color, texto, mostrar/ocultar) y la niebla / luz ambiente del mundo. Tambien "todas las puertas / notebooks / items / salidas" de una vez.
- Es solo datos (`ModManifest.tweaks`: objetivo + componente + ajuste + valor), validado por `ModValidator`; un mod descargado no puede ejecutar codigo. Se aplica 2 frames despues de cargar la escena (y otra vez al jugar un nivel propio).
- Limite honesto: lo que el codigo original tiene "quemado" dentro de las funciones (constantes en medio del codigo) no aparece hasta convertirlo en campo publico. Cualquier campo publico nuevo que agregues a un script aparece solo en la pagina GAME.
- Los textos del HUD que el propio juego reescribe cada frame (por ejemplo el contador de notebooks) pueden volver a su valor; cambia mejor su posicion, tamano o color.

## GAME interactivo (sin escribir coordenadas)
- **Editor de pantalla** (GAME > THE SCREEN): una vista 16:9 con cada pieza de la interfaz como una caja. Tocas una caja para elegirla, la **arrastras** para moverla y arrastras la **esquina naranja** para cambiar su tamano.
  Debajo: HIDE/SHOW, BIGGER/SMALLER, COLOUR, TEXT, TEXT SIZE, MORE SETTINGS y PUT BACK. Pestanas: IN GAME, PAUSE MENU, JUMP ROPE, HIGH SCORE. (`ModCreatorScreen.cs`, posiciones calculadas de la escena en `TweakCatalog.json`).
- **Deslizadores** en lugar de teclear: numeros (con `-`, `+`, HALF, DOUBLE y ORIGINAL), colores (RGBA + paleta) y vectores (un deslizador por eje). Muestran el valor original del juego. Tambien en las reglas
  (probabilidad, segundos, volumen, notebooks...). (`ModCreatorSheets.cs`)
- **Constantes del codigo ahora editables** (aparecen solas en GAME): Baldi (caida de enojo, tiempo entre golpes, enojo minimo, altura de vision...), jugador (culpa al correr, lentitud de Gotta Sweep, abrazo de 1st Prize, agotamiento,
  duracion de botas...), camara (angulo de mirar atras, **balanceo de cabeza**, **mas campo de vision al correr**), reglas del juego (stamina de notebook y Zesty Bar, alcance de interaccion, bloqueo de puertas, teletransportador, culpa al beber),
  minijuego (enojo por respuesta mala/perfecta), cinta (segundos), Principal, Playtime, Arts & Crafters, Gotta Sweep y Bully.
