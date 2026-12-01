# Voces IA de CrisisVR: generar e importar los OGG

50 líneas con voz: Miguel 12, Rodrigo 12, Lucía 13, Andrés 7, Mateo 6.
Quién habla y qué ID tiene cada línea sale del Yarn (`#line:xxxxxxx`); **no se cambian guiones ni IDs**.

## 1. Exportar el guion
`CrisisVR > Voces > Exportar guion (CSV)` regenera `guion_voces.csv` con una fila por línea:
`ID_linea, Personaje, Archivo, Estado, Texto`. `Estado` = OK si ya existe el audio, PENDIENTE si falta.
Si el Yarn cambia (texto o líneas nuevas), vuelve a exportar antes de generar.

## 2. Generar los audios (fuera de Unity)
- Una voz distinta y consistente por personaje, leyendo la columna `Texto` tal cual.
- Un archivo por fila, **formato OGG (Vorbis)**, con el nombre exacto de la columna `Archivo`
  (p. ej. `Rodrigo_07b21b9.ogg`, `Lucia_02a025c.ogg`; sin tildes). Lo único obligatorio es que el nombre
  **termine en el ID** de la línea.
- Mono o estéreo da igual (se importa a mono). Recorta silencios largos al inicio/final y normaliza el volumen
  entre líneas del mismo personaje. Duración razonable: entre 0,3 s y 30 s.

## 3. Importar
1. Copia los OGG a `Assets/_Project/Audio/Voces/`.
   El importador los deja en mono, Vorbis, 24 kHz, comprimidos en memoria (solo la primera vez).
2. `CrisisVR > Voces > Reconstruir VoiceLibrary`: enlaza cada clip con su ID y precalcula la envolvente que guía la boca.
3. `CrisisVR > Voces > Verificar voces`: informe por personaje (archivos y biblioteca, X/total) y avisos:
   no es OGG, no coincide con ningún ID, duplicado, muy corto/largo, o con archivo sin reconstruir.
   Objetivo final: `50/50 líneas con archivo` y `50` enlazadas.
4. Vuelve a exportar el CSV para que `Estado` quede en OK.

Recomendado: probar primero **un archivo por personaje** (pasos 3.1 a 3.3) antes de generar los 50. La prueba piloto (5 líneas, una por personaje) está preparada: ver `PILOTO_VOCES.md`.

## Cómo suena en el juego
- `VoiceLinePresenter` (en el DialogueRunner) busca el ID de la línea en `VoiceLibrary`. Sin audio, sigue el habla procedural de siempre.
- `CharacterVoice` reproduce en 3D desde el personaje y `CVRSpeechMouth` mueve la boca con la envolvente.
  Miguel: objeto `Miguel`. Rodrigo: el alumno que referencia `Act2Handoff` (hoy `Alumno_02`).
  Lucía, Andrés y Mateo: voces creadas por `Act3MeetingParticipants` bajo la videollamada de la laptop (Acto 3).
- Si se reemplaza a Rodrigo por su modelo definitivo (CVR_Est_NN) o cambia el alumno asignado a `Act2Handoff`,
  ejecuta `CrisisVR > Voces > Configurar prototipo (Miguel y Rodrigo)` con `Acto1.unity` abierta para volver a poner su `CharacterVoice`.

## Pruebas
- EditMode `VocesImportacionEditModeTests`: 50 líneas y conteos, CSV = Yarn, nombres de archivo emparejan con su línea, Verificar voces.
- PlayMode `VocesPrototipoPlayTests`: boca guiada y corte de audio (Miguel, Rodrigo, Lucía, Andrés, Mateo) y las 50 líneas resueltas
  contra una biblioteca en memoria con audio sintético (no añade audios al proyecto).
