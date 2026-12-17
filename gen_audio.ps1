# Генерация тестовых аудиофайлов (WAV, 16-bit PCM mono 44.1 kHz)
$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot 'wwwroot\audio'

function New-ToneWav {
    param(
        [string]$Path,
        [double]$Freq,        # основная частота, Гц
        [double]$Freq2,       # вторая частота (для аккорда), Гц
        [int]$Seconds = 12,
        [int]$Rate = 44100
    )
    $n = $Rate * $Seconds
    $bytes = New-Object byte[] (44 + $n * 2)

    # WAV-заголовок
    function PutStr([string]$s, [int]$offset) {
        $b = [Text.Encoding]::ASCII.GetBytes($s)
        [Array]::Copy($b, 0, $bytes, $offset, $b.Length)
    }
    PutStr 'RIFF' 0
    [BitConverter]::GetBytes([int](36 + $n * 2)).CopyTo($bytes, 4)
    PutStr 'WAVE' 8
    PutStr 'fmt ' 12
    [BitConverter]::GetBytes([int]16).CopyTo($bytes, 16)      # PCM
    [BitConverter]::GetBytes([int16]1).CopyTo($bytes, 20)     # mono
    [BitConverter]::GetBytes([int32]$Rate).CopyTo($bytes, 24)
    [BitConverter]::GetBytes([int32]($Rate * 2)).CopyTo($bytes, 28)
    [BitConverter]::GetBytes([int16]2).CopyTo($bytes, 32)
    [BitConverter]::GetBytes([int16]16).CopyTo($bytes, 34)
    PutStr 'data' 36
    [BitConverter]::GetBytes([int]($n * 2)).CopyTo($bytes, 40)

    $fade = [Math]::Min($Rate / 2, 2205)   # 50 мс fade in/out
    $samples = New-Object 'int16[]' $n
    for ($i = 0; $i -lt $n; $i++) {
        $t = $i / $Rate
        $v = 0.35 * [Math]::Sin(2 * [Math]::PI * $Freq * $t) +
             0.20 * [Math]::Sin(2 * [Math]::PI * $Freq2 * $t)
        # плавное нарастание/затухание
        if ($i -lt $fade)            { $v *= $i / $fade }
        if ($i -gt ($n - $fade))     { $v *= ($n - $i) / $fade }
        $samples[$i] = [int16]([Math]::Max(-32767, [Math]::Min(32767, $v * 32767)))
    }
    $pcm = New-Object byte[] ($n * 2)
    [Buffer]::BlockCopy($samples, 0, $pcm, 0, $n * 2)
    [Array]::Copy($pcm, 0, $bytes, 44, $pcm.Length)
    [IO.File]::WriteAllBytes($Path, $bytes)
    Write-Host ("Создан: {0} ({1:N0} КБ)" -f $Path, ($bytes.Length / 1KB))
}

$stations = @{
    'rock'  = @( @(110, 165), @(146.8, 220), @(98, 147) )      # ниже, «жёстче»
    'jazz'  = @( @(220, 277), @(261.6, 329.6), @(196, 247) )   # мажор/септаккорды
    'pop'   = @( @(330, 440), @(392, 523), @(294, 370) )
    'chill' = @( @(174.6, 220), @(164.8, 207.6), @(130.8, 164.8) )
}

foreach ($id in $stations.Keys) {
    $dir = Join-Path $root $id
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
    $k = 1
    foreach ($f in $stations[$id]) {
        $file = Join-Path $dir ("track{0}.wav" -f $k)
        New-ToneWav -Path $file -Freq $f[0] -Freq2 $f[1] -Seconds 12
        $k++
    }
}
Write-Host 'Готово.'