param(
  [string]$Bin = (Join-Path $PSScriptRoot '..\..\mod\CUEmotes.Validate\bin\Release\net48'),
  [string]$Emotes = (Join-Path $PSScriptRoot '..\..\mod\CUEmotes\emotes')
)
# Computes the angles with the mod's compiled code (EmoteDefinition in CUEmotes.Validate.exe), without changing it.
# Output: the values of section 6 ("Reference checks") of docs/FORMAT.md. See README.md.
[void][Reflection.Assembly]::LoadFrom((Join-Path $Bin 'Newtonsoft.Json.dll'))
$asm = [Reflection.Assembly]::LoadFrom((Join-Path $Bin 'CUEmotes.Validate.exe'))
$type = $asm.GetType('CUEmotes.EmoteDefinition')
$deser = [Newtonsoft.Json.JsonConvert].GetMethods() | Where-Object { $_.Name -eq 'DeserializeObject' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 } | Select-Object -First 1
$deser = $deser.MakeGenericMethod($type)
$jeux = @(
  @{ f = 'pouce';  t = @(0, 0.1, 0.125, 0.25, 1.0, 2.8, 3.0) },
  @{ f = 'saluer'; t = @(0, 0.2, 0.35, 0.5, 0.75, 1.0, 2.8, 3.0) },
  @{ f = 'groove'; t = @(0, 0.2, 0.4, 0.65, 0.725, 1.0, 1.4, 1.65, 2.4) }
)
foreach ($j in $jeux) {
  $def = $deser.Invoke($null, @([IO.File]::ReadAllText((Join-Path $Emotes ($j.f + '.json')))))
  $err = $def.Valider(); if ($err) { "ERROR $($j.f): $err"; continue }
  "### $($j.f)"
  foreach ($e in $j.t) {
    $t = $def.Temps([single]$e)
    $parts = @()
    foreach ($c in $def.Chaines) {
      for ($i = 0; $i -lt $c.Segments.Length; $i++) {
        $a = $def.Angle($c, $i, $t)
        $dx = [single]0; $dy = [single]0
        $def.Deplacement($c, $i, $t, [ref]$dx, [ref]$dy)
        $s = '{0}={1}' -f $c.Segments[$i], $a.ToString('F3', [Globalization.CultureInfo]::InvariantCulture)
        if ($c.Decalages -ne $null -and $c.Decalages[$i] -ne $null) { $s += ' off({0};{1})' -f $dx.ToString('F3', [Globalization.CultureInfo]::InvariantCulture), $dy.ToString('F3', [Globalization.CultureInfo]::InvariantCulture) }
        $parts += $s
      }
    }
    'elapsed={0} t={1} | {2}' -f $e, $t.ToString('F3', [Globalization.CultureInfo]::InvariantCulture), ($parts -join ' | ')
  }
}
# Section 6.4: 'trajet' (poids, avance, recul) of the first chain with a 'trajet', in tope.json and in its 'partenaire' block.
$inv = [Globalization.CultureInfo]::InvariantCulture
$def = $deser.Invoke($null, @([IO.File]::ReadAllText((Join-Path $Emotes 'tope.json'))))
$err = $def.Valider()
if ($err) { "ERROR tope: $err" } else {
  '### tope (trajet)'
  $blocs = @(@('offerer', $def), @('partner', $def.Partenaire))
  foreach ($t in @(0, 0.2, 0.35, 0.45, 0.52, 0.6, 0.66, 0.8, 1.15, 1.4)) {
    $parts = @()
    foreach ($b in $blocs) {
      $c = $null
      foreach ($x in $b[1].Chaines) { if ($c -eq $null -and $x.Trajet -ne $null) { $c = $x } }
      $v = @($c, [single]$t, $null, $null, $null)
      [void]$type.GetMethod('Trajet').Invoke($null, $v)
      $parts += '{0} poids={1} avance={2} recul={3}' -f $b[0], ([single]$v[2]).ToString('F3', $inv), ([single]$v[3]).ToString('F3', $inv), ([single]$v[4]).ToString('F3', $inv)
    }
    't={0} | {1}' -f $t.ToString($inv), ($parts -join ' | ')
  }
}
