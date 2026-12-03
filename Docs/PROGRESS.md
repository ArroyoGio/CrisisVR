# Estado del prototipo

## 2026-12-03 — T-31, presentación de inicio CrisisVR

- Agente: Codex (GPT-6).
- Se creó `Assets/Scenes/Startup.unity` como primera escena del build. Muestra centrado el logo adjunto de CrisisVR en un canvas world-space frente a la cámara XR, reutiliza el `StartupSoundPlayer` y pasa automáticamente a `MainMenu` al terminar el WAV (~2,9 s contando la gracia de limpieza). La presentación y el emisor tienen guardas por ejecución; el emisor se conserva al cambiar de escena y no se duplica al volver a cargar Startup.
- Se añadió un fundido desde negro para revelar el logo y otro a negro antes de cambiar a `MainMenu`; el mismo telón sigue la nueva cámara y se retira para revelar el menú. La prueba Play Mode actualizada pasó **1/1** e inspecciona el progreso del fundido en ambas escenas. El emisor se mantiene como raíz independiente para que el fundido no corte el WAV.
- Se desactivan en el rig de presentación los proveedores de locomoción, interactores, EventSystem y XR Interaction Manager; se conserva el XR Origin para seguimiento de cabeza. El logo se importa como sprite RGBA, sin mipmaps y con tope de 2048 px para Quest.
- Unity 6000.3.9f1 compiló los scripts sin errores C#. Play Mode: `StartupPresentationPlayTests.Startup_MuestraLogo_SincronizaAudio_YAbreMainMenuUnaVez`, **1/1 aprobado**. Edit Mode: `CrisisVREditModeTests.E01_EscenasExistenEnProyecto` y `CrisisVRRendimientoEditModeTests.R04_OrdenDeEscenasDelBuild`, **2/2 aprobados**. Evidencia: `Docs/evidence/T-31_presentacion_inicio.md`.
- Revisión manual solicitada con el prefab `XR Interaction Simulator` de XRI: el Game View mostró el logo centrado con los dos mandos; la consola confirmó el inicio del audio y observé después `MainMenu` con controles simulados. La captura es `Docs/evidence/T-31_xr_device_simulator_startup.png`. La captura requirió pausar brevemente Play Mode, por lo que el audio quedó pausado en ese fotograma; el cursor ya había avanzado ~1,43 s. Al reanudar, el flujo llegó a MainMenu. En una ejecución sin pausa también vi MainMenu al final.
- Se revirtieron a sus valores del prefab cuatro cambios de disposición de `InputSelectionClosedWindow` en `MainMenu`; la diferencia de esa escena queda limitada al traslado del emisor de inicio. No se alteró la configuración de los mandos de experiencia.
- No había dispositivo Android conectado (`adb devices -l` devolvió lista vacía), por lo que el funcionamiento en Meta Quest 3 sigue pendiente. Debido a las reglas de QA del proyecto, el estado formal queda **COMPILA** hasta revisión de QA independiente y prueba en visor, aunque las pruebas automatizadas de Editor anteriores aprobaron.
- Archivos: `Assets/Scenes/Startup.unity`, `Assets/Scenes/MainMenu.unity`, `Assets/_Project/Art/UI/CrisisVR_StartupLogo.png`, `Assets/_Project/Scripts/Flow/StartupPresentationController.cs`, `Assets/_Project/Scripts/Flow/StartupSoundPlayer.cs`, `Assets/_Project/Editor/StartupPresentationSetup.cs`, `Assets/_Project/Scripts/Build/Editor/EditorBuildSetup.cs` y pruebas Play/Edit Mode.
- Uso de IA: Codex (GPT-6) integró la escena, reutilizó el audio existente y configuró el logo adjunto desde Unity Editor. No se hizo commit ni push.

## 2026-10-25 — T-06, base del Acto 1

- Agente: Codex.
- Estado actual: **SIN VERIFICAR**. La escena fue ajustada desde Unity Editor por MCP y el builder actualizado se ejecutó; no se hizo una compilación batch ni se probó en Play Mode en esta revisión visual.
- Evidencia de la revisión: `docs/evidence/T-06_act1_vista_inicial.png` (captura de la cámara principal en Edit Mode; no representa una prueba de Play Mode).
- Se usaron los prefabs `a laptop`, `chair` y `table3` de `Assets/school/Prefabs/props`. La colocación se calcula con `Renderer.bounds`: laptop sobre el escritorio del alumno; silla y mesa del profesor sobre el piso. El monitor/teclado del puesto 08 y la silla geométrica fueron desactivados para evitar solapamientos; los otros puestos continúan en el aula.
- El profesor sigue siendo una cápsula provisional porque `Assets/school` no contiene un modelo humano identificado. Su base está en el piso, está orientado hacia el estudiante y se desplazó ligeramente del eje de la laptop. El panel de subtítulos se oculta cuando no tiene texto.
- Comprobación en Editor por MCP: Unity 6000.3.9f1 terminó la compilación solicitada y volvió a `ready_for_tools`; no se observaron errores C# nuevos en la consola. La consola conserva errores `NoSubscription` de Generators.ai y un aviso de iluminación heredada, ajenos a esta escena. No se ejecutaron pruebas Play Mode.
- Pendiente: probar la selección con teclado/ratón del XR Interaction Simulator. El resultado en Quest corresponde a la desarrolladora.
- Pendiente de implementación: la decisión se mantiene en memoria durante la sesión y se imprime en la consola; todavía no se conecta a `SessionRecorder` ni al reporte. No se añadió audio ambiente.
- Contenido del docente y nota 08/20: propuestas V-02 y V-03, pendientes de validación de la clienta según el GDD.
- Uso de IA: Codex (GPT-6) preparó el código y contenido de prototipo en esta tarea.
- Evidencia histórica: `docs/evidence/T-06_build.log` documenta una compilación batch previa a esta revisión de modelos y encuadre; no se usa para elevar el estado de la revisión actual.

## 2026-10-25 — T-07, instalación de Yarn Spinner

- Agente: Codex.
- Estado: **SIN VERIFICAR**. Unity Package Manager confirmó que `dev.yarnspinner.unity` 3.2.8 quedó instalado desde Git; `Packages/packages-lock.json` fija el tag `v3.2.8` y el commit `bfc5b6a2e8bc8978e777caeea3a827a0d408cc7d`.
- La importación inició compilación en Unity 6000.3.9f1, pero el Editor aún reportaba `is_compiling` y después MCP dejó de recibir respuesta al ping. No se pudo confirmar la compilación ni revisar la consola tras la importación.
- Archivos modificados: `Packages/manifest.json`, `Packages/packages-lock.json`, `Docs/DECISIONES.md`, `Docs/PROGRESS.md`.
- Pendiente: reconectar cuando Unity termine la importación, revisar errores de consola y continuar luego con la configuración del Yarn Project y Dialogue System; esta tarea solo instaló el paquete.
- Uso de IA: Codex (GPT-6) instaló el paquete solicitado y registró la decisión técnica.

## 2026-10-25 — T-08, diálogo VR y guiones de los tres actos

- Agente: Codex.
- Estado: **SIN VERIFICAR**. El Editor recompiló los scripts y terminó la importación del Yarn Project; la consola no mostró errores de Yarn ni de C# nuevos. No se ejecutó Play Mode, batchmode ni una prueba en Quest, por lo que la presentación y selección en el dispositivo siguen pendientes.
- Se creó `Assets/_Project/Yarn/CrisisVR.yarnproject`, que incluye `Marco.yarn`, `Act2.yarn`, `Act3.yarn` y `Scripts/Acts/Act1.yarn`. Los textos se basan en el GDD y conservan marcas de propuesta pendientes de validar.
- Se configuró en `Assets/Scenes/Act1.unity` un Dialogue System de Yarn con Canvas world-space anclado a la cámara XR, `TrackedDeviceGraphicRaycaster`, presentador de líneas y botón CONTINUAR. El EventSystem existente ya usa `XRUIInputModule`.
- `Act1Flow` ahora ejecuta los nodos de Acto 1 con `DialogueRunner`. Los nodos de Actos 2 y 3 están compilados dentro del mismo proyecto Yarn para invocarlos desde sus flujos cuando se implementen. El diseño del GDD ubica las tres situaciones en la misma aula; no hay escenas Unity `Act2` y `Act3` separadas en el proyecto.
- Archivos modificados: `Assets/Scenes/Act1.unity`, `Assets/_Project/Scripts/Acts/Act1Flow.cs`, `Assets/_Project/Scripts/Acts/Act1.yarn`, `Assets/_Project/Scripts/Debug/Editor/Act1SceneSetup.cs`, `Assets/_Project/Scripts/Debug/Editor/YarnDialogueSetup.cs`, `Assets/_Project/Yarn/Act2.yarn`, `Assets/_Project/Yarn/Act3.yarn`, `Assets/_Project/Yarn/CrisisVR.yarnproject` y metadatos `.meta` generados por Unity.
- Pendiente: validar con la clienta los textos V-02 a V-12; implementar los flujos e interacciones de los Actos 2 y 3; verificar el recorrido en Play Mode y probar el resultado en Quest.
- Uso de IA: Codex (GPT-6) conectó Yarn Spinner con la UI XR existente y trasladó a Yarn los diálogos del GDD.

## 2026-10-25 — T-09 a T-13, cierre funcional del prototipo ACT1

- Agente: Codex.
- Estado: **SIN VERIFICAR**. El Editor Unity 6000.3.9f1 compiló los scripts tras importar los assets; la última lectura de consola no devolvió errores de C#. No se generó el log batchmode exigido para declarar COMPILA y no se ejecutaron pruebas ni Play Mode.
- ACT1 ahora inicia con tarjeta de transición en World Space, presenta el nodo de entrada, activa ENTREGAR, muestra la retroalimentación y la calificación, y permite CORREGIR PROYECTO o dejar vencer los 45 segundos. La ruta de no acción oculta el botón antes de continuar. Miguel hace un movimiento de asentimiento mientras se reproducen nodos de diálogo.
- Se registran `Reintento`, `Act1Ruta`, `act1Registered`, `act1Completed` y un eventLog ordenado sin tiempos de respuesta. El código de sesión que genera el menú inicia el estado de sesión y se conserva durante la transición entre escenas.
- Al cerrar ACT1 se muestra la tarjeta de salida y se guarda un reporte parcial en `Application.persistentDataPath`. El reporte refleja ACT1 y deja el estado general `En curso`, porque ACT2 y ACT3 todavía no están conectados.
- La escena fue guardada desde el configurador de Editor y `manage_scene(validate)` informó cero problemas, scripts faltantes o prefabs rotos. No se probó la interacción de los botones, la temporización en Play Mode ni el visor Quest.
- Tras la ejecución de la desarrolladora, la consola registró `DialogueException: No node named Act1_Cierre has been loaded.` El nodo se había quedado vacío y Yarn no lo incluyó en el programa; el flujo ahora cierra con la tarjeta de salida y ya no intenta iniciar ese nodo. Unity reimportó los cambios y terminó de compilar sin errores C#; no se volvió a ejecutar Play Mode.
- Archivos modificados: `Assets/Scenes/Act1.unity`, `Assets/_Project/Scripts/Acts/Act1Flow.cs`, `Assets/_Project/Scripts/Acts/Act1.yarn`, `Assets/_Project/Scripts/Acts/Act1ProfessorMotion.cs`, `Assets/_Project/Scripts/Acts/Act1TransitionCard.cs`, `Assets/_Project/Scripts/Core/SessionData.cs`, `Assets/_Project/Scripts/Core/SessionRuntime.cs`, `Assets/_Project/Scripts/Flow/MainMenuController.cs`, `Assets/_Project/Scripts/Report/ReportBuilder.cs`, `Assets/_Project/Scripts/Report/ReportTexts.cs`, `Assets/_Project/Scripts/Report/ReportWriter.cs`, `Assets/_Project/Scripts/Debug/Editor/Act1SceneSetup.cs` y metadatos `.meta` generados por Unity.
- Pendiente: QA separado en Editor y prueba Quest por la desarrolladora; validar textos V-02 a V-05. Plastic SCM no permitió consultar el estado porque falta su `client.conf`; no se creó commit.
- Uso de IA: Codex (GPT-6) implementó el flujo del primer acto, su registro, reporte parcial y presentación VR.

## 2026-10-25 — QA exploratorio T-09 a T-13 (Codex)

- Estado: **SIN VERIFICAR**. No se elevó el nivel: el protocolo exige commit limpio y evidencia batchmode; este workspace no tiene `.git` y Plastic no tiene `client.conf`. El Unity CLI instalado no pudo arrancar desde el entorno (`unity.exe`: acceso denegado al shim de WindowsApps), así que no se generaron logs batchmode ni XML de resultados.
- Unity Test Runner por MCP: EditMode 7/9 pasaron; fallaron `CrisisVREditModeTests.E01_EscenasExistenEnProyecto` porque espera `Assets/Scenes/SampleScene` inexistente, y `CrisisVRGrabPlayTests.G01_AgarreConSimulador` porque está ubicado/clasificado como EditMode pero llama `SceneManager.LoadScene` (excepción: solo se puede usar durante Play Mode). PlayMode 2/3 pasaron: Act1 y Tutorial cargan; el test de SampleScene se omite porque no está en Build Settings.
- Play Mode exploratorio de ACT1: confirmé que el Editor avanzó (Time.frameCount subió), la escena activa fue Act1, Yarn inició el diálogo y ENTREGAR mostró “Entrega enviada.”, la tarjeta 08/20 y CORREGIR PROYECTO. Activé el callback de ENTREGAR mediante reflexión para aislar el flujo; no cuenta como prueba de entrada real XR. Las rutas de corrección/no acción hasta la tarjeta final y el reporte no quedaron verificadas.
- Se observó una vez al salir de Play Mode una `KeyNotFoundException` en `TrackedDeviceGraphicRaycaster.OnDisable()` de XRI (PackageCache, línea 335). No se reprodujo en las siguientes salidas de Play Mode y la última lectura de consola mostró cero errores; queda como hallazgo intermitente, no como fallo confirmado del recorrido.
- La salida de Play Mode también mostró 14 avisos “The referenced script (Unknown) … is missing”; `manage_scene(validate)` previamente había reportado cero scripts faltantes y esos avisos no volvieron a aparecer después. No se atribuyen a un objeto concreto de Act1.
- Pendiente: arreglar/retirar el test obsoleto de SampleScene, mover G01 a una suite PlayMode, añadir pruebas de regresión del flujo Act1 y repetir QA con VCS configurado y Unity batchmode. Recorrer ambas rutas con entrada real del XR Interaction Simulator y validar el Quest sigue pendiente.
- No se modificó código de producción durante la revisión QA. Uso de IA: Codex (GPT-6) ejecutó pruebas exploratorias y el Test Runner integrado de Unity 6000.3.9f1.

## 2026-10-26 — Corrección del spam de consola en Tutorial

- Se corrigieron los `NullReferenceException` repetidos en `BaseAsyncAffordanceStateReceiver.HandleTween()` al iniciar los receptores de color Poke/NearFar desde su `AffordanceThemeDatum` en `TutorialInputRouter`.
- Evidencia: Unity 6000.3.9f1 compiló el script; Tutorial se ejecutó en Play Mode con XR Interaction Simulator y mostró el ejercicio «Apunta y selecciona» con los dos mandos. La consola MCP devolvió 0 errores y 0 warnings tras la prueba; el error de XRI no se reprodujo.
- Estado del build completo y Quest: **SIN VERIFICAR**. Es una reprueba exploratoria de Editor, no una verificación de build ni de hardware.
- Se observaron 4 entradas de tipo Log de Unity AI Assistant con `NoSubscription`; no son errores ni warnings del proyecto y no bloquean la escena.

## 2026-10-26 — Revisión de movimiento con Space y corrección del árbol de mandos

- La primera revisión del spam de affordance no alcanzaba ningún receptor: `TutorialWorld` y `TutorialPlayer` son raíces hermanas. Ahora `TutorialInputRouter` busca los receptores bajo `playerOrigin`, que sí contiene los cuatro componentes Poke/NearFar de los dos mandos.
- Unity recompiló; en Play Mode los cuatro receptores tienen `affordanceTheme` y la consola no reporta errores XRI. Probé Space en la vista Game: está ligado al gatillo simulado, no al movimiento; el Transform de `TutorialPlayer` permaneció en `(70.98415, 0.0593582, -16.5656815)`.
- Tutorial queda en Play Mode para continuar la revisión. Build y hardware Quest: **SIN VERIFICAR**.

## 2026-10-27 a 2026-10-31 — Sprint 1: Actos 2 y 3, pausa, cierre y reporte completo

- Agentes: Claude (Claude Code) coordinó y escribió la capa Unity; Codex (gpt-6-astra) escribió `CrisisVR.Logic` con sus pruebas y revisó el diff (8 hallazgos, todos corregidos). Decisiones en `Docs/DECISIONES.md` (entrada del 27/10).
- Hecho:
  - Actos 2 y 3 en `Act1.unity`, armados con `CrisisVR/Actos 2 y 3/Preparar actos, pausa y cierre` (`ActsSceneSetup`).
  - Encadenamiento 1 → 2 → 3 → cierre (`ActsDirector`), pausa con TERMINAR SESIÓN (`PauseMenu`), cierre con panel para quien conduce (`ClosingFlow`) y fundido a negro entre escenas (`SceneFader`).
  - Reporte completo de tres situaciones, código de sesión con el formato de la guía y esperas que se congelan en pausa.
  - Build: orden MainMenu → Welcome → Tutorial → Act1 y `BasicScene` retirada; paquete Android `com.crisisvr.prototipo`, versión 0.1.0.
- Corrección importante: en Yarn Spinner 3, `StartDialogue` vuelve al **arrancar** el nodo. El Acto 1 encadenaba nodos sin esperar a que terminaran; ahora todos los actos esperan `DialogueRunner.DialogueTask`.
- Evidencia:
  - **COMPILA:** Unity 6000.3.23f1 en batchmode, 0 errores C# (`ActsSceneSetup.PrepareBatch` terminó con código 0 y guardó la escena).
  - **Lógica PROBADA fuera de Unity:** `dotnet test` del `CrisisVR.Logic` dio 44/44, incluidas las 24 combinaciones del reporte, el reporte interrumpido, el código de sesión y el temporizador con pausa.
- **SIN VERIFICAR:**
  - El Test Runner de Unity en batchmode se colgó dos veces en la recarga de dominio previa a la primera prueba, así que no hay XML de EditMode ni PlayMode.
  - Las pruebas `CrisisVRSessionPlayTests` (S01–S03: sesiones completas, pausa y TERMINAR SESIÓN) existen, pero no se han ejecutado.
  - No se probó en Play Mode interactivo, en el simulador ni en el Quest.
  - Las capturas de `EvidenceCapture` no se generaron.
- Pendiente (sprint 2):
  - Correr el Test Runner desde el Editor abierto (EditMode, PlayMode y G01, que quedó `Explicit`).
  - Revisar en Play Mode el encuadre y la legibilidad de los textos de los Actos 2 y 3.
  - Build and Run en el Quest 3 de la tesista y prueba de confort con una persona.
  - Cronometrar el tutorial y la sesión completa.

## 2026-10-31 — Sprint 2: verificación en Unity y correcciones

- Agentes: Claude (Claude Code) ejecutó y diagnosticó en Unity; Codex (gpt-6-astra) revisó el diff del sprint 2 y encontró que S04 no comprobaba las decisiones en el texto del reporte. Se corrigió.
- **BUG-009 (alto), encontrado al ejecutar:**
  - Síntoma: la sesión se trababa en el Acto 2 después del aviso.
  - Causa: la continuación de `await DialogueTask` corre dentro de `OnDialogueCompleteAsync` del diálogo anterior, y el Acto 2 iniciaba el siguiente nodo ahí mismo.
  - Corrección: antes de cada `StartDialogue` se espera a que el runner quede libre y se cede un frame. El Acto 1 no lo sufría porque nunca encadena dos nodos seguidos.
- **Presentación corregida tras revisar las capturas:**
  - Las opciones del Acto 3 salían en orden D–A, porque el estudiante mira hacia −Z.
  - Las opciones tapaban la videollamada.
  - Los rótulos de la carpeta y la tablet no se leían; ahora tienen carteles verticales.
  - Rodrigo estaba demasiado cerca de la cámara.
- **BUG-008:** su causa principal fue la recarga de dominio que provocaba `EditorBuildSetup`, porque el orden de escenas nunca quedó guardado, y también editar scripts mientras Unity corría. Persiste un cuelgue intermitente de la recarga del Test Runner en EditMode: se reintenta con tope de tiempo.
- **Evidencia (Unity 6000.3.23f1, Editor, sin visor):**
  - PlayMode **7/7**: cargas de MainMenu, Act1 y Tutorial; S01 y S02, sesiones completas; S03, pausa que congela la espera y TERMINAR SESIÓN con reporte «Interrumpida»; S04, **24/24 combinaciones**, con reportes coincidentes y un archivo por sesión. Ver `Docs/evidence/S2_tests_playmode.xml` y `Docs/evidence/S2_recorrido_24_combinaciones.txt`.
  - EditMode **52/53**: 0 fallos y 1 omitida (G01, `Explicit`); incluye las 44 pruebas de `CrisisVR.Logic`. Ver `Docs/evidence/S2_tests_editmode.xml`.
  - Capturas de Edit Mode desde la posición del estudiante: `Docs/evidence/S1_act2_*.png`, `S1_act3_*.png` y `S1_cierre_*.png`.
  - PlayMode S05 y S06 (`Docs/evidence/S2_tests_playmode_S05_S06.xml`, 2/2):
    - S05: el recordatorio del Acto 3 aparece a los 90 s de juego (tiempo acelerado ×10), queda visible y no registra nada.
    - S06: pausar a mitad de un diálogo oculta el panel y conserva el nodo; CONTINUAR retoma en el mismo punto.
- **SIN VERIFICAR:** entrada real con el XR Interaction Simulator o con mandos, el Meta Quest 3 (build e instalación), el rendimiento, el confort y el tiempo real de una sesión con lectura humana.
- Pendiente (sprint 3, requiere a la tesista con el visor):
  - Build and Run en el Quest 3.
  - Copiar un reporte por USB.
  - Prueba de confort con consentimiento.
  - Cronometrar el tutorial y la sesión.
  - Medir los cuadros por segundo.

## 2026-10-31 — Sprint 3: gatillo en los actos, prueba del rayo XR y limpieza de la escena

- **BUG-011 (alto para el Quest):** en el rig de XRI la acción «Select» es el **grip** y el gatillo es «UI Press». En los actos, ENTREGAR, CORREGIR, la tablet, la carpeta y A–D solo respondían al grip, aunque la guía dice «el gatillo selecciona». `ActsDirector` asigna `selectInput = uiPressInput` en todos los NearFarInteractor, como ya hacía `MainMenuController`.
- **BUG-012:** `ActsSceneSetup` no borraba las raíces inactivas (`GameObject.Find` no las ve) y la escena acumulaba copias de `Act2Prototype` y `Act3Prototype`. Ahora recorre `scene.GetRootGameObjects()`; la escena regenerada tiene una sola copia de cada uno.
- **BUG-013:** al salir de la escena a mitad de un diálogo (TERMINAR SESIÓN), el fundido interno de Yarn seguía sobre un `CanvasGroup` destruido. `PauseMenu.EndSession` detiene el diálogo antes de salir.
- **S07 (pruebas 1 y 2 de la guía, por la vía real de XRI):**
  - El rayo del mando derecho apunta a la tablet.
  - Inactiva se ve gris, y el «gatillo» no la selecciona ni registra nada.
  - Activa se ve celeste al apuntar, y el «gatillo» la selecciona y registra `OpcionAdaptabilidad = 1`.
  - La selección está ligada a `{TriggerButton}`.
  - El botón se simula con un lector falso (bypass de XRI); no reemplaza los mandos reales.
- **Evidencia:** PlayMode **10/10** (`Docs/evidence/S3_tests_playmode.xml`), EditMode 52/53 (`Docs/evidence/S3_tests_editmode.xml`) y capturas regeneradas.
- **Bloqueo:** en esta PC no hay módulo de Android en ninguna versión de Unity ni `adb`, así que no se pudo compilar el APK ni instalarlo. Hay que hacerlo en la máquina de la tesista (T-01 del tablero), con el Quest 3 conectado.
- **Verificación de player (Windows):** `BuildWindowsCheck` compiló un player de Windows 64 con Mono, con las cuatro escenas del build, y terminó en `Succeeded`. Confirma que el código de tiempo de ejecución compila fuera del Editor (sin dependencias de `UnityEditor`). No reemplaza el build de Android/IL2CPP para el Quest, que sigue pendiente del módulo de Android.

## 2026-11-03 — Incremento físico de laptop en Acto 1 (T-05)

- Agente: Codex (GPT-6 Luna), continuando la escena Acto 1 existente. Se conservó el contenido narrativo y las demás escenas.
- La malla original de la laptop se separó en `Laptop_Cuerpo` y `Tapa_Interactiva`, con un pivote `Bisagra_Laptop`. La tapa usa `XRGrabInteractable`, Rigidbody cinemático y un `XRBaseGrabTransformer` XRI que fija el pivote y limita el giro entre 0° y 125°. No se añadieron interacciones al teclado ni al touchpad.
- **Comprobación manual en Play Mode (Editor):** el Play Mode avanzó; una selección `SelectEnter/SelectExit` con el `NearFarInteractor` derecho, moviendo la pose de su attach para simular la mano, produjo un giro de 60° con 0 m de desplazamiento del pivote y conservó el ángulo al soltar. Los topes de 0° y 125° dieron error angular 0° y conservaron el pivote. Con `unparentTransformOnGrab=false`, también se conservó la jerarquía y la escala local (1,1,1).
- Esta comprobación controlada no verifica el acercamiento, el botón de agarre ni el gesto desde una entrada real del simulador o un mando. No se ejecutó el Test Runner de Unity; por la tabla de evidencia, el estado queda **SIN VERIFICAR**. Registro: `Docs/evidence/Act1_laptop_bisagra_playmode.txt`.
- Pendiente: interacción manual completa con el XR Interaction Simulator y con los mandos del Meta Quest 3 (build e instalación Android también pendientes según T-01/T-02). La guía `Docs/QA/QA_PROTOCOL.md` no existe en esta copia.
- Uso de IA: se continuó el trabajo previo de Claude; Codex implementó la separación de malla, el transformador XRI y la configuración de la escena.
- Corrección posterior: la escena y el preparador ahora guardan la tapa a rotación local identidad (0°). En el arranque de Play Mode, `XRGrabInteractable.isSelected` fue falso, el ángulo contra la pose cerrada fue 0°, el padre siguió siendo `Bisagra_Laptop` y no había Animator ni Animation en la jerarquía de la tapa. Ver `Docs/evidence/Act1_laptop_estado_inicial_playmode.txt`.

## 2026-11-27 — T-14, unificación del seguimiento de cabeza XR

- Agente: Codex (GPT-6).
- Se centralizó la configuración de `XROrigin` en `XRTrackingConfiguration` y se aplicó desde el menú, el tutorial y el director de ambos actos. Con visor activo se solicita tracking desde el suelo y offset cero; el modo Device con 1.6 m queda para el simulador del Editor.
- Unity Editor 6000.3.9f1 reimportó y compiló los scripts sin errores C#. La consola mostró advertencias previas en otros scripts. No se ejecutaron pruebas ni se probó en Quest.
- Estado: **SIN VERIFICAR** según §4: falta compilación batch con log y validación en el visor. No se generó evidencia en `Docs/evidence/`.
- Pendiente: probar que el giro físico de cabeza se sienta igual al recorrer las cuatro escenas del build en Quest 3.
- Uso de IA: Codex (GPT-6) centralizó la configuración de seguimiento XR.

## 2026-11-27 — T-16, corrección de poses XR sin acción de Input System

- Agente: Codex (GPT-6).
- En Play Mode de `MainMenu`, OpenXR reportó HMD activo y una pose de cabeza aproximada de `(0.03, 0.95, 0.14)`, mientras `Main Camera` seguía en `(0, 0, 0)` y su acción `TrackedPoseDriver` no tenía control activo. Se comprobó aplicando la pose reportada directamente en la cámara; esta coincidió con la pose del dispositivo.
- Se añadió `XRTrackedPoseBridge`, activado por la inicialización común de `XROrigin`. Lee las poses OpenXR de cabeza y manos y las aplica a cámara y controladores para que el rig refleje la pose rastreada incluso cuando no llega la acción de pose de Input System.
- Unity Editor 6000.3.9f1 compiló el cambio sin errores; quedaron advertencias anteriores de otros scripts. Al terminar la compilación, Play Mode se detuvo por la recarga de scripts. No se reanudó una prueba de movimiento real en esta sesión y no se validó en Quest.
- Estado: **COMPILA**. Pendiente: volver a Play Mode con Quest conectado y confirmar altura de vista y seguimiento de ambos mandos; no se generó evidencia en `Docs/evidence/`.
- Uso de IA: Codex (GPT-6) diagnosticó y corrigió la aplicación de poses de tracking.

## 2026-11-27 — T-15, retiro de Act1 del build

- Agente: Codex (GPT-6).
- Se quitó `Assets/Scenes/Act1.unity` de Build Settings. `EditorBuildSetup` ya no la añade en su lista propia y descarta cualquier entrada antigua; la escena `Act1.unity` se conserva en el proyecto.
- Unity Editor 6000.3.9f1 recompiló el configurador y actualizó la lista a tres escenas habilitadas: `MainMenu`, `Tutorial` y `Acto1`. No se ejecutó una compilación de player ni pruebas.
- Estado: **SIN VERIFICAR** según §4; falta build batch y validación en Quest.
- Uso de IA: Codex (GPT-6) retiró la escena obsoleta de la lista de build y evitó que el configurador la restaure.

## 2026-11-27 — T-17, encuadre del canvas de MainMenu

- Agente: Codex (GPT-6).
- Se ajustaron únicamente los dos canvas de MainMenu (`Panel inicial` y `Panel bienvenida`): altura y=1.6 m, distancia z=2.55 m y escala uniforme 0.0011 para que el contenido entre mejor en la vista.
- Unity guardó `Assets/Scenes/MainMenu.unity`. La posición quedó comprobada en Edit Mode; no se hizo una nueva comprobación visual en Quest después de este ajuste.
- Estado: **SIN VERIFICAR**; falta confirmar en el visor que el canvas completo se lee mirando al frente.
- Uso de IA: Codex (GPT-6) ajustó los canvas de MainMenu.

## 2026-11-30 — Voces IA en los tres actos (CSV listo, audios sin generar)

- Agente: Claude. Alcance acordado: voz IA solo para Miguel, Rodrigo, Lucía, Andrés y Mateo. Sin voz: «Tú», Indicaciones, Sistema, Laptop, Tablet, avisos y `Marco.yarn` (tutorial).
- **Cómo funciona (el prototipo ya existía; se amplió, no se rehízo):** `VoiceLibrary` guarda ID `#line:` → clip OGG + envolvente. `VoiceLinePresenter` (en el `DialogueRunner` de `Acto1.unity`) reproduce el clip en el `CharacterVoice` del personaje y la boca sigue la amplitud. Sin clip, sigue el habla procedural de siempre, así que nada se rompe mientras falten audios. Miguel y Rodrigo tienen `CharacterVoice` en la escena. Lucía, Andrés y Mateo no son 3D: `Act3MeetingParticipants` crea una voz por participante bajo `Reunion_Videollamada`, que suena en 3D desde su recuadro en la laptop.
- **Flujo:** menú `CrisisVR/Voces/Exportar guion (CSV)` → generar los OGG fuera de Unity con el nombre de la columna *Archivo* → guardarlos en `Assets/_Project/Audio/Voces` → `CrisisVR/Voces/Reconstruir VoiceLibrary`. Personajes en `VoiceLibraryBuilder.PrototypeCharacters`; los archivos van sin tildes (`Lucia_02a025c.ogg`).
- **Hecho:** `guion_voces.csv` con 59 filas, todas PENDIENTE (Miguel 21, Rodrigo 12, Lucía 13, Andrés 7, Mateo 6); `VoiceLibrary` sigue vacía. Cambios de código: `CharacterVoice.Configure`, voz y boca guiada en `Act3MeetingParticipants`, exportador con cinco personajes. Prueba `Acto2Acto3Reunion…` corregida: `YarnNode()` ignora `#line:` (los `.yarn` los llevan desde hoy). Prueba nueva `Acto3_LasVocesDeLosParticipantesSalenDeLaLaptop`. No se tocaron escenas, `.yarn`, posiciones ni transiciones.
- **Pruebas (Editor, sin visor, Editor sin foco):** `Acto2Acto3Reunion…` 2/2. Voces: `ElAudioSeCorta…` y `SinAudio…` pasan. `LaBocaSigueElAudio…` (Miguel) y la nueva del Acto 3 fallan solo en «la boca se abre con las sílabas» (0.0): `AudioSettings.dspTime` no avanzaba con el Editor sin foco, o sea, el reloj de audio estaba detenido. El resto de la prueba nueva sí pasó (voces bajo la laptop, solo suena quien habla, 3D, corte al saltar línea). **Repetir las dos con el Editor en primer plano.**
- **Falla de Rodrigo (no es de las voces):** `Acto1Acto2TransicionPlayTests` línea 279 mide distancia 3D cabeza–Rodrigo: 2.2209 m frente al límite de 2.2. La cabeza del Editor está a 1.6 m (`XRTrackingConfiguration.EditorCameraHeight`, T-14) y Rodrigo se detiene a ~1.52–1.54 m en horizontal (`talkStandoff` 0.4 en `Act2Handoff`). Rodrigo no se movió. Propuesta pendiente de aprobar: que la prueba mida la distancia horizontal (XZ) con el mismo límite. Los pasos posteriores de esa prueba (regreso al asiento) no se llegaron a verificar.
- **Pendiente:** (1) la tesista revisa el CSV; las 9 filas de `Act1.yarn` son del flujo antiguo (`Act1.unity` fuera del build desde T-15): decidir si se excluyen; (2) generar los audios (una voz distinta por personaje) y reconstruir la `VoiceLibrary`; (3) probar en Quest 3 volumen, latencia y voces desde la laptop; (4) `DECISIONES.md` línea 35 dice que no hay presentadores de voz: está desactualizada.
- Estado: **COMPILA**; **SIN VERIFICAR** en visor. Uso de IA: Claude amplió el sistema de voces y diagnosticó las pruebas.

## 2026-12-01 — Voces: exclusión de Act1.yarn en el CSV y prueba horizontal de Rodrigo

- Agente: Claude. Alcance: dos ajustes; no se generaron audios ni se tocaron escenas, diálogos ni `Act2Handoff` (`talkStandoff` sigue en 0.4).
- **CSV:** `VoiceLibraryBuilder.ExportScript` excluye solo al exportar los IDs `#line:` de `LegacyYarnFiles` (`Act1.yarn`). `ReadLines`, `Rebuild` y `VoiceLibrary` no cambian; `Act1.yarn` conserva sus 13 etiquetas. `guion_voces.csv` regenerado con **50 filas**, todas PENDIENTE (Miguel 12, Rodrigo 12, Lucía 13, Andrés 7, Mateo 6) y ninguno de los 9 diálogos de Miguel del antiguo `Act1.yarn` (59 − 9 = 50). Esto reemplaza las 59 filas de la entrada del 2026-11-30.
- **Prueba de Rodrigo:** `Acto1Acto2TransicionPlayTests.Transicion_Completa_...` mide la distancia horizontal (XZ) cabeza–Rodrigo con el mismo límite de 2.2 m. Esa aserción pasa. La prueba completa sigue en rojo más adelante (línea 314, «El Acto 2 no terminó tras elegir»): `Act2Flow.HandToMeeting` espera a que el participante se una a la reunión antes de `Finish()`, y el tramo final de la prueba asume el flujo anterior. No se modificó.
- **Pruebas (Editor sin foco, sin visor):** EditMode 56/57; falla `R04_OrdenDeEscenasDelBuild` porque busca `Assets/Scenes/Act1.unity` y el build tiene `Acto1.unity`. PlayMode: `Acto2Acto3ReunionPlayTests` 2/2; `Acto1HaciaActo2PlayTests` 0/3 (línea 201 espera que Miguel desaparezca al empezar el Acto 2, y ahora sale caminando). No se repitieron las pruebas de voces.
- **Pendiente:** actualizar esas tres pruebas desactualizadas (decisión del equipo); generar audios y reconstruir `VoiceLibrary`; probar en Quest 3.
- Estado: **COMPILA**; **SIN VERIFICAR** en visor. Uso de IA: Claude aplicó los dos ajustes y ejecutó las pruebas.

## 2026-12-01 — Desactivación del teletransporte de los mandos

- Agente: Codex (GPT-6).
- Se modificó desde Unity Editor el prefab base `Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab`: se quitaron de ambos `ControllerInputActionManager` las referencias a `Teleport Mode`, `Teleport Mode Cancel` y `Teleport Interactor`; se desactivó el rayo de teletransporte y la opción de teletransporte durante interacción cercana. Así queda bloqueado en los rigs y variantes que heredan de este prefab.
- Comprobación en Unity Editor 6000.3.9f1: escena activa `Assets/Scenes/Acto1.unity`, los dos mandos reportan sin acciones ni interactor de teletransporte. Revisión de todos los prefabs de `Assets`: ningún `ControllerInputActionManager` conserva esas referencias. No se ejecutaron pruebas ni se probó en Quest.
- Archivos modificados por esta tarea: el prefab XR Origin base, `Docs/DECISIONES.md` y `Docs/PROGRESS.md`.
- Pendiente: validar la locomoción y la interacción de los mandos en Play Mode y en Meta Quest 3.
- Estado: **SIN VERIFICAR**. Uso de IA: Codex (GPT-6) cambió la configuración del rig con Unity Editor.

## 2026-12-01 — Rayos rectos en los mandos

- Agente: Codex (GPT-6).
- Se configuraron en `StraightLine` los dos `XRRayInteractor` del rig base y el prefab `Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/Interactors/Teleport Interactor.prefab`. La trayectoria interactiva de `Near-Far Interactor` ya usa un único segmento lineal.
- Comprobación en Editor: `Acto1.unity` conserva ambos rayos de teletransporte inactivos y sin acciones asignadas; los componentes del rig base indican `StraightLine`. No se ejecutaron pruebas ni se probó en Quest.
- Archivos modificados por esta tarea: los dos prefabs XRI, `Docs/DECISIONES.md` y `Docs/PROGRESS.md`.
- Pendiente: volver a generar/instalar el build y confirmar en Meta Quest 3 la dirección del rayo desde cada mando.
- Estado: **SIN VERIFICAR**. Uso de IA: Codex (GPT-6) ajustó la trayectoria en los prefabs desde Unity Editor.

## 2026-12-01 — Colisiones de alumnos y docentes

- Agente: Codex (GPT-6).
- En `Assets/Scenes/Acto1.unity` se añadieron cápsulas físicas no trigger a 14 alumnos, Miguel y el placeholder de Rodrigo (16 personajes en total). El centro y la altura se ajustan a los límites de los modelos; radio entre 0,26 y 0,32 m. La escena se guardó desde Unity Editor.
- Comprobación: el `XR Origin` tiene `CharacterController`; todos los 16 personajes ahora tienen `CapsuleCollider` en su raíz. No se ejecutó Play Mode ni se probó en Quest.
- Archivos modificados por esta tarea: `Assets/Scenes/Acto1.unity`, `Docs/DECISIONES.md` y `Docs/PROGRESS.md`.
- Pendiente: probar en Play Mode y Quest 3 que el jugador no atraviese a las personas y que las cápsulas no bloqueen rutas o interacciones.
- Estado: **SIN VERIFICAR**. Uso de IA: Codex (GPT-6) ajustó los colliders desde Unity Editor.

## 2026-12-02 — Lectura del botón Menú del mando izquierdo

- Agente: Codex (GPT-6).
- `PauseMenu` ahora escucha el botón izquierdo mediante `CommonUsages.menuButton` del subsistema XR, además del binding específico de OpenXR para Quest Touch Plus y Oculus Touch. Se evita que ambos avisos alternativos conmuten la pausa dos veces en el mismo frame. Escape sigue disponible en Editor.
- También abre la pausa al perder foco o suspenderse la app, por si Quest muestra su menú del sistema antes de devolver el control. Al abrir, coloca el canvas de pausa centrado delante de la cámara XR. Invocar `PauseMenu.Toggle()` en Play Mode mostró el panel; la pulsación física no se verificó en Quest 3.
- Unity compiló `PauseMenu.cs` sin errores C# tras corregir la referencia ambigua de `CommonUsages`. Se programó un build Android, pero la sesión del Editor se desconectó durante el proceso; no se confirmó la APK ni se generó un archivo de salida comprobable.
- Archivo modificado: `Assets/_Project/Scripts/Flow/PauseMenu.cs`.
- Pendiente: recuperar el Editor, generar e instalar la APK y confirmar en Meta Quest 3 si la pausa queda visible al regresar del menú del sistema.
- Estado: **COMPILA**; APK e input en Quest **SIN VERIFICAR**. Uso de IA: Codex (GPT-6) corrigió la lectura del input XR.

## 2026-12-02 — Rayos rectos en MainMenu

- Agente: Codex (GPT-6).
- En `Assets/Scenes/MainMenu.unity`, los `CurveVisualController` de ambos mandos ahora desactivan el curvado en todos sus estados (sin objetivo, hover, selección y botones UI). Se guardaron overrides en la escena; no se modificó el prefab compartido.
- Verificado en Unity Editor: los dos mandos reportan `smoothlyCurveLine = false` para los cinco estados. No se ejecutó una prueba en Quest ni se generó una nueva APK.
- Estado: **SIN VERIFICAR** en visor. Uso de IA: Codex (GPT-6) ajustó los rayos en MainMenu.

## 2026-12-02 — Rayos rectos en Acto 1

- Agente: Codex (GPT-6).
- En `Assets/Scenes/Acto1.unity`, se añadieron overrides para quitar la curvatura de los dos `CurveVisualController` en todos sus estados de interacción. No se modificó el prefab compartido.
- Verificado en Unity Editor: ambos mandos reportan `smoothlyCurveLine = false` para apuntado, hover, selección y UI. No se generó una APK nueva ni se probó en Quest.
- Estado: **SIN VERIFICAR** en visor. Uso de IA: Codex (GPT-6) ajustó los rayos en Acto 1.

## 2026-12-02 — Corrección del rebote visual al caminar (T-29)

- Agente: Codex (GPT-6).
- En Acto 1, `Main Camera` tenía `TrackedPoseDriver` activo y `XRTrackedPoseBridge` también escribía su pose de cabeza desde `UnityEngine.XR` en `LateUpdate` y `onBeforeRender`. Se ajustó el puente para no sobrescribir la cámara cuando ese driver está habilitado; el respaldo sigue aplicándose si el driver no existe o está deshabilitado, y las poses de ambos mandos se conservan.
- La doble escritura es una causa probable del movimiento visual irregular; no se pudo reproducir ni confirmar el síntoma con un visor conectado.
- Corrección revertida a solicitud de la usuaria: al impedir que el puente escribiera la pose de cabeza, el seguimiento dejó de responder y la escala percibida se vio incorrecta. `XRTrackedPoseBridge` vuelve a aplicar la pose de cabeza como antes.
- La hipótesis de doble escritura de pose se revirtió: la cámara dejó de seguir la cabeza y la escala percibida se vio incorrecta. `XRTrackedPoseBridge` quedó sin cambios.
- Se probó reducir `CharacterController.skinWidth` de 0.08 m a 0.01 m, pero tras el reporte de que no se podía desplazar con los sticks se restauró a 0.08 m. Ese ajuste no permanece en la escena.
- Durante el Play Mode compartido, el rig avanzó con `DynamicMoveProvider` habilitado, pero su Y osciló entre 0.02 y 0.07 m con `CharacterController.isGrounded=true`. Se desactivó solo en Acto 1 `PlayerGroundLock.lockToStartFloor`, que devolvía el rig al nivel inicial; se conservaron `stepOffset=0.05 m`, el seguimiento de cabeza y el movimiento por sticks.
- La usuaria confirmó que ahora camina bien y sin rebote en Play Mode. No se ejecutaron pruebas automatizadas ni se verificó en Meta Quest 3; estado formal **SIN VERIFICAR** según §4. Uso de IA: Codex (GPT-6) diagnosticó y ajustó la salvaguarda vertical en la escena.

## 2026-12-03 — T-30, identidad sonora de inicio

- Agente: Codex (GPT-6).
- Se creó `Assets/_Project/Audio/UI/CrisisVR_Startup.wav`: efecto original de 2,8 s, mono a 22,05 kHz, con tres notas electrónicas ascendentes, un pulso bajo y una resonancia final suave. El clip es PCM local y no requiere servicios ni paquetes externos.
- `Assets/Scenes/MainMenu.unity` ahora tiene un emisor 2D dedicado. `StartupSoundPlayer` lo reproduce una sola vez por ejecución y lo conserva al cambiar de escena hasta que termina el clip. `StartupSoundSetup` permite volver a configurar la escena sin duplicar el emisor. No se alteraron otros sonidos ni mecánicas.
- Importación: mono forzado, PCM, carga precargada y sobremuestreo de importación a 22,05 kHz, también configurado para Android.
- **Play Mode:** Unity 6000.3.9f1 ejecutó `StartupSoundPlayTests.MainMenu_ReproduceElSonidoDeInicioUnaSolaVez`, **1/1 aprobado** (2,06 s). La prueba comprobó `AudioSource.isPlaying`, modo 2D, sin loop y que recargar MainMenu no inicie una segunda reproducción. Consola: `[StartupSoundPlayer] Reproduciendo CrisisVR_Startup una vez al iniciar.` Evidencia: `Docs/evidence/T-30_tests.xml`.
- Estado: **PROBADO EN EDITOR**. No probado en Meta Quest 3; queda pendiente escuchar el volumen y timbre finales en el visor.
- Uso de IA: Codex (GPT-6) implementó el emisor, la configuración y la prueba, y sintetizó localmente el WAV original.
