# CrisisVR

CrisisVR es un prototipo de realidad virtual para Meta Quest 3, desarrollado en Unity. El diseño de tesis plantea tres situaciones académicas secuenciales: autorregulación, adaptabilidad y trabajo en equipo.

## Objetivo de la tesis

Registrar las decisiones del estudiante durante las situaciones simuladas y generar un reporte descriptivo que sirva como insumo complementario para Psicopedagogía. El simulador no diagnostica ni reemplaza la evaluación o el acompañamiento profesional. La fuente de alcance y guion es el [GDD](Docs/GDD.txt).

## Tecnologías

- Unity **6000.3.9f1** (Unity 6.3 LTS)
- C# y Universal Render Pipeline (URP 17.3.0)
- XR Interaction Toolkit 3.5.1, OpenXR 1.17.1 y Meta OpenXR 2.5.1
- XR Hands 1.8.1 y Yarn Spinner 3.2.8
- Android/OpenXR como destino de Meta Quest 3; la configuración guardada indica ARM64 y API 34

## Estructura

```text
Assets/
  Scenes/             MainMenu, Tutorial, Act1 y Acto1 (escenas en Build Settings)
  _Project/
    Art, Audio, Materials, Meshes, Prefabs
    Scripts/           código de flujo, interacción, reporte y lógica
    Tests/             pruebas EditMode y PlayMode
    Yarn/              diálogos y proyecto Yarn Spinner
  school/              aula y recursos del entorno
Packages/               dependencias fijadas en manifest.json y packages-lock.json
ProjectSettings/        versión de Unity y configuración del proyecto
Docs/                   GDD, decisiones, progreso y evidencia vigente
Tester/                 herramientas auxiliares de verificación (opcionales)
```

## Abrir y ejecutar

1. En Unity Hub, agrega este directorio como proyecto y ábrelo con **6000.3.9f1**. Espera a que Unity resuelva e importe los paquetes.
2. Para ejecutar en el Editor, abre `Assets/Scenes/MainMenu.unity` y pulsa **Play**. Las escenas configuradas para el build son `MainMenu`, `Tutorial`, `Act1` y `Acto1`, en ese orden.
3. Para generar una versión de Quest 3, instala Android Build Support (SDK, NDK y OpenJDK) desde Unity Hub, cambia el perfil de build a **Android**, confirma Meta OpenXR y ARM64, conecta el visor con el modo desarrollador habilitado y usa **Build and Run**.

La última evidencia registrada en [PROGRESS](Docs/PROGRESS.md) deja pendiente la compilación e instalación Android en Quest 3. Las instrucciones de build describen el flujo previsto; no implican que el visor se haya probado.

## Verificación auxiliar

`Tester/` y `INICIAR_TESTER.cmd` son herramientas opcionales para comprobaciones de entorno, ejecución batch de Unity Test Framework y recolección de logs en Quest. No son necesarios para abrir ni ejecutar la aplicación. Su manual contiene referencias antiguas (por ejemplo, indica que el proyecto no usa Git y espera escenas de prueba que no están en Build Settings); consulta y actualiza `TESTER_README.md` antes de depender de sus resultados.

La caché de Unity (`Library/`, `Temp/`, `obj/` y `Logs/`) se genera localmente y está excluida de Git mediante `.gitignore`.
