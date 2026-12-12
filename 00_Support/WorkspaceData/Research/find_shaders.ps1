$bytes = [System.IO.File]::ReadAllBytes('C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll')
$str = [System.Text.Encoding]::ASCII.GetString($bytes)
[regex]::Matches($str, 'Game/[A-Za-z0-9_/\-]+') | ForEach-Object { $_.Value } | Select-Object -Unique | Select-Object -First 30
