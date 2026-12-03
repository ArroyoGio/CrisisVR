# T-31 — Evidencia de presentación de inicio

Fecha: 2026-12-03
Entorno: Unity 6000.3.9f1, WindowsEditor

## Play Mode

- Test: `StartupPresentationPlayTests.Startup_MuestraLogo_SincronizaAudio_YAbreMainMenuUnaVez`
- Resultado: 1 aprobado, 0 fallidos, 0 omitidos.
- Comprobaciones: logo Sprite activo; AudioSource existente reproduce `CrisisVR_Startup` sin loop; recargar Startup no crea ni reinicia el emisor persistente; al finalizar el clip, la escena activa es MainMenu.

## Edit Mode

- `CrisisVREditModeTests.E01_EscenasExistenEnProyecto`: aprobado.
- `CrisisVRRendimientoEditModeTests.R04_OrdenDeEscenasDelBuild`: aprobado.
- Resultado conjunto: 2 aprobados, 0 fallidos, 0 omitidos.
- Build Settings observado: Startup (0), MainMenu (1), Tutorial (2), Acto1 (3), todas habilitadas.
- La acción de configuración del Editor se ejecutó otra vez: guardó Startup en primer lugar y confirmó que reutiliza el emisor existente, sin crear otro.

## Consola y dispositivo

- Unity terminó la compilación sin errores C# nuevos. Permanecen avisos antiguos deprecados/no usados en scripts ajenos a T-31.
- `adb devices -l`: `List of devices attached` sin dispositivos. La prueba en Meta Quest 3 no se pudo ejecutar y queda pendiente.
- Estado formal según QA del proyecto: COMPILA; solicitar revisión independiente de QA para elevarlo a PROBADO EN EDITOR. Estos resultados automatizados corresponden a la sesión de implementación.

## Fundidos

- `Startup` empieza con un telón negro que se desvanece para revelar el logo. Antes de cargar `MainMenu`, el telón vuelve a negro; se vuelve a anclar a la cámara nueva y se desvanece para revelar el menú. Los fundidos caben dentro del tiempo del audio y no requieren cambiar la escena ni el rig de MainMenu.
- Tras implementar los fundidos, `StartupPresentationPlayTests.Startup_MuestraLogo_SincronizaAudio_YAbreMainMenuUnaVez` pasó **1/1**. Comprueba la opacidad intermedia del fundido inicial, el audio activo, MainMenu bajo el fundido de entrada y que una carga posterior de Startup no crea otra reproducción.
- Al revisar MainMenu se restauraron cuatro overrides de `InputSelectionClosedWindow` del prefab del simulador a sus valores de origen. El diff de MainMenu queda limitado al traslado previsto de `StartupSound`; no se alteró el rig ni la configuración de los mandos.

## Revisión manual con XR Device Simulator

- En Unity Editor se añadió temporalmente a `Startup` el prefab `XR Interaction Simulator` del sample XRI 3.5.1; el objeto se retiró después y no quedó en la escena guardada.
- En Game View observé el logo centrado frente a la cámara y los dos mandos simulados. Captura: `Docs/evidence/T-31_xr_device_simulator_startup.png`.
- La consola registró `[StartupSoundPlayer] Reproduciendo CrisisVR_Startup una vez al iniciar.` En una ejecución pausada para poder capturar el logo, el cursor de audio había avanzado a 31 516 de 61 739 muestras (~1,43 s de 2,8 s); Unity pausa la reproducción mientras Play Mode está pausado. Al reanudar, el flujo llegó a `MainMenu`. También observé `MainMenu` en Game View con los mandos simulados activos tras una ejecución sin pausa.
- Al entrar a MainMenu Unity mostró un aviso de varios `XR Interaction Manager` activos. No impidió mostrar el menú y queda anotado para aislar si es del rig de MainMenu o de la configuración del simulador.
- El visor físico Meta Quest 3 continúa sin verificar; ADB no detectó un dispositivo.
