# CONTINUIDAD – PERSONAJE BASE CRISISVR
_Última actualización: 2026-11-29 03:44 (sesión 10: reemplazo de los 14 en Acto1 verificado, parpadeo al sentarse corregido, Act1ProjectReturn probado; ver sección 13; plan de Miguel/Rodrigo/pasillo en sección 14)_

Objetivo: corregir proporciones del cuerpo (torso, brazos, piernas, manos, pies) del personaje base de estudiante adolescente, **sin tocar cabeza, rostro ni cabello**, adaptando rig/pesos, conservando las 4 animaciones y las expresiones, y actualizando el prefab de Unity.

<!-- BEGIN:ESTADO -->
## 1. ESTADO ACTUAL
- **Sesión 10 (ver sección 13):** los 14 alumnos nuevos YA están colocados en `Alumno_01..14` de Acto1 (el modelo antiguo queda desactivado como `_Legacy_Antiguo`); parpadeo al sentarse corregido en `Act1StudentRigDriver`; test PlayMode de la secuencia de Acto 1 PASA; protegidos intactos. **Siguiente:** aprobar el plan de la sección 14 (Miguel, Rodrigo y 3 personas del pasillo).
- **Modelo base (sesiones 1-4): COMPLETO y sin cambios** (FBX v5, prefab `CVR_PersonajeBase`, controller, materiales base).
- **Piloto `CVR_Est_01_Piloto`: APROBADO, NO modificar.** Est_02…Est_14 CREADOS en la sesión 9 (ver 12.1).
- **Sesión 7 (mini-prueba vertical de variantes, 1 peinado + 1 chompa casual + 1 lentes): Blender COMPLETO y verificado; Unity A MEDIAS.** Hecho: copia de trabajo `CrisisVR_Variantes.blend`, 3 piezas, 3 FBX de catálogo exportados e importados en Unity (solo los FBX y sus .meta). **NO hecho: acople en Unity (`CVRAttachPiece`), variante `CVR_Est_Prueba_Catalogo`, prueba de las 4 animaciones/expresiones en Unity y capturas** (ver sección 11). Motivo: en la última tanda el MCP de Unity no estaba conectado; solo se pudo verificar por archivos y en Blender.
- **Errores encontrados que corregir:** ninguno confirmado. Hay 3 puntos a revisar con los ojos en las capturas (sección 11.4).
- **Sesión 8 (Unity conectado): U1-U5 HECHOS Y VERIFICADOS** (ver 11.6). La variante `CVR_Est_Prueba_Catalogo` (peinado + chompa + lentes) reproduce los 4 clips y las expresiones sin errores; 7 capturas nuevas revisadas visualmente por Claude. Archivos protegidos intactos (MD5 igual al informe) y Acto1 sin modificar (dirty=false).
- **Siguiente:** visto bueno visual del usuario sobre las capturas `prueba_catalogo_unity_*.png` (decidir los 2 puntos estéticos de 11.6). U6 (borrar la variante de prueba) solo si el usuario lo pide.
<!-- END:ESTADO -->


<!-- BEGIN:SESION9 -->
## 12. SESIÓN 9 (reanudación 2026-11-29 ~02:45) — HALLAZGOS POR INSPECCIÓN DE ARCHIVOS
_Solo lectura. Unity MCP NO estaba disponible para Claude en esta sesión: nada de lo de Unity se verificó en vivo._
- **Avance real NO anotado antes (sesión intermedia, 22:02-02:36):** catálogo ampliado y exportado a `export_unity\catalogo\` e importado a Unity (`.meta` creados 02:28-02:36) en `Assets/_Project/Art/Characters/Catalogo/{Cabello,Ropa,Accesorios}/`. Piezas (Blender OK según `build_result_*_v2.json`, 0 penetraciones en las 4 animaciones, holgura de expresiones >=3 mm en peinados):
  - Peinados nuevos (6): Lateral, Ondulado_Medio, Bob, Cola_Alta, Coletas_Dobles, Largo_Liso (+ Quiff de la mini-prueba + Casquete del base).
  - Ropa nueva (3): Hoodie, Casaca, Cardigan (+ Chompa_Casual de la mini-prueba). Hoodie NO combinar con pelo largo.
  - Accesorios nuevos (5): Lentes_Cuadrados, Gorra, Gorro_Lana, Audifonos, Lazo (+ Lentes_Redondos). Compatibilidades en `scripts_variantes\catalogo_piezas.json`.
  - Copia de trabajo `CrisisVR_Variantes.blend` modificada 02:35 (MD5 6cd78b96ccb5df9caf8f68a585fea272).
- **Faltan del plan original (10.E):** falda escolar, short, chaleco, trenzas, mochila, pulsera/reloj (y chompa escolar/uniforme).
- **Unity — NO hecho:** Est_02…Est_14 no existen; las piezas nuevas no tienen verificación de acople en Unity registrada; no hay carpetas de organización de los 14 estudiantes. Siguen solo `CVR_Est_01_Piloto` y `CVR_Est_Prueba_Catalogo` (temporal).
- **Protegidos (MD5 verificado ahora, IGUAL a 11.2):** maestro .blend, FBX v5, `CVR_PersonajeBase.prefab`, piloto, controller, `Acto1.unity`.
- **Blender vivo:** tiene abierto el MAESTRO con cambios en memoria sin guardar (is_dirty). NO guardar. El archivo en disco coincide con el MD5 protegido.
- **Documentos:** `AGENTS.md` está en `files\AGENTS.md` y `GDD.txt` en `Docs\GDD.txt` (no en la raíz). El GDD no define a los 14 estudiantes de relleno (solo Miguel, Rodrigo, Lucía, Andrés, Mateo); el aula usa `Alumno_01..14` como bloques.

**12.1 RESULTADO: 14 ESTUDIANTES COMPLETOS Y VERIFICADOS EN UNITY (sesión 9)**
Decisiones del usuario: mini-prueba APROBADA (Quiff intacto); sin piezas de uniforme (son universitarios); usar el catálogo actual; variedad M/F; sin repetidos. Fuente de verdad del reparto: `scripts_variantes\roster_estudiantes_02_14.csv`.
Respaldo previo: `RESPALDOS_CRISISVR\UNITY_antes_sesion9\` (Prefabs, Materials, Scripts/Characters, Catalogo, PersonajeBase). Capturas: `RESPALDOS_CRISISVR\capturas\estudiantes_roster_*.png`.
Prefabs: `Assets/_Project/Prefabs/Estudiantes/CVR_Est_NN_<nombre>.prefab` (Variant de `CVR_PersonajeBase`). Materiales: `Assets/_Project/Materials/Estudiantes/Est_NN/CVR_MAT_EstNN_{Skin,Hair,Top,Bottom,Shoes[,Accent,Accessory,TopInner]}.mat` (independientes, ninguno compartido).
| ID | Prefab | Gén. | Escala | Peinado | Prenda | Accesorios |
|---|---|---|---|---|---|---|
| 01 | `CVR_Est_01_Piloto` (intacto) | M | 1.00 | Casquete | camiseta | - |
| 02 | `CVR_Est_02_Lateral_Hoodie` | M | 1.03 | Lateral | Hoodie mostaza | lentes cuadrados |
| 03 | `CVR_Est_03_Bob_Cardigan` | F | 0.97 | Bob | Cardigan vino (interior crema) | - |
| 04 | `CVR_Est_04_Quiff_Casaca` | M | 1.05 | Quiff | Casaca oliva | audífonos |
| 05 | `CVR_Est_05_Cola_Chompa` | F | 1.00 | Cola alta | Chompa menta | lentes cuadrados |
| 06 | `CVR_Est_06_Largo_Casaca` | F | 0.96 | Largo liso | Casaca negra | lentes redondos |
| 07 | `CVR_Est_07_Ondulado_Cardigan` | M | 1.02 | Ondulado | Cardigan gris azulado (interior blanco) | gorro de lana |
| 08 | `CVR_Est_08_Coletas_Hoodie` | F | 0.95 | Coletas dobles | Hoodie rosa | - |
| 09 | `CVR_Est_09_Lateral_Chompa` | M | 1.04 | Lateral | Chompa azul rey | gorra |
| 10 | `CVR_Est_10_Ondulado_Casaca` | F | 1.00 | Ondulado | Casaca ciruela | lentes redondos + lazo |
| 11 | `CVR_Est_11_Casquete_Hoodie` | M | 1.01 | Casquete (base) | Hoodie celeste | audífonos |
| 12 | `CVR_Est_12_Largo_Cardigan` | F | 0.98 | Largo liso | Cardigan beige (interior terracota) | lentes cuadrados |
| 13 | `CVR_Est_13_Quiff_Camiseta` | M | 1.00 | Quiff | camiseta naranja | lentes redondos |
| 14 | `CVR_Est_14_Bob_Camiseta` | F | 0.99 | Bob | camiseta crema | gorra |
Totales: 7 M / 7 F. Combinaciones peinado+prenda+accesorios todas distintas; pieles, cabellos, prendas, pantalones y zapatos con paletas distintas.
**Verificación (Unity 6000.3.9f1, MCP conectado):** 14/14 Variant de `CVR_PersonajeBase`; mismo controller y avatar; 25 huesos por pieza sin nulos, bindposes diff 0.000000; slots de material resueltos; `CVRFaceExpressions.Initialize=True` en los 14; 4 clips muestreados sin NaN, pies en y=0.00 en todos (alturas de pie 1.55-1.80 m según escala; sentado 1.20-1.41 m); firmas visuales únicas; consola 0 errores (2 avisos ajenos); `Acto1` dirty=false. Revisión visual por Claude de los 14 en dos filas (capturas `estudiantes_roster_*`).
**Protegidos (MD5 verificado tras construir):** maestro .blend, FBX v5, `CVR_PersonajeBase.prefab`, piloto Est_01, controller, `Acto1.unity`, materiales de Est_01 y base: IGUALES a antes de empezar. Se cerró la escena temporal sin guardar `__CVR_TMP_Catalogo` (residuo de la sesión intermedia).
**Observaciones estéticas (opcionales, no son errores):** Est_08 (coletas dobles) se ve algo juvenil; el Hoodie no se combina con pelo largo (respetado); peinados nuevos sin shape keys (Happy/Surprise/Fear/Worry no los mueven). Sin probar: Play Mode/VR, sentados en sillas de Acto1 (no se colocó nada en Acto1).
**Pendiente / siguiente:** (a) visto bueno visual del usuario del reparto; (b) `CVR_Est_Prueba_Catalogo` + `Materials/Estudiantes/Est_Prueba` siguen como TEMPORALES (borrar solo si el usuario lo pide); (c) colocar a los 14 en `Alumno_01..14` de Acto1 SOLO cuando el usuario lo pida (offset de asiento 0.377 x escala de raíz).

<!-- END:SESION9 -->

<!-- BEGIN:ARCHIVOS -->
## 2. RUTAS, ARCHIVOS Y RESPALDOS
| Elemento | Ruta |
|---|---|
| Proyecto Unity (6000.3.9f1) | `C:\Users\USER\CrisisVR` |
| Blender (5.1.2) carpeta de trabajo | `C:\Users\USER\Desktop\modelado tesis` |
| Modelo base (corregido, guardado, MAESTRO para variantes) | `...\modelado tesis\CrisisVR_Personaje_Base.blend` |
| **RESPALDO ORIGINAL Blender (no tocar)** | `...\modelado tesis\RESPALDOS_CRISISVR\CrisisVR_Personaje_Base_ORIGINAL.blend` |
| Respaldos del export Blender | `RESPALDOS_CRISISVR\CrisisVR_Personaje_Export_ORIGINAL.blend`, `FBX_ORIGINAL_antes_correccion_proporciones.fbx` |
| **Respaldo Unity ORIGINAL** | `RESPALDOS_CRISISVR\UNITY_ORIGINAL_PersonajeBase\` (FBX, prefab, controller + metas; fuera de `Assets/`) |
| Informes anteriores | `RESPALDOS_CRISISVR\CONTINUIDAD_PERSONAJE_CRISISVR_antes_de_sesion3.md` y `..._antes_de_sesion4.md` |
| Capturas Unity (sesión 4) | `RESPALDOS_CRISISVR\capturas\unity_sentado_perfil.png`, `unity_sentado_frente.png`, `unity_de_pie_entre_alumnos.png`, `unity_puerta.png` (+ `original_frente/perfil.png` del modelo antiguo) |
| FBX v5 (origen) | `...\export_unity\CrisisVR_PersonajeBase.fbx` + `export_result_v5.json` + `blender_shapekeys_v5.json` (script v5 no guardado = export_script_v4.py con global_scale=0.70, sin VAR_CABELLO, shape keys del cuerpo vaciadas, acción AN_00_Idle_Stand) |
| FBX en Unity | `Assets/_Project/Art/Characters/PersonajeBase/CrisisVR_PersonajeBase.fbx` (= v5, importado) |
| Controller | `Assets/_Project/Art/Characters/PersonajeBase/PersonajeBase.controller` (sin cambios; 4 estados, sin parámetros ni transiciones) |
| Prefab | `Assets/_Project/Prefabs/PersonajeBase/CVR_PersonajeBase.prefab` (raíz escala 1,1,1) |
| Escena aula | `Assets/Scenes/Acto1.unity` (sin cambios) |
| Prefab piloto (Variant) | `Assets/_Project/Prefabs/Estudiantes/CVR_Est_01_Piloto.prefab` |
| Materiales piloto | `Assets/_Project/Materials/Estudiantes/Est_01/CVR_MAT_Est01_{Skin,Hair,Top,Bottom,Shoes}.mat` |
| Capturas piloto (sesión 5) | `RESPALDOS_CRISISVR\capturas\piloto_1..4_*.png` |
| Respaldo del informe previo a sesión 5 | `RESPALDOS_CRISISVR\CONTINUIDAD_PERSONAJE_CRISISVR_antes_de_sesion5.md` |
| Este informe | `C:\Users\USER\CrisisVR\CONTINUIDAD_PERSONAJE_CRISISVR.md` |

**Archivos de Unity modificados en total:** solo el FBX (reemplazado) y el prefab (una línea: escala raíz 1.7 -> 1; verificado por diff contra el respaldo). `.meta`, controller y escenas idénticos al original.
**Para revertir Unity:** copiar de vuelta FBX y prefab desde `UNITY_ORIGINAL_PersonajeBase\`.
**Añadidos aditivos (sesiones 7-8, no tocan nada anterior):** 3 FBX de catálogo en `Assets/_Project/Art/Characters/Catalogo/`; `Assets/_Project/Scripts/Characters/Editor/CVRAttachPiece.cs` (herramienta de Editor, namespace `CrisisVR.EditorTools`); prefab `Assets/_Project/Prefabs/Estudiantes/CVR_Est_Prueba_Catalogo.prefab` (Variant de `CVR_PersonajeBase`, TEMPORAL); materiales `Assets/_Project/Materials/Estudiantes/Est_Prueba/CVR_MAT_EstPrueba_{Skin,Hair,Top,Bottom,Shoes,Accent,Accessory}.mat` (TEMPORALES). Capturas: `RESPALDOS_CRISISVR\capturas\prueba_catalogo_unity_1..7_*.png` (sesión 8, las buenas) y `prueba_catalogo_1..7_*.png` (21:13, sesión 7, NO revisadas por Claude; se conservan sin tocar). Respaldo del informe previo a sesión 8: `RESPALDOS_CRISISVR\CONTINUIDAD_PERSONAJE_CRISISVR_antes_de_sesion8.md`.
<!-- END:ARCHIVOS -->

<!-- BEGIN:MEDICIONES -->
## 3. MEDICIONES
### 3.1 Modelo ORIGINAL en Blender (1 unidad = 1 m, pose de reposo, pies en z=0)
- Altura total con cabello (`CABELLO_Casquete`): **1.200** (la variante `VAR_CABELLO_Punta_Superior` llega a 1.319, no está en el prefab).
- Cabeza (`BASE_Cabeza`): z 0.594-1.099 -> alto **0.505**, ancho **0.440**, fondo 0.424. Cabello: 0.536 ancho x 0.526 alto (z 0.674-1.200). Cara `ROSTRO_Cara` z 0.703-0.960, ancho 0.307.
- Chin (base de cabeza) a z=0.594. Cabeza+cabello (mentón->tope) = 0.606 => el personaje mide **~2.0 cabezas**, cuerpo MUY corto y chibi.
- Torso `BASE_Cuerpo_Superior`: 0.226 ancho x 0.179 fondo x 0.284 alto (z 0.322-0.606). Cuello 0.068x0.066x0.093.
- Brazo: ancho 0.128, alto 0.296 (diagonal, A-pose ~23 grados). Mano 0.100x0.094x0.1035. Pierna 0.101x0.115x0.310 (z 0.049-0.359). Pie (zapato) 0.106 x 0.164 x 0.069.
- Huesos (25): Root, Hips(0.33-0.40), Spine(0.40-0.47), Chest(0.47-0.57), Neck(0.57-0.63), Head(0.63-1.20) + Eye.L/R, Brow.L/R, Jaw (hijos de Head), Shoulder/UpperArm/LowerArm/Hand .L/.R (articulacion hombro x=+-0.085,z=0.568; codo z=0.466 x=0.1285; muñeca z=0.364 x=0.172; punta mano z=0.298 x=0.20), UpperLeg/LowerLeg/Foot .L/.R (cadera x=+-0.054 z=0.34, rodilla z=0.20, tobillo z=0.06, punta pie y=-0.10 z=0.02).
- Vertex groups: nombres = huesos. Cabeza/cabello/cara se pesan a Head (+Jaw, Eye, Brow en cara).
- Shape keys: `ROSTRO_Cara` 27 (Exp_Blink/_L/_R, Happy, Sad, Angry, Surprise, Fear, Worry, Look_L/R/U/D, 14 Viseme_*); `CABELLO_Casquete` 4 (Exp_Surprise, Fear, Happy, Worry); `BASE_Cuerpo_Superior` 1 (CVR_ClothingProfile).
- Acciones: AN_Idle_Sit (1-97), AN_Idle_Stand (1-97), AN_Walk (1-25), AN_Wave_Greet (1-64). 24 fps. Una sola armature `CVR_Rig` / `CVR_RigData`.

### 3.2 Unity (aula `Acto1`)
- Techo 3.10 m. **Puerta 2.39 alto x 1.33 ancho** (Puerta_Bisagra). Casilleros 2.17 alto. Pizarra 0.95-2.91.
- **Escritorio: tope a 0.77 m**, 0.96 x 0.64. **Silla: asiento a ~0.45-0.50 m**, respaldo hasta 1.01, 0.61 ancho.
- Alumnos de referencia (`Acto1 Alumnos/Alumnos/Alumno_XX`, bloques primitivos SENTADOS): tope cabeza 1.38, cabeza 0.23x0.27, torso 0.38x0.54, altura sentado sobre asiento ~0.88 => corresponde a un adolescente de ~1.60-1.65 m de pie.
- **Prefab actual: raiz con escala 1.7** (Model escala 1, rot Y 180). Resultado en Unity: altura 2.04 m, **cabeza de 0.92 m de alto** => completamente desproporcionado frente al aula (cabeza mas alta que el escritorio).
- FBX importer: Generic, avatar CreateFromThisModel, globalScale 1, useFileScale true, 4 clips (AN_Idle_Stand, AN_Idle_Sit loop; AN_Walk loop; AN_Wave_Greet no loop), importBlendShapes true. Controller con 4 estados. Componente `CVRFaceExpressions` en la raiz (face=ROSTRO_Cara, hair=CABELLO_Casquete, links). 13 SkinnedMeshRenderers (25 huesos).
- El prefab NO esta instanciado en ninguna escena abierta.
<!-- END:MEDICIONES -->

<!-- BEGIN:DISENO -->
## 4. PROPORCIONES (ORIGINAL vs PROPUESTAS) — DISEÑO CERRADO
Estilo: caricatura tipo "Mii" (cabeza esférica grande, manos esféricas, tubos suaves). Se conserva TODO lo de cabeza/cara/cabello (solo se traslada en Z, nunca se escala).

**Decisión de escala:** el cuerpo se modela en "unidades Blender" donde la cabeza conserva sus 0.505 de alto. Se fija un **factor de importación S = 0.70** (FBX importer globalScale=0.70, prefab raiz con escala 1,1,1). Resultado en Unity: altura total ~1.70 m, cabeza+cabello (mentón->tope) 0.42 m (4 cabezas de alto en total), cráneo 0.35 m de alto. (Antes: prefab escala 1.7 => 2.04 m y cabeza de 0.92 m.)

| Medida (unid. Blender, pies z=0) | ORIGINAL | NUEVO | En Unity (x0.70) |
|---|---|---|---|
| Tope de cabello | 1.200 | **2.424** | 1.70 m |
| Mentón (base de cabeza) | 0.594 | **1.818** (cabeza trasladada dz=+1.224) | 1.27 m |
| Cadera (articulación) | 0.34 | **1.22** | 0.85 m |
| Rodilla | 0.20 | **0.66** | 0.46 m (= asiento silla) |
| Tobillo | 0.06 | **0.10** | 0.07 m |
| Hombro (art.) z / x | 0.568 / 0.085 | **1.68 / 0.18** | 1.18 m / 0.126 |
| Codo / muñeca z | 0.466 / 0.364 | 1.476 / 1.272 | |
| Cuello base -> cabeza | 0.57 -> 0.63 | 1.715 -> 1.854 | |
| Ancho torso x alto | 0.226 x 0.284 | 0.46 x 0.615 (z 1.178-1.793) | 0.32 m ancho |
| Pierna: ancho / centro x | 0.101 / 0.054 | 0.196 / 0.105 | |
| Pie (zapato) L x A x H | 0.164x0.106x0.069 | 0.328x0.206x0.115 | 0.23 m largo |
| Brazo: grosor / mano esfera | 0.083 / 0.10 | 0.129 / 0.18 | |

**Factores aplicados a huesos (se conserva la DIRECCIÓN de cada hueso, solo cambia el largo):**
Hips/Spine/Chest x2.167 (Hips head z=1.195), Neck x2.317, Shoulder x2.7, UpperArm/LowerArm x2.0, Hand x1.8, UpperLeg/LowerLeg x4.0, Foot x2.0. Head (vector 0.57) y Eye/Brow/Jaw: solo traslación dz=+1.224.
**Mallas:** Torso x2.035 (ancho) x1.9 (fondo), z a trozos siguiendo los huesos; Cuello x2.0, z a trozos; Brazo eje x2.0 (arriba del hombro x1.55 para redondear), perpendicular x1.55; Mano esfera x1.8 respecto a la muñeca; Pierna x1.944 en x,y y z a trozos [0,0.06,0.34]->[0,0.10,1.22]; Pie x1.944 (x), x2.0 (y), x1.667 (z). Todas las shape keys se transforman igual.
**Animaciones:** curvas de ubicación de Root y Hips x4.0 (factor de pierna) para que Idle_Sit mantenga los pies en el suelo (bajada de pelvis 0.131->0.52, retroceso 0.136->0.54). Rotaciones intactas.
**Pelvis sentada esperada:** base del torso a ~0.46 m = asiento de la silla (0.46).
<!-- END:DISENO -->

<!-- BEGIN:CAMBIOS -->
## 5. CAMBIOS REALIZADOS / PENDIENTES
**Realizados en Blender (guardados, sesiones 1-2):** mallas del cuerpo transformadas con sus shape keys; cabeza/cara/cabello solo trasladados +1.224 Z; 25 huesos reposicionados; curvas de ubicación de Root y Hips x4.0 en las 4 acciones.
**Sesión 3:** verificación del .blend y del FBX; respaldos de Unity; FBX v5 y prefab (escala 1) escritos en el proyecto.
**Sesión 4:** reimportación forzada y verificación completa en Unity (sin cambiar archivos del proyecto).
**Pendiente (opcional / siguientes fases):**
1. Visto bueno visual de las 4 capturas `unity_*.png` (estética Mii, proporciones).
2. Crear las variantes de estudiantes (ver sección 8).
3. Prueba en Play Mode/VR con el prefab instanciado en Acto1 cuando se coloquen los estudiantes definitivos (no se hizo: solo previsualización).
<!-- END:CAMBIOS -->

<!-- BEGIN:RIG -->
## 6. ESTADO DEL RIG, PESOS, ANIMACIONES Y EXPRESIONES (verificado en Blender Y en Unity)
**Rig/FBX en Unity:** ModelImporter Generic, avatar 'CrisisVR_PersonajeBaseAvatar' válido, globalScale 1, useFileScale/useFileUnits on; 13 SkinnedMeshRenderers con 25 huesos; clips AN_Idle_Stand (take CVR_Rig|AN_00_Idle_Stand, 4.00 s, loop), AN_Idle_Sit (4.00 s, loop), AN_Walk (1.00 s, loop), AN_Wave_Greet (2.63 s, sin loop). Prefab: raíz 'CVR_PersonajeBase' > 'Model' (rot Y 180, Animator con controller PersonajeBase y avatar).
**Proporciones en Unity (m):** altura total **1.697**; cabeza+cabello (mentón->tope) 0.424; cráneo 0.354 alto x 0.308 ancho; ancho total en reposo 0.551. (Antes: 2.04 m con cabeza de 0.92 m.)
**Animaciones (muestreo y vía Animator, pies sobre y=0):**
| Clip | zapato minY | tope cabeza | manos Y |
|---|---|---|---|
| AN_Idle_Stand | 0.000-0.002 | 1.697-1.701 | 0.75-0.89 |
| AN_Idle_Sit | 0.000 | 1.330 | 0.51-0.63 (sobre muslos) |
| AN_Walk | -0.006 a 0.014 (contacto/despegue) | 1.65-1.70 | 0.71-0.91 |
| AN_Wave_Greet | 0.000 | 1.697 | hasta 1.44 |
Los 4 estados del controller (AN_Idle_Stand [default], AN_Walk, AN_Wave_Greet, AN_Idle_Sit) reproducen su clip.
**Expresiones:** blendshapes en Unity = valores de Blender x0.70 (Blink 0.0272, Happy 0.0160, Sad 0.0386, Surprise 0.0386, Fear 0.0306, Worry 0.0372, visemas 0.003-0.025, Look 0.006-0.010). `CVRFaceExpressions` (face=ROSTRO_Cara, hair=CABELLO_Casquete, 4 links) con `Initialize/TrySetWeight/ResetAll` propaga Happy/Surprise/Fear/Worry al cabello; Sad no tiene shape en el cabello (igual que el original).
**Encaje en Acto1 (previsualización):** sentado en la silla de Alumno_01: pelvis centrada en el asiento, base del torso 0.456 m (asiento ~0.46), cabeza a 1.33 m (alumno de referencia 1.38), muslos/rodillas a 0.49 m bajo el tablero (0.77 m), 0 vértices dentro del escritorio, torso a 0.26 m del borde. De pie entre dos alumnos: 1.70 m vs 1.38 m sentados, hueco entre escritorios 1.04 m vs 0.55 m de ancho. Puerta (2.39 x 1.33): el personaje ocupa 71 % de la altura.
**Consola de Unity:** sin errores de FBX/prefab/animación. Avisos ajenos: OpenXRPackageSettings (inconsistent result), LightingData al abrir Acto1 como previsualización, 'Releasing render texture' de las capturas.
<!-- END:RIG -->

<!-- BEGIN:ERRORES -->
## 7. ERRORES / RIESGOS CONOCIDOS
- **ORIENTACIÓN (importante para colocar variantes):** con rotación Y=0 el personaje MIRA HACIA +Z (ojos en z=+0.13), igual que los alumnos de Acto1 sentados frente a los escritorios. `Model` lleva rot Y 180 y su `.forward` apunta a -Z, pero eso NO es el frente visual. Sentado, la pelvis retrocede 0.377 m hacia -Z y las piernas salen hacia +Z: para sentarlo en una silla, raíz.z = asiento_z_centro + 0.377 (con yaw 0). Un yaw 180 lo deja mirando la espalda de la silla.
- No cambiar nombres de clips ni de huesos (controller y avatar dependen de ellos). `AN_Idle_Stand` se llama `AN_00_Idle_Stand` solo en el take del FBX; el .meta lo mapea.
- **FALSO POSITIVO a ignorar:** el importador FBX de Blender conecta Hips/Chest/Head/LowerLeg y la pelvis no baja en Idle_Sit. Artefacto de Blender; en Unity el apoyo es correcto (medido).
- El FBX lleva escala de objeto 0.70 (global_scale=0.70). En Unity la altura sale 1.697 m con Scale Factor 1 y Convert Units on: no tocar esos ajustes del importer.
- En Unity los clips se muestrean sobre el GameObject `Model` (el del Animator), no sobre la raíz del prefab. Usar `UnityEngine.Object` explícito en `execute_code`.
- El controller no tiene parámetros ni transiciones: cualquier script debe usar `Animator.Play/CrossFade("AN_...")`.
- Blender CLI no funciona (falta BLENDER_PATH): usar `subprocess` con `bpy.app.binary_path`. En Blender 5.x: `action.layers[].strips[].channelbags[].fcurves`.
- Las capturas `unity_*.png` se generaron con luz de la escena de previsualización; Claude solo comprobó que no estuvieran vacías (brillo medio 102-119/255), no las vio.
<!-- END:ERRORES -->

<!-- BEGIN:VARIANTES -->
## 9. VARIANTES DE ESTUDIANTES (sesión 5 en adelante)
**Reglas (acordadas con el usuario):** solo cambia la apariencia (colores, luego geometría de peinado/ropa en Blender). Se conserva rig, 4 animaciones, controller, avatar y `CVRFaceExpressions`. Nunca editar `CVR_PersonajeBase.prefab`, el FBX v5, el controller, `Materials/PersonajeBase/` ni `Acto1.unity` (instanciar/probar solo en escenas de previsualización: `EditorSceneManager.NewPreviewScene()`).

**Organización de archivos:**
```
Assets/_Project/Prefabs/Estudiantes/CVR_Est_NN_<nombre>.prefab      (Prefab Variant de CVR_PersonajeBase)
Assets/_Project/Materials/Estudiantes/Est_NN/CVR_MAT_EstNN_{Skin,Hair,Top,Bottom,Shoes}.mat   (copias independientes de los CVR_MAT_* base)
Capturas: C:\Users\USER\Desktop\modelado tesis\RESPALDOS_CRISISVR\capturas\piloto_*.png
```
`CVR_MAT_FacialInk` (trazos de la cara) se COMPARTE con el base (no se duplica; es casi negro y sirve para todos). Los 6 materiales base usan URP/Lit, `_BaseColor` plano, sin texturas.

**Método técnico (reproducible con `execute_code`):** (1) `new Material(materialBase)` + `SetColor("_BaseColor")` + `AssetDatabase.CreateAsset`; (2) en una preview scene `PrefabUtility.InstantiatePrefab(base, scene)`; (3) reemplazar `sharedMaterials` de cada renderer por nombre (`CVR_MAT_X` -> `CVR_MAT_EstNN_X`; los brazos tienen 2 slots: [Top, Skin]); (4) `PrefabUtility.SaveAsPrefabAsset(instancia, ruta)` => crea Variant; (5) cerrar la preview scene. En `execute_code` usar `UnityEngine.Object` explícito (ambigüedad con `object`).  Capturas: cámara `cameraType=Preview`, `cam.scene = previewScene`, luces propias en esa escena, `RenderTexture` + `ReadPixels`; poses con `AnimationClip.SampleAnimation(Model, t)`; cámara en +Z mira al frente (+X queda a la IZQUIERDA de la imagen).

**Tabla de variantes**

| ID | Prefab | Piel (_BaseColor) | Cabello | Camiseta | Pantalón | Zapatos | Estatura | Estado |
|---|---|---|---|---|---|---|---|---|
| base | `CVR_PersonajeBase` | 0.990,0.820,0.650 (clara) | 0.400,0.172,0.100 (castaño rojizo) | 0.920,0.152,0.112 (rojo) | 0.361 gris | 0.269,0.118,0.070 (marrón) | 1.697 m | original, intacto |
| Est_01 | `CVR_Est_01_Piloto` | 0.745,0.529,0.376 (trigueña/mestiza) | 0.055,0.043,0.040 (negro) | 0.090,0.430,0.520 (azul petróleo) | 0.110,0.150,0.290 (jean azul marino) | 0.880,0.880,0.860 (zapatillas blancas) | escala raíz 1,1,1 (1.697 m) | **PILOTO APROBADO (no modificar)** |

**Verificación del piloto (sesión 5, todo OK):** tipo=Variant con base `CVR_PersonajeBase.prefab`; 13 renderers, solo cambian los materiales (12 renderers con material propio; `ROSTRO_Cara` mantiene `CVR_MAT_FacialInk`); mismo controller `PersonajeBase.controller` y mismo avatar (válido); 4 estados con sus 4 clips; blendshapes cara/cabello 27/4; `CVRFaceExpressions` face/hair/4 links intactos; sin componentes ni objetos añadidos/quitados; MD5 del prefab base, FBX(+meta), controller, 6 materiales base y `Acto1.unity` IGUALES a los de antes de empezar; Acto1 dirty=false.

**Capturas del piloto (comparación base vs piloto):** `piloto_1_frente_de_pie.png`, `piloto_2_tres_cuartos.png`, `piloto_3_sentado_perfil.png` (base z=-0.8, piloto z=+0.8), `piloto_4_cara_feliz.png` (expresión Happy al 100 %). **Claude NO puede ver las imágenes**: solo verificó numéricamente que contienen ambos personajes y que los colores medios difieren (piloto azul/teal, base rojo). El usuario debe dar el visto bueno estético.

**Pendiente y siguientes pasos:**
1. ~~Visto bueno del piloto~~ HECHO (aprobado en la sesión 6).
2. Con aprobación: crear Est_02…Est_14 (14 = alumnos `Alumno_01..14` de Acto1), mismo método, variando piel (gama trigueña/morena/clara), cabello (negro/castaño oscuro), ropa de colores naturales y estatura de raíz 0.95-1.05 (anotar que el offset de asiento 0.377 escala con la raíz). Añadir cada una a la tabla. NO colocarlos en Acto1 hasta que el usuario lo pida.
3. Etapa 2 (Blender): peinados, prendas y accesorios con geometría propia. Partir de `CrisisVR_Personaje_Base.blend` (copia), conservar nombres de huesos, vertex groups y shape keys; exportar FBX v6 sin reemplazar v5.
<!-- END:VARIANTES -->

<!-- BEGIN:ETAPA2 -->
## 10. ETAPA 2 (BLENDER): PEINADOS, PRENDAS Y ACCESORIOS — PROPUESTA (pendiente de aprobación; nada de esto está hecho)

**Hallazgos de la revisión (sesión 6, solo lectura):**
- `.blend` maestro limpio (dirty=false), Blender 5.1.2, 1 armature `CVR_Rig` (25 huesos, escala 1, sin rotación), acción activa AN_Wave_Greet frame 64 (24 fps). Todos los objetos tienen transformación IDENTIDAD (loc 0, rot 0, scale 1, parent inverse identidad): las mallas están en coordenadas de mundo. Cualquier pieza nueva debe cumplir lo mismo.
- Colecciones ya existentes: `CVR_Base`, `CVR_Face_Default`, `CVR_Hair_Default`, `CVR_Hair_Variants` (contiene `VAR_CABELLO_Punta_Superior`, oculto, 216 tris, solo vgroup Head, sin shape keys), `CVR_Clothing_Variants` (VACÍA), `CVR_Rig`.
- Huesos (cabeza z, Blender): Root 0, Hips 1.195, Spine 1.347, Chest 1.498, Neck 1.715, Head 1.854, Eye/Brow/Jaw hijos de Head, Shoulder/UpperArm(x±0.18,z1.68)/LowerArm/Hand, UpperLeg(x±0.105,z1.22)/LowerLeg(z0.66)/Foot(z0.10).
- Triángulos del base: cabeza 3072, cabello Casquete 3168, cara 416, cuello 160, torso 448, brazos 440x2, manos 768x2, pies 768x2, piernas 336x2 (~11.9k tris, 13 SkinnedMeshRenderers). Peso: cabello solo a Head; cara a Head/Jaw/Eye/Brow; torso a Hips/Spine/Chest.
- Shape keys: `CABELLO_Casquete` tiene Basis+4 (Exp_Surprise/Fear/Happy/Worry) movidos por DRIVERS de Blender desde la cara; en Unity los sustituye `CVRFaceExpressions` (LateUpdate, copia peso cara->cabello por nombre; el `hair` se autodetecta por el nombre `CABELLO_Casquete`, incluso si está inactivo). En Unity las expresiones desplazan hasta ~0.039 m (Surprise/Sad) en la cara: un flequillo nuevo debe dejar holgura de frente.
- Existen `export_unity\export_script_v4.py` (patrón de export: global_scale=0.70, sin acciones extra) y `export_result_v5.json`; `RESPALDOS_CRISISVR\CrisisVR_Personaje_Base_ORIGINAL.blend` es el respaldo del maestro.
- Materiales planos de color, sin texturas; 6 slots base: Skin, Top, Bottom, Shoes, Hair, FacialInk.

**Principio: todo es ADITIVO.** No se toca `CVR_PersonajeBase.prefab`, el FBX v5, el controller, `Materials/PersonajeBase/`, `Acto1.unity` ni el piloto. Las piezas nuevas viven en FBX NUEVOS (GUID nuevo) y se acoplan a cada variante por nombre de hueso.

**A. Blender.** (1) Copia de trabajo `CrisisVR_Variantes.blend` (guardar COPIA del maestro; el maestro no se abre para editar; MD5 antes/después). (2) Piezas en colecciones `CVR_Hair_Variants`, `CVR_Clothing_Variants`, `CVR_Accessories` (nueva). Nombres: `CABELLO_<Estilo>`, `ROPA_<Prenda>`, `ACC_<Accesorio>`. (3) Reglas por pieza: padre `CVR_Rig` + modificador Armature; transformación identidad; pesos SOLO a los 25 huesos existentes (máx 4 influencias, suma 1); SIN huesos nuevos; materiales con nombres estándar (`CVR_MAT_Hair/Top/Bottom/Shoes/Skin`) + 2 nuevos `CVR_MAT_Accent` (color secundario: corbata, gorra, ribetes) y `CVR_MAT_Accessory` (monturas, correas); peinados nuevos SIN shape keys (rígidos). (4) Prendas = cáscara ~0.015-0.02 u. por fuera del cuerpo, con pesos transferidos del cuerpo base (Data Transfer por cara más cercana) para que deformen igual. Pelo largo: pesos mezclados Head->Neck/Chest en las puntas. (5) Presupuesto: peinado <=3.500 tris (reemplaza al Casquete), prenda <=1.500, accesorio <=500; por estudiante <=16k tris y <=16 SMR.

**B. Export.** 3 FBX nuevos en `export_unity`: `CrisisVR_Cat_Cabello.fbx`, `CrisisVR_Cat_Ropa.fbx`, `CrisisVR_Cat_Accesorios.fbx` (cada uno con la armature idéntica + sus piezas; sin cuerpo base, sin animaciones), mismo patrón de `export_script_v4.py` (global_scale=0.70). El FBX v5 no se toca.

**C. Unity.** Carpeta `Assets/_Project/Art/Characters/Catalogo/`. Import: sin animaciones, sin avatar propio. Una herramienta de Editor NUEVA (`Scripts/Characters/Editor/CVRAttachPiece.cs`, no modifica scripts existentes): dado un Prefab Variant y una pieza, crea un hijo bajo `Model` con SkinnedMeshRenderer, mesh de la pieza, `bones` remapeados POR NOMBRE a los huesos de la variante, rootBone=Root, materiales = los materiales propios del estudiante según el nombre del slot. Todo queda serializado en la variante (cero scripts nuevos en runtime). Para cambiar peinado: la variante desactiva `CABELLO_Casquete` (override m_IsActive) y añade el nuevo; `CVRFaceExpressions` sigue encontrando el Casquete inactivo, sin avisos ni cambios de script. Verificación automática: bindposes de la pieza == bindposes de las mallas base para cada hueso; 0 huesos sin mapear.

**D. Pruebas.** Blender: nombres/pesos/tris/identidad/materiales de cada pieza; holgura pieza-cuerpo en AN_Idle_Sit y AN_Wave_Greet; holgura del flequillo con shape keys de la cara al 100 %. Unity: MD5 de archivos protegidos, 4 clips y expresiones en la variante de prueba, capturas (frente, 3/4, sentado, cara feliz/sorpresa).

**E. Orden:** mini-prueba vertical = 1 peinado (corte escolar corto) + 1 prenda (chompa/chaleco o polera con capucha) + 1 accesorio (lentes) -> variante de prueba `CVR_Est_Prueba_Catalogo` (se borra al terminar) -> capturas -> aprobación -> catálogo completo (peinados: corto escolar, raya al costado, ondulado medio, cola de caballo, trenzas, largo liso, bob; prendas: chompa escolar, chaleco, polera con capucha, casaca, falda escolar, short; accesorios: lentes, gorro/gorra, audífonos, mochila (cuidado con la silla), pulsera/reloj) -> 13 estudiantes restantes combinando piezas + colores.

**Preguntas abiertas para el usuario:** (1) ¿uniforme escolar peruano, ropa casual o mezcla? (2) proporción aproximada de chicos/chicas (el cuerpo es el mismo; la diferencia se logra con peinado, ropa y accesorios); (3) ¿acepta 3 FBX de catálogo (recomendado) o prefiere uno solo?
<!-- END:ETAPA2 -->

<!-- BEGIN:MINIPRUEBA -->
## 11. MINI-PRUEBA VERTICAL (sesión 7) — ESTADO
**11.1 Piezas (en `CrisisVR_Variantes.blend`, copia del maestro; el maestro no se editó)**
| Pieza | Colección | Tris / verts | Pesos | Materiales | Z (unid. Blender) |
|---|---|---|---|---|---|
| `CABELLO_Corto_Quiff` | CVR_Hair_Variants | 1244 / 672 | 100 % Head, sin shape keys | CVR_MAT_Hair | 1.998-2.399 |
| `ROPA_Chompa_Casual` | CVR_Clothing_Variants | 1328 / 670 | Hips, Spine, Chest, Shoulder/UpperArm/LowerArm/Hand L y R | CVR_MAT_Top + CVR_MAT_Accent (216 caras de ribete) | 1.153-1.818 |
| `ACC_Lentes_Redondos` | CVR_Accessories | 428 / 220 | 100 % Head | CVR_MAT_Accessory | 2.015-2.145 |
Todas: padre `CVR_Rig` + Armature, transformación identidad, suma de pesos 1, presupuesto OK. Script: `scripts_variantes\build_piezas_v1.py` (+ `build_result_v1.json`).
**FBX de catálogo** (export 2026-11-28 21:01, global_scale 0.70): `export_unity\CrisisVR_Cat_{Cabello,Ropa,Accesorios}.fbx` -> `Assets/_Project/Art/Characters/Catalogo/` (importados 21:02). Cada uno: 25 huesos + 1 malla, sin animaciones ni blendshapes.

**11.2 Verificado por archivos (sesión 7, solo lectura)**
- **Bindposes:** TransformLink de los 25 clusters de cada FBX de catálogo == FBX v5 del base, diferencia máxima 0.0; mismos nombres de huesos, 0 huesos sin equivalente. `UnitScaleFactor` 70 en los 4 FBX (misma escala que el base).
- **Pesos en FBX:** peinado y lentes solo en Head; chompa en los 11 huesos de torso/brazos listados arriba.
- **Importer (.meta de los 3 FBX):** Generic, sin avatar propio (avatarSetup 0), importAnimation 0, importBlendShapes 0, globalScale 1, useFileScale 1, maxBonesPerVertex 4. Correcto para piezas de catálogo. Nota: `optimizeBones: 1` (valor por defecto) puede quitar huesos sin pesos de `SkinnedMeshRenderer.bones`; **remapear por nombre desde la lista de huesos de la malla, nunca por índice del esqueleto base**.
- **Archivos protegidos (MD5, 2026-11-28 ~21:30):** maestro `.blend` `e135eac762db73ab5b9b34e94b314fed` (mtime 19:42, anterior a la mini-prueba); FBX v5 proyecto == export `1952e91b9cd7c4844f22d01bb111cf16`; `CVR_PersonajeBase.prefab` `38643ca1ad7826f75cf018a4a7c18811`; `CVR_Est_01_Piloto.prefab` `d69fcce31a2fd890fe4d302b22673f26` (mtime 20:42); controller `089f8e80dba78aada4f526afc2243847`; `Acto1.unity` `8328cbf780ea45a2a3a8e0fc4e3d6acf` (mtime 19:21, ANTERIOR a la mini-prueba; git lo marca modificado respecto al commit del 27/11, proviene de antes de este trabajo).

**11.3 Verificado en Blender (copia, background, sin guardar), medidas en metros Unity (x0.70)**
- Animaciones muestreadas: AN_Idle_Stand, AN_Idle_Sit, AN_Walk, AN_Wave_Greet (cada 3-6 frames). Expresiones al 100 %: Exp_Blink/_L/_R/Happy/Sad/Angry/Surprise/Fear/Worry y Look_L/R/U/D (los 14 visemas NO se probaron).
- **Peinado vs cabeza/cara/cuello:** 0 vértices dentro del cuerpo, holgura mínima 0.0028 m, igual en las 4 animaciones y en todas las expresiones (el peinado es rígido y va solo a Head).
- **Chompa vs cuerpo:** en reposo 48 vértices a <3 mm (son los puños junto a las manos, 0.0003 m; intencional). En las 4 animaciones solo 4-7 vértices nuevos llegan a <3 mm (cintura/Hips, codo y brazo en Wave); sin penetración apreciable.
- **Lentes vs cabeza/cara:** holgura mínima 0.0053 m, constante en animaciones y expresiones.

**11.4 A revisar visualmente en las capturas (la métrica no concluye)**
1. Patillas de los lentes dentro del volumen del flequillo/cabeza (la prueba de "punto dentro" da falsos positivos con mallas abiertas; no cambia con animación ni expresión).
2. Dobladillo de la cintura y codos de la chompa en Idle_Sit y Wave (pocos vértices a <3 mm del cuerpo).
3. Puños sobre las manos esféricas.

**11.5 Diseño a recordar en Unity**
- El peinado nuevo NO tiene shape keys: Happy/Surprise/Fear/Worry no se propagan a él (el Casquete sí las tenía). Con el Casquete desactivado, `CVRFaceExpressions` lo sigue autodetectando por nombre (sección 10); no se esperan avisos.
- La chompa se superpone al torso/brazos base (ribete CVR_MAT_Accent): decidir en la variante si se oculta el material Top del cuerpo debajo (no hace falta por la holgura 0.023 m).

**11.6 UNITY (sesión 8) — U1-U5 hechos y verificados**
Estado encontrado al reanudar: la sesión anterior ya había creado `CVRAttachPiece.cs`, la variante `CVR_Est_Prueba_Catalogo` (21:11) y 7 capturas (21:13), pero sin verificar ni anotar. Claude NO las rehízo: las auditó y generó capturas nuevas.
- **Variante:** tipo Variant con base `CVR_PersonajeBase.prefab` (NO del piloto); `CABELLO_Casquete` inactivo; hijos activos nuevos `CABELLO_Corto_Quiff` (752 verts), `ROPA_Chompa_Casual` (977 verts, slots [Accent, Top]), `ACC_Lentes_Redondos` (788 verts); mismo controller `PersonajeBase.controller` y avatar `CrisisVR_PersonajeBaseAvatar`; materiales propios `CVR_MAT_EstPrueba_*` + `CVR_MAT_FacialInk` compartido en la cara.
- **U1/U4 huesos:** las 3 piezas: 25 huesos, 0 nulos, todos dentro del rig de la instancia, rootBone=Root, diferencia máxima de bindposes contra `BASE_Cabeza` = 0.000000, 0 slots de material sin resolver.
- **U4 clips (muestreo de los 4 estados del controller, 9 instantes cada uno, mallas horneadas):** AN_Idle_Stand minY 0.000 / tope 1.683; AN_Walk minY -0.002 / 1.679; AN_Wave_Greet minY 0.000 / 1.680 (mano más alta 1.338 m a t=0.92 s); AN_Idle_Sit minY 0.000 / 1.314 (caderas y=0.470, z=-0.377: coincide con 0.377 del informe). 0 vértices NaN en todos. (Tope 1.68 y no 1.697 porque el peinado nuevo es más bajo que el Casquete.)
- **U4 expresiones:** `CrisisVR.CVRFaceExpressions` (namespace `CrisisVR`) inicializa bien con el Casquete inactivo (`Initialize=True`, sin avisos). Con cada una de las 27 shape keys de `ROSTRO_Cara` al 100 %: distancia mínima cara-peinado y cara-lentes (vértice a vértice, malla horneada). Neutro: 19.7 mm / 12.9 mm. PEOR caso: **Exp_Surprise 7.7 mm al peinado y 10.7 mm a los lentes**; Happy 15.1 / 12.4; Sad 46.0 / 15.2; Angry 31.5 / 13.0; Fear 17.4 / 11.5; Worry 26.6 / 12.2; Blink y Look_* sin cambio. Ninguna toca. Los nombres reales son `Look_Left/Right/Up/Down` (no `Look_L/R/U/D`). Los 14 visemas están incluidos en el barrido de 27.
- **U4 consola:** 0 errores/avisos con filtro `CVR` durante todas las pruebas. Siguen los avisos ajenos de siempre (`TMP_Text.enableWordWrapping` en `*SceneSetup.cs`, `Lab12Benchmark.log`).
- **U5 capturas (revisadas visualmente por Claude):** `prueba_catalogo_unity_{1_frente_de_pie, 2_tres_cuartos, 3_sentado_perfil, 4_saludo, 5_caminando, 6_cara_feliz, 7_cara_sorpresa}.png` en `RESPALDOS_CRISISVR\capturas`. Resultado visual: peinado, lentes y chompa se ven coherentes con el piloto; la manga y el puño siguen al brazo en el saludo y el sentado sin atravesar el cuerpo; Happy (sonrisa, cejas) y Surprise (ojos abiertos, boca en "o", cejas arriba) se leen bien y no chocan con el flequillo ni los lentes.
- **Puntos de 11.4 revisados:** (1) patillas de los lentes: se pierden dentro del pelo/cabeza en los laterales, sin artefacto visible; (2) dobladillo de cintura y codos de la chompa en Idle_Sit y Wave: sin penetración visible; el ribete claro de la cintura se ve como banda continua; (3) puños sobre las manos esféricas: correctos.
- **Observaciones estéticas para decidir (no son errores):** (a) el borde del peinado en la sien/frente se ve ESCALONADO (dientes de sierra) en los primeros planos, por la baja resolución de la malla `CABELLO_Corto_Quiff` (1244 tris); si molesta, subir resolución o suavizar el borde en `CrisisVR_Variantes.blend` y re-exportar `CrisisVR_Cat_Cabello.fbx`; (b) el peinado nuevo es más bajo que el Casquete (tope 1.683 vs 1.697 m) y no tiene shape keys, así que Happy/Surprise/Fear/Worry no lo mueven (esperado, ver 11.5).
- **No probado:** Play Mode / VR (solo Edit Mode con `SampleAnimation` + llamada manual a `Sync()`; el `LateUpdate` real de `CVRFaceExpressions` no se ejercitó); la variante sentada en la silla real de Acto1 (no se colocó nada en Acto1).
- **Técnica de captura (reproducible):** en Edit Mode `SampleAnimation` no refresca la malla antes de la captura: hay que re-muestrear, llamar `EditorApplication.QueuePlayerLoopUpdate()` + `InternalEditorUtility.RepaintAllViews()` y capturar en la llamada siguiente (la primera captura sentada salió con la malla vieja y se descartó). Escena aditiva temporal `__CVR_TMP_Capture` con el personaje en y=500, luces propias y `manage_camera screenshot camera=TMP_Cam output_folder=Library/CVR_Capturas`; luego `SetActiveScene(Acto1)` + `CloseScene(tmp)`. `execute_code` bloquea `Directory.Delete` (la carpeta `Library/CVR_Capturas` queda como residuo inofensivo).
- **Archivos protegidos tras la sesión 8 (MD5 + mtime, todos IGUAL al informe 11.2):** maestro `.blend` e135eac762db73ab5b9b34e94b314fed (19:42); FBX v5 1952e91b9cd7c4844f22d01bb111cf16 (19:49); `CVR_PersonajeBase.prefab` 38643ca1ad7826f75cf018a4a7c18811 (19:49); piloto d69fcce31a2fd890fe4d302b22673f26 (20:42); controller 089f8e80dba78aada4f526afc2243847; `Acto1.unity` 8328cbf780ea45a2a3a8e0fc4e3d6acf (19:21), escena sin cambios y dirty=false.
<!-- END:MINIPRUEBA -->

<!-- BEGIN:SIGUIENTE -->
## 8. ÚLTIMO PASO Y SIGUIENTE TAREA
- **Último paso hecho (sesión 8):** U1-U5 completados y verificados en Unity (detalle y cifras en 11.6). Los archivos protegidos y Acto1 siguen intactos.
- **Pasos pendientes:**
  - Visto bueno VISUAL del usuario sobre `prueba_catalogo_unity_1..7_*.png` y decisión sobre las 2 observaciones estéticas de 11.6 (borde escalonado del peinado; altura del peinado).
  - U6. Solo si el usuario lo pide: borrar `CVR_Est_Prueba_Catalogo.prefab` y `Materials/Estudiantes/Est_Prueba/`, y repetir MD5 de protegidos (11.2/11.6). Hasta entonces la variante de prueba se conserva.
  - Con aprobación: catálogo completo (sección 10.E) y luego los 13 estudiantes restantes. NO colocar nada en Acto1 hasta que el usuario lo pida.
- Si el usuario pide corregir el peinado: hacerlo en la copia `CrisisVR_Variantes.blend`, re-exportar `CrisisVR_Cat_Cabello.fbx` y reimportar; luego volver a correr la verificación de 11.6 (nunca tocar el maestro, el piloto, el FBX v5 ni las escenas originales).
- **No repetir:** construcción de las 3 piezas, exportación de los 3 FBX, bindposes/MD5, holgura en Blender (11.2-11.3), ni la integración, clips, expresiones y capturas en Unity (11.6).
<!-- END:SIGUIENTE -->

<!-- BEGIN:SESION10 -->
## 13. SESIÓN 10 (2026-11-29 03:44) — VERIFICACIÓN DE ACTO1 TRAS EL REEMPLAZO
_Unity 6000.3.9f1 conectado por MCP (Editor abierto, no batchmode). Blender conectado; el maestro NO se tocó._

**13.1 Estado real hallado (no estaba anotado en el informe).** `Acto1.unity` (mtime 03:02, MD5 `4df9fcda26b505a67b3e5f39366e4ba9`) ya tiene `Acto1 Alumnos/Alumnos/Alumno_01..14` con un hijo `CVR_Est_NN_*` cuyo prefab y escala coinciden con la tabla 12.1 (0.95-1.05), y el hijo `_Legacy_Antiguo` desactivado (NO borrado). Script nuevo `Assets/_Project/Scripts/Interaction/Act1StudentRigDriver.cs` (03:04): solo LEE `Act1StudentReturnMotion.IsAway` y la posición de la raíz, y reproduce AN_Idle_Sit / AN_Idle_Stand / AN_Walk. `Act1StudentReturnMotion`, `Act1ProjectReturn` y `Act1Flow` NO cambiaron (mtimes 17-19 nov). La sesión 9 terminaba con "no colocar en Acto1"; la colocación se hizo después (sesión intermedia sin informe).

**13.2 Parpadeo al sentarse: REPRODUCIDO Y CORREGIDO.** Prueba en Play Mode con `Alumno_14` (StandUp -> WalkTo -> WalkTo -> Halt -> SitDown), muestreando la pose del driver cada cuadro. Antes: `Sit` (t=4.08) -> `Stand` (t=5.37) -> `Sit` (t=5.38): un `Stand` de ~0.01 s que lanzaba un CrossFade de 0.25 s y se revertía enseguida. Causa: al asentarse la velocidad cae a ~0 y `Vector3.Dot(vel, toSeat) > 0` deja de cumplirse un cuadro antes de que `IsAway` pase a falso, así que `returning` se volvía falso. Corrección (solo ese archivo): campo `seatingLatched` + `holdSit` (se mantiene Sit mientras siga junto a la silla, despacio y ya latcheado); se reinicia cuando `IsAway` es falso, por lo que levantarse sigue funcionando (verificado: Sit -> Stand a los 0.33 s). Después: `Sit` (4.08) -> `Sit|away=False` (5.37), sin `Stand` intermedio; 6 cambios de pose en vez de 7. Respaldo: `RESPALDOS_CRISISVR\UNITY_antes_fix_parpadeo\Act1StudentRigDriver.cs.bak`. **Limitación:** probado en 1 alumno (la lógica es idéntica en los 14); no probado en VR/Quest.

**13.3 Flujo Act1ProjectReturn: PROBADO EN EDITOR (con matices).** `Acto1SecuenciaClasePlayTests.SecuenciaCompleta_DesdeLaLlegadaHastaLaCalificacion`: Passed (1/1, 85.6 s), ejecutado con `run_tests` PlayMode por MCP tras el fix. Recorre ACTO1_INICIO ... ACTO1_LLAMADA_PARTICIPANTE, ACTO1_PARTICIPANTE_EN_ESCRITORIO, ACTO1_MIGUEL_SENTADO, ACTO1_COMPLETADO y ACTO2_INICIO. **Matices:** (a) no hay XML en `docs/evidence/` (AGENTS §4 lo pide para PROBADO EN EDITOR formal); (b) el log de eventos no registra las llamadas por alumno, así que el test no demuestra por sí solo que cada alumno se levanta y se sienta; eso se vio solo con la prueba del 13.2; (c) el test escribe reportes en `%LocalAppData%Low\DefaultCompany\CrisisVR` (normal).

**13.4 MD5 de protegidos (tras todo el trabajo de la sesión).** `CVR_PersonajeBase.prefab` 38643ca1... IGUAL; `CVR_Est_01_Piloto.prefab` d69fcce3... IGUAL; controller 089f8e80... IGUAL; FBX v5 1952e91b... IGUAL; maestro `.blend` e135eac7... IGUAL (en disco); `CrisisVR_Variantes.blend` 6cd78b96... IGUAL. `Acto1.unity`: 4df9fcda26b505a67b3e5f39366e4ba9 (mtime 03:02, ya NO coincide con 8328cbf7... de 11.2, **cambio esperado por el reemplazo, no por esta sesión**; esta sesión no lo modificó y quedó dirty=false). **Nueva línea base de Acto1 = 4df9fcda...** Est_02..14 prefabs: mtimes 02:46-02:47, sin cambios hoy. Scripts: `Act1ProjectReturn.cs`, `Act1StudentReturnMotion.cs`, `Act1Flow.cs` sin cambios; `Act1StudentRigDriver.cs` editado (MD5 7b2f4fca982258536fcc61225390d433).

**13.5 Consola/compilación.** Recompilación OK, 0 errores. Avisos ajenos: CS0618 en `Act1LaptopLidHint.cs(62)` y CS0414 `Act1ProjectReturn.walkSpeed` (preexistentes). El MCP cambió del puerto 6400 al 6401 tras la recarga (informativo). **Sin hacer:** `git status` (no hay shell), revisión de `docs/PROGRESS.md`, tests EditMode/rendimiento, XML en `docs/evidence/`.

**13.6 Blender.** El maestro sigue abierto con cambios en memoria (is_dirty): NO guardar. Modelado nuevo solo en `CrisisVR_Variantes.blend`.
<!-- END:SESION10 -->

<!-- BEGIN:PLAN14 -->
## 14. PLAN PROPUESTO (pendiente de aprobación): Miguel, Rodrigo y 3 personas del pasillo
**Decisiones del usuario:** los 14 estudiantes reemplazan a los antiguos; Miguel = adulto masculino nuevo; Rodrigo = universitario masculino nuevo; 3 del pasillo = secundarios distintos entre sí; Lucía, Andrés y Mateo conservan avatares 2D. NO tocar los 14, Est_01, el personaje base ni la lógica de los actos.  
**Estado actual en Unity:** `Acto1 Interaccion/Miguel` (cápsula+esfera `Cuerpo`/`Cabeza`, h 1.89; componentes Act1ProfessorMotion, Act1MiguelReturnToDesk, Act1MiguelDeskRoutine, Act1ProjectReturn); `Acto2 Escenario/Rodrigo (placeholder visual)` (inactivo, Act1ProfessorMotion, h 1.89); `Acto1 Recorrido/Personas Pasillo/Persona_01..03` (Act1HallwayWalker, hijo `Visual`, h 1.64, rutas en `Rutas Personas Pasillo`).  
**Fases:** F0 inspección en solo lectura (leer Act1ProfessorMotion, Act1MiguelDeskRoutine, Act1HallwayWalker y cómo animan/nombran sus hijos; medir tris y materiales del cuerpo base; decidir A/B abajo). F1 Blender en `CrisisVR_Variantes.blend` (respaldo + MD5 antes/después; mismo rig `CVR_Rig` de 25 huesos, nombres y vertex groups; sin huesos nuevos). F2 export FBX nuevos sin reemplazar nada (misma escala de export v5). F3 Unity: prefabs nuevos `CVR_Miguel`, `CVR_Rodrigo`, `CVR_Pasillo_01..03`, controller nuevo si hay clips nuevos (el actual no se modifica). F4 integración con el patrón de `Act1StudentRigDriver`: modelo como HIJO nuevo, placeholder desactivado (no borrado), raíz/componentes/referencias intactos, un driver nuevo que LEE el estado existente; respaldo de la escena antes de guardar. F5 verificación: Play Mode, `Acto1SecuenciaClasePlayTests` y los PlayTests de Acto 2/3, `CrisisVRRendimientoEditModeTests`, capturas, MD5, y evidencia en `docs/evidence/`; PROBADO EN QUEST solo lo marca la desarrolladora. **Orden:** Miguel -> Rodrigo -> pasillo.
**Decisión pendiente (bloqueante de F1):** (A) mismo cuerpo/rostro base con proporciones adultas por deformación controlada (hombros, torso, cuello, manos) + piezas nuevas; conserva las 27 shape keys y `CVRFaceExpressions`. (B) cabeza/rostro nuevos con otra topología: más libertad, pero hay que rehacer expresiones y visemas. Recomendación: A para Miguel y Rodrigo; el pasillo sale del catálogo + cuerpo base con escala/ropa distinta y bajo coste.
<!-- END:PLAN14 -->

<!-- BEGIN:SESION11 -->
## 15. SESIÓN 11 (2026-11-29) — BLENDER COMPLETO: Miguel, Rodrigo y 3 del pasillo (Unity pendiente)
_Unity MCP NO disponible en esta sesión: nada de Unity se tocó ni se probó (sin Play Mode). Trabajo solo en `CrisisVR_Variantes.blend` (respaldo: `RESPALDOS_CRISISVR\VARIANTES_antes_rodrigo\`). Maestro, base y los 14 sin tocar._
- **Miguel:** modelado completo (ya estaba). `export_unity\adultos\CrisisVR_Miguel.fbx` (25 huesos, 4 clips, 27 shape keys cara + 4 casquete). Nota: lleva `CABELLO_Casquete` + `CABELLO_Lateral`; en Unity activar solo el peinado deseado (en el catálogo cada peinado es completo).
- **Rodrigo:** `export_unity\adultos\CrisisVR_Rodrigo.fbx` — universitario, ~1.78 m (Warp: Lf 1.14, Lt 1.08, más delgado que Miguel), Quiff + Hoodie + lentes redondos; sin Casquete (el Quiff lo reemplaza); 25 huesos, 4 clips, 27 shape keys de cara; 12 184 tris. 0 penetraciones de peinado/lentes en las 4 animaciones.
- **Pasillo (3):** `export_unity\pasillo\CrisisVR_Pasillo_01..03.fbx`, mismo rig de 25 huesos, 4 clips, cara con 27 shape keys. 01 = Coletas dobles + Chompa casual (~1.60 m); 02 = Ondulado medio + Casaca + audífonos (~1.69 m); 03 = Cola alta + Cardigan + lentes cuadrados (~1.68 m). 11–12 k tris. 0 penetraciones en pelo/accesorios; la ropa da el mismo valor de la métrica que las piezas ya aprobadas del catálogo.
- **Pendiente (Unity):** copiar/importar los FBX con los mismos ajustes que Miguel, prefabs `CVR_Rodrigo` / `CVR_Pasillo_01..03`, controllers, materiales por personaje, integración (Miguel, Rodrigo placeholder, `Personas Pasillo/Persona_01..03`), Play Mode y tests. **Nada de esto está hecho ni probado.**
<!-- END:SESION11 -->
