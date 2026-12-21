# Pepeyo's Basics – Guía de mods (versión final, formato 2)

Un mod es un `.zip` con `mod.json` en la raíz y archivos **.png** y **.wav**. Los mods nunca ejecutan código: solo datos.
Los mods del formato 1 siguen funcionando sin cambios.

## Cómo está organizado el menú

**Mod Manager** (menú principal)
- Lista de mods con filtro ALL / ENABLED / DISABLED, `(!)` si el mod tiene errores.
- Detalles: contenido, orden de carga, tamaño, EDIT IN THE CREATOR, CHECK FOR PROBLEMS, MAKE A COPY, MOVE UP/DOWN (el mod que carga después gana), ON/OFF, Export, Delete.
- Import (.zip), Creator, LIBRARY (Asset Library).

**Mod Creator** – barra de categorías + subcategorías
| Categoría | Subcategorías | Qué hace |
|---|---|---|
| INFO | Details, Dependencies | nombre, versión, autor, descripción; mods requeridos |
| ASSETS | Sprites, Sounds, Library | reemplazar cualquier sprite o sonido (importar PNG/WAV o partir de uno del juego) |
| ENTITIES | **Sheet**, Copies, Tuning | **Sheet = ficha por entidad** (ver abajo). Copies/Tuning: la vista clásica por categoría |
| WORLD | Map, Objects | Map Editor sobre la escuela real; propiedades de puertas, cuadernos, etc. |
| LOGIC | Rules, Guide | reglas WHEN / IF / THEN con listas buscables; guía de todos los bloques |
| FINISH | Check, Share | revisión de problemas y limpieza; exportar .zip, copiar, activar, borrar |

**Asset Library**: pestañas Entities, Objects, Sprites, Sounds, Prefabs. Un sprite o sonido se puede exportar (PNG/WAV) o enviar directo a un mod con *USE IN A MOD*.

## mod.json (formato 2)
```json
{
  "formatVersion": 2, "id": "mi_mod", "name": "...", "version": "1.0.0", "author": "...", "description": "...",
  "dependencies": ["otro_mod"],
  "spriteOverrides":   [ { "target": "Baldi_Slap0000", "file": "sprites/Baldi_Slap0000.png" } ],
  "soundOverrides":    [ { "target": "BAL_Slap",       "file": "sounds/BAL_Slap.wav" } ],
  "propertyOverrides": [ { "entity": "Player", "key": "PlayerScript.maxStamina", "value": "200" } ],
  "entities": [ { "id": "BaldiCopy", "baseEntity": "Baldi", "spriteOverrides": [], "soundOverrides": [], "propertyOverrides": [] } ],
  "logic": [ { "id": "rule_1", "name": "...", "enabled": true, "once": false, "on": "game.start", "onEntity": "", "conditions": [], "actions": [] } ],
  "mapPatches": []
}
```
`target` es el nombre original del sprite/clip (míralo en la Asset Library). Los reemplazos de sprites conservan el tamaño en pantalla y las animaciones.

## Modo visual del Creator (Fase 2)
Al abrir un mod ahora ves un **riel de iconos** a la izquierda y páginas hechas de **fichas con imagen**:
- **ENTITIES**: eliges una cara (personaje, tus copias, o OBJECTS para puertas/cuadernos…). Debajo salen sus acciones (COPY IT / DELETE COPY), sus **sprites** como miniaturas (toca uno → REPLACE WITH MY PNG / EXPORT / BACK TO ORIGINAL), sus **sonidos** (PLAY / REPLACE / EXPORT), sus **propiedades** como fichas con el valor actual (toca para cambiar; escribe `max` para el tope) y sus **reglas** con atajos "WHEN… CHANGE IT" y "WHEN… APPEAR".
- Los selectores ("¿qué personaje?", "¿cuándo ocurre?", "¿qué propiedad?") son cuadrículas de fichas con imagen, con búsqueda y páginas. La lista de mods y la **Asset Library** también son fichas (tocar un sonido lo reproduce).
- **RULES**: cada regla es una ficha; "NEW RULE" abre el editor de reglas. (El editor por bloques llega en la siguiente fase.)
- **MAP**: abre el editor de mapa y lista los cambios del mod.
- **FINISH**: ON/OFF, exportar .zip, copiar, borrar, nombre/versión/autor/descripción y la revisión de errores.
- El modo experto de texto **ya no existe**: todo el Studio es visual (fichas con iconos). Las reglas se arman con bloques CUANDO / SOLO SI / HAZ ESTO.
Los personajes y objetos usan los iconos de **PlusLevelStudio** (`Assets/Resources/ModIcons/Studio/`, 190+ PNG de 32 px; ver `CREDITS.txt`: pedir permiso a los autores antes de publicar). Los demás iconos son PNG de 128 px en `Assets/Resources/ModIcons/` (se pueden reemplazar por otros del mismo nombre). Código: `UI/VisualKit.cs` (fichas y marcos) y `UI/ModCreatorVisual.cs` (páginas).

## Ficha por entidad (ENTITIES > Sheet) – Fase 1
Eliges una entidad (Baldi, Player, una puerta, una copia tuya…) y en una sola pantalla tienes:
- **Copies**: copiar la entidad 1 a 8 veces de una vez (Baldi2, Baldi3…) o con nombre propio (Idlab). Una copia de una copia hereda sprites, sonidos y propiedades.
- **Sprites / Sounds**: solo los de esa entidad; *REPLACE A SPRITE/SOUND WITH MY PNG/WAV* (eliges cuál y subes el archivo).
- **Properties**: cambiar una propiedad; escribe `max` (o `inf`) para el valor más alto permitido y `min` para el más bajo. Si la entidad tiene copias, pregunta si se aplica a una sola o a toda la familia.
- **Rules**: reglas que mencionan a la entidad (abrir en LOGIC) y dos atajos que arman la regla por ti: *WHEN … THEN CHANGE A PROPERTY* y *WHEN … THEN MAKE IT APPEAR* (coordenadas, punto en el mapa o junto a Baldi). Con "notebook collected" pregunta cuántos cuadernos.
- **Finish**: activar/desactivar y exportar .zip sin cambiar de pestaña.

## Novedades de la versión final
- **Sonidos**: `soundOverrides` global y por copia. Solo `.wav` (PCM 8/16/24/32 bit o float, mono/estéreo, 8–48 kHz, máx. 90 s).
- **Importar archivos desde el dispositivo** (PNG/WAV) dentro del Creator, o partir de un asset del juego (se copia el original para editarlo).
- **Propiedades de todo**: jugador (`Player`: velocidades, stamina), todos los personajes con `Speed multiplier` (los que usan NavMeshAgent), 1st Prize (velocidades), puertas y cuadernos (distancia). El catálogo ya no oculta propiedades nuevas.
- **Eventos nuevos**: `item.collected`, `door.opened`, `game.timer` (cada 5 s).
- **Condiciones nuevas**: `has_item`, `seconds_at_least`.
- **Acciones nuevas**: `show_message`, `play_sound` (sonido del juego o .wav del mod, 2D o en una posición), `give_item`, `collect_notebook`, `lock_door`, `unlock_door`.
- **Orden de carga** editable y detección de conflictos; **Check** con avisos (nombres que no existen, proporciones distintas, archivos sin uso).
- Mods: duplicar, límites ampliados (zip 24 MB, 400 archivos, 6 MB por archivo).

## Límites de seguridad
Zip 24 MB · 400 archivos · 64 MB descomprimido · 6 MB por archivo · PNG ≤ 1024 px · solo `.json .png .wav` · sin rutas `..` · 128 reglas · 64 copias de personajes · 16 spawns simultáneos.

## Ejemplos (`SampleMods/`)
`blue_shirt_baldi`, `fast_baldi`, `double_trouble`, **`beep_slap`** (sonido), **`starter_pack`** (mensajes, ítem, sonido, stamina del jugador).

## Catálogo de assets
`Assets/Resources/catalog.json` (+ `AssetLibraryData.asset`) lo genera el workflow **export-catalog** (Actions > Run workflow) o el menú Unity *Pepeyo > Modding > Export Asset Catalog (with previews)*. Hay que volver a generarlo cuando se añadan sprites, sonidos o personajes al juego.

## New general-purpose blocks (rules)
- **WHEN**: a key is pressed, the player gets close, a signal is received, a variable changes, a projectile hits someone. Every rule also has a **cooldown**.
- **ONLY IF**: variable compare, distance is below.
- **DO**: wait, set/add variable, send signal, permanent text (`{variable}` shows its value), show/hide PNG, screen flash, camera shake, camera zoom, fog, looping music, animate (scale/spin/bob), push/dash, freeze, shoot a PNG projectile, end the game.

## More blocks
jump, car-style driving (signal `wall_bump`), bars, touch buttons, custom items (give/place, "a mod item is used", "player holds mod item"), PNG-frame cutscenes (signal `cutscene_end`), screen shaders, "menu opens", "key pressed just now" (parry windows), tween easing/loop, bouncing and animated projectiles.
Video files are not supported: export the video to PNG frames plus one WAV (mod limits: 400 files, 24 MB).
