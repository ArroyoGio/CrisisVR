# Prueba piloto de voces IA (5 líneas, una por personaje)

Objetivo: comprobar con **archivos OGG reales** la importación, la reproducción, el volumen, la asignación de cada voz a su personaje y la sincronización labial, **antes** de generar las 50 líneas. No se cambian guiones ni IDs de Yarn.

## 1. Las cinco líneas

| # | Personaje | ID Yarn | Archivo (nombre exacto) | Nodo | Texto |
|---|-----------|---------|-------------------------|------|-------|
| 1 | Miguel | `line:0757608` | `Miguel_0757608.ogg` | `Acto1_Intro` | Buenos días, chicos. Hoy vamos a revisar los avances de sus proyectos finales. |
| 2 | Rodrigo | `line:0e15279` | `Rodrigo_0e15279.ogg` | `Acto1_Rodrigo_Llegada` | Hola. Soy Rodrigo, del mismo salón. Estamos en el mismo grupo para la práctica. |
| 3 | Lucía | `line:02a025c` | `Lucia_02a025c.ogg` | `Act3_Conflicto` | Buenas. Ya estamos todos. Nos quedan tres días para entregar el trabajo final. |
| 4 | Andrés | `line:068a909` | `Andres_068a909.ogg` | `Act3_Conflicto` | No estoy de acuerdo. El análisis ya lo avancé casi todo yo. Me toca la presentación. |
| 5 | Mateo | `line:0ce2040` | `Mateo_0ce2040.ogg` | `Act3_Conflicto` | Sobre mi parte... todavía no la tengo lista. |

Por qué estas: son la primera línea de cada personaje en su nodo (o muy cerca), así que se alcanzan rápido en el juego; cubren aula (Miguel y Rodrigo, personajes 3D) y videollamada de la laptop (Lucía, Andrés y Mateo); y contrastan registros: docente sereno, alumno que se presenta, líder organizada, enfado y duda (con puntos suspensivos).

El guion de trabajo con la dirección de voz de cada línea está en `guion_piloto.csv` (generado desde el Yarn; se regenera con `CrisisVR > Voces > Piloto > Exportar guion piloto (CSV)`).

## 2. Generar los cinco audios (fuera de Unity)

Español latinoamericano natural (propuesta: neutro, sin regionalismos marcados; si quieres acento peruano, indícalo en el generador). Una voz **distinta y consistente** por personaje; esa misma voz se reutilizará en las 45 líneas restantes, así que elígela pensando en eso. Perfiles sugeridos (ajústalos a tu criterio):

- **Miguel**: docente adulto, serena y algo grave; autoridad amable, ritmo pausado.
- **Rodrigo**: estudiante joven, amable y un poco nervioso al presentarse.
- **Lucía**: estudiante joven, líder del grupo; tono organizado y práctico.
- **Andrés**: estudiante joven; tono cortante cuando se molesta.
- **Mateo**: estudiante joven, voz más suave y baja; inseguro y evasivo.

Reglas al generar:
1. Lee la columna `Texto` **tal cual** (con sus puntos suspensivos y signos); no reescribas nada.
2. Un archivo por línea, sin música ni efectos, voz seca (sin reverberación: el aula y la laptop ya añaden su propio espacio en 3D).
3. Exporta en la máxima calidad disponible (WAV o MP3 de alta tasa, mono o estéreo, 44,1/48 kHz). Unity lo recomprime después: no exportes ya en 24 kHz ni a baja tasa.
4. Evita que el generador exporte **OGG Opus**: Unity no lo importa (solo OGG **Vorbis**). `Verificar piloto` lo detecta.
5. Si una toma suena mal, regenérala; el nombre de archivo final no cambia.

## 3. Formato, nombres y ubicación

- **Formato:** OGG Vorbis. El importador lo deja en mono, Vorbis, 24 kHz, comprimido en memoria (solo la primera vez que se importa).
- **Nombres exactos:** los de la tabla (sin tildes; `Lucia`, `Andres`). Lo único obligatorio es que el nombre **termine en el ID** (`0757608`), pero usa el nombre exacto para que `Verificar piloto` no avise.
- **Ubicación:** `Assets/_Project/Audio/Voces/` (junto a `VoiceLibrary.asset`). No hace falta crear carpetas.
- **Duración:** entre 0,3 s y 30 s; para estas frases se esperan unos 3 a 7 s. Recorta silencio inicial (< 0,8 s) y final (< 1,2 s): el silencio inicial retrasa la boca.
- **Volumen:** pico entre -12 y -1 dBFS y nivel RMS de la parte hablada entre -30 y -14 dBFS; los cinco personajes dentro de 4 dB entre sí.

### Conversión automática (opcional)
Si tienes ffmpeg: copia los cinco audios generados a `Assets/_Project/Audio/Voces/Piloto~/entrada/` con los nombres `Miguel.wav`, `Rodrigo.wav`, `Lucia.wav`, `Andres.wav` y `Mateo.wav` (cualquier formato: wav, mp3, flac, m4a) y ejecuta en PowerShell `Piloto~\convertir_piloto.ps1`. Convierte a OGG Vorbis mono, recorta el silencio sobrante, normaliza a -20 LUFS (pico -2 dBTP) y escribe los OGG con el nombre final. No sobrescribe archivos existentes salvo con `-Forzar`. La carpeta `Piloto~` la ignora Unity. (Sin ffmpeg: Audacity > Mono, 48000 Hz > Exportar > OGG Vorbis, calidad 6, y nombra el archivo a mano.)

## 4. Importar y verificar en Unity

1. Copia los 5 OGG a `Assets/_Project/Audio/Voces/`.
2. `CrisisVR > Voces > Piloto > Importar y verificar piloto`: refresca, reconstruye la `VoiceLibrary` (enlaza cada clip con su ID y calcula la envolvente que guía la boca), actualiza los CSV y muestra el informe.
3. Objetivo del informe: `5/5 líneas con archivo, 5/5 sin avisos, 5/5 enlazadas`. Cada línea indica estado (OK / REVISAR / ERROR / PENDIENTE), duración, pico y RMS, y los avisos concretos (OGG Opus, nombre distinto, importador, duración sospechosa, volumen, silencio inicial/final, envolvente sin enlazar, un personaje demasiado fuerte respecto a otro).
4. `CrisisVR > Voces > Piloto > Verificar piloto` repite el informe sin modificar nada.

## 5. Pruebas automáticas

- **EditMode** `VocesPilotoEditModeTests`: IDs, personajes y textos del piloto = Yarn; nombres de archivo; guion piloto al día; medición de volumen/envolvente/formato con señales sintéticas. Con los 5 OGG presentes, además verifica que ninguna línea da ERROR ni queda PENDIENTE.
- **PlayMode** `VocesPilotoPlayTests`:
  - `Piloto_ConAudioSintetico_...` (siempre): recorre `Acto1_Intro`, `Acto1_Rodrigo_Llegada` y `Act3_Conflicto` con un clip sintético asociado a los 5 IDs. Comprueba orden y personaje correcto, una sola voz a la vez, AudioSource 3D con volumen y rango válidos, voces de la laptop colgando de la videollamada, voz de Rodrigo en el alumno de `Act2Handoff` y boca guiada por el audio.
  - `Piloto_ConLosOggReales_...` (se omite mientras falte algún OGG): lo mismo con la `VoiceLibrary` real, dejando sonar cada línea completa (se oye en el Editor; el rig del jugador se acerca a 2 m de quien habla porque sin visor el oyente queda lejos) y comprobando que suena el clip de ese personaje y que su boca se mueve con la voz real.
- Los tests existentes (`VocesImportacionEditModeTests`, `VocesPrototipoPlayTests`) siguen vigentes.

Ejecútalas en `Window > General > Test Runner`.

## 6. Prueba en Meta Quest 3

Compila e instala como siempre y recorre: Acto 1 (Miguel abre la clase; llega Rodrigo) y Acto 3 (videollamada en la laptop). Checklist:

- [ ] **Importación:** el build incluye los 5 clips y suenan (no solo en el Editor).
- [ ] **Personaje correcto:** cada voz sale del lugar de su personaje (Miguel y Rodrigo desde el alumno/profesor; Lucía, Andrés y Mateo desde la laptop) y nunca suenan dos a la vez.
- [ ] **Volumen:** inteligible a 1 m, 3 m y 6 m con el volumen del visor a un nivel cómodo; sin saturación; los cinco personajes parejos. La atenuación es lineal entre 1,5 m y 15 m (`CharacterVoice`: `minDistance`/`maxDistance`); si hace falta, ajusta `volume` del componente o normaliza el OGG.
- [ ] **Boca:** cerrada en las pausas y abierta con las sílabas, sin adelanto ni retraso apreciable. Si se nota desfase, ajusta `outputLatency` en `CharacterVoice` (0 a 0,15 s; por defecto 0,04).
- [ ] **Saltar línea:** al avanzar, el audio se corta en el acto y la boca vuelve a reposo; al cerrar el diálogo no queda audio colgado.
- [ ] **Naturalidad:** pronunciación, entonación y ritmo creíbles en español latinoamericano para cada personaje; las voces se distinguen entre sí.
- [ ] **Rendimiento:** sin tirones al iniciar cada línea (los clips están comprimidos en memoria y precargados).

Anota qué ajustar (voz, velocidad, volumen) por personaje antes de generar el resto.

## 7. Después del piloto

Si los 5 pasan: genera las 45 líneas restantes con las mismas voces y ajustes (guion completo en `guion_voces.csv`), cópialas a esta carpeta y sigue `LEEME_VOCES.md` (`Reconstruir VoiceLibrary` y `Verificar voces`; objetivo `50/50`).
