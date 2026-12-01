<#
Convierte los 5 audios del piloto de voces a OGG Vorbis con el nombre exacto que espera CrisisVR.

Uso (PowerShell, desde cualquier carpeta):
  .\convertir_piloto.ps1

1) Deja los 5 audios generados en la carpeta 'entrada' (junto a este script), con estos nombres (cualquier formato: wav, mp3, flac, m4a, ogg):
     Miguel.wav   Rodrigo.wav   Lucia.wav   Andres.wav   Mateo.wav
2) Ejecuta el script. Escribe los OGG en Assets/_Project/Audio/Voces con el nombre final:
     Miguel_0757608.ogg  Rodrigo_0e15279.ogg  Lucia_02a025c.ogg  Andres_068a909.ogg  Mateo_0ce2040.ogg
Requiere ffmpeg en el PATH (https://ffmpeg.org). Cada archivo: mono, 48 kHz, Vorbis (calidad 6), recorte de silencio sobrante al inicio y al final,
y normalizacion de volumen a -20 LUFS (pico maximo -2 dBTP) para que los cinco personajes suenen parejos.
NO sobrescribe un OGG que ya exista en la carpeta de voces salvo que uses -Forzar.
#>
param(
    [string]$Entrada = (Join-Path $PSScriptRoot 'entrada'),
    [string]$Salida  = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [switch]$Forzar
)

$ErrorActionPreference = 'Stop'

$destinos = [ordered]@{
    'Miguel'  = 'Miguel_0757608.ogg'
    'Rodrigo' = 'Rodrigo_0e15279.ogg'
    'Lucia'   = 'Lucia_02a025c.ogg'
    'Andres'  = 'Andres_068a909.ogg'
    'Mateo'   = 'Mateo_0ce2040.ogg'
}

if (-not (Get-Command ffmpeg -ErrorAction SilentlyContinue)) {
    Write-Error 'No se encontro ffmpeg en el PATH. Instalalo (https://ffmpeg.org) o convierte con Audacity: Mono, 48000 Hz, Archivo > Exportar > OGG Vorbis (calidad 6).'
    exit 1
}

$filtro = 'silenceremove=start_periods=1:start_duration=0.02:start_threshold=-50dB:start_silence=0.08,areverse,' +
          'silenceremove=start_periods=1:start_duration=0.02:start_threshold=-50dB:start_silence=0.12,areverse,' +
          'loudnorm=I=-20:TP=-2:LRA=11'

$hechos = 0
foreach ($personaje in $destinos.Keys) {
    $origen = Get-ChildItem -Path $Entrada -File -ErrorAction SilentlyContinue |
        Where-Object { $_.BaseName -ieq $personaje -and $_.Extension -match '^\.(wav|mp3|flac|m4a|ogg)$' } |
        Select-Object -First 1
    if (-not $origen) { Write-Warning "Falta el audio de $personaje en $Entrada (se espera ${personaje}.wav / .mp3 / .flac / .m4a / .ogg)"; continue }

    $destino = Join-Path $Salida $destinos[$personaje]
    if ((Test-Path $destino) -and -not $Forzar) { Write-Warning "$($destinos[$personaje]) ya existe; usa -Forzar para reemplazarlo"; continue }

    & ffmpeg -y -hide_banner -loglevel error -i $origen.FullName -af $filtro -ac 1 -ar 48000 -c:a libvorbis -q:a 6 $destino
    if ($LASTEXITCODE -ne 0) { Write-Error "ffmpeg fallo con $($origen.Name)"; exit $LASTEXITCODE }
    Write-Host "OK  $($origen.Name)  ->  $($destinos[$personaje])"
    $hechos++
}

Write-Host "$hechos de 5 archivos convertidos. Vuelve a Unity y ejecuta: CrisisVR > Voces > Piloto > Importar y verificar piloto"
